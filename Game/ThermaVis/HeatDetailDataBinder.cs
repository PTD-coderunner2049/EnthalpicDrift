using Avalonia.Controls;
using Avalonia.VisualTree;
using DeltaEnthalpy.Game.ThermaSys;
using DeltaEnthalpy.ThermaVis;
using DeltaEnthalpy.ThermaSys.Shared;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using SE2Core;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Resolves the Control Panel selection and sends the same display data to its text and gauge views.</summary>
internal static class HeatDetailDataBinder
{
    private static readonly List<WeakReference<object>> KnownViewModels = new();
    private static readonly ConditionalWeakTable<Control, BindingDiagnostics> Diagnostics = new();
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static void RegisterViewModel(object viewModel)
    {
        for (int i = KnownViewModels.Count - 1; i >= 0; i--)
        {
            if (!KnownViewModels[i].TryGetTarget(out var current)) KnownViewModels.RemoveAt(i);
            else if (ReferenceEquals(current, viewModel)) return;
        }
        KnownViewModels.Add(new WeakReference<object>(viewModel));
    }

    public static bool OwnsDetailView(object viewModel, Control screen) => Read(viewModel, "DetailModels") is IEnumerable items
        && items.Cast<object?>().Any(item => ReferenceEquals(item, screen.DataContext));

    public static void ViewModelUpdated(object viewModel)
    {
        RegisterViewModel(viewModel);
        foreach (var screen in Screens)
            if (OwnsDetailView(viewModel, screen)) Refresh(screen, viewModel);
    }

    public static void Tick()
    {
        foreach (var screen in Screens)
            try { Refresh(screen); } catch (Exception ex) { ThermalAviatorLog.Write($"Thermal Control Panel refresh failed: {ex}"); }
    }

    public static void Refresh(Control screen, object? owner = null)
    {
        bool hasGauge = HeatGaugeDetailVisualizer.TryGet(screen, out var gauge);
        bool hasText = HeatDetailVisualizer.TryGet(screen, out var detail);
        if (!hasGauge && !hasText) return;
        owner ??= FindOwner(screen);
        if (!TrySelected(screen, owner, out var block, out string source))
        { Update(default, null, ThermalFlag.None, $"selected block unavailable; {source}", $"unavailable:{source}"); return; }
        if (!ThermalTracer.TryGetBlockKey(block, out string key))
        { Update(default, null, ThermalFlag.None, "selected block has no grid identity", "grid-unavailable"); return; }
        if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile)
            || !BlockThermalStateStore.TryGet(key, out var state))
        { Update(default, null, ThermalFlag.None, $"selected block {key} has no thermal profile/state", $"state-unavailable:{key}"); return; }

        var display = ThermalEnergyDisplayData.Create(state, profile);
        ThermalFlag flag = HeatGaugeDataBinder.ResolveFlag(state.ThermalEnergy, profile.Thresholds, state.Flag);
        Update(display, profile, flag, display.IsAvailable ? $"selected block {key}; {display.FormatEnergy()}; {display.FormatTemperature()}" : $"selected block {key}; thermal display data unavailable", display.IsAvailable ? $"available:{key}" : $"invalid:{key}");

        void Update(ThermalEnergyDisplayData data, BlockThermalProfile? currentProfile, ThermalFlag currentFlag, string message, string signature)
        {
            if (hasText) detail.Update(data, currentFlag);
            if (hasGauge) gauge.Update(data, currentProfile, currentFlag, currentFlag.ToString());
            Log(screen, message, signature);
        }
    }

    private static IEnumerable<Control> Screens => HeatDetailVisualizer.Screens.Concat(HeatGaugeDetailVisualizer.Screens).Distinct();

    private static object? FindOwner(Control screen)
    {
        for (int i = KnownViewModels.Count - 1; i >= 0; i--)
        {
            if (!KnownViewModels[i].TryGetTarget(out var model)) { KnownViewModels.RemoveAt(i); continue; }
            if (OwnsDetailView(model, screen)) return model;
        }
        return null;
    }

    private static bool TrySelected(Control screen, object? owner, out CubeBlockComponent block, out string source)
    {
        if (owner is not null && TrySelected(owner, out block, out source)) return true;
        if (screen.DataContext is { } data && FirstBlock(data, out block)) { source = $"{data.GetType().Name}.Model.Blocks"; return true; }
        for (Control? current = screen; current is not null; current = current.GetVisualParent() as Control)
            if (current.DataContext is { } context && TrySelected(context, out block, out source)) return true;
        block = null!; source = "no owning ControlPanelViewModel found in visual ancestors"; return false;
    }

    private static bool TrySelected(object viewModel, out CubeBlockComponent block, out string source)
    {
        if (FirstBlock(viewModel, out block)) { source = $"{viewModel.GetType().Name}.Model.Blocks"; return true; }
        if (Read(viewModel, "BlockTerminalSelection") is IEnumerable items)
            foreach (object? item in items)
            {
                object? model = Read(item, "Model") ?? item;
                if (AsBlock(Read(model, "Entity") ?? Read(item, "Entity"), out block)) { source = $"{viewModel.GetType().Name}.BlockTerminalSelection"; return true; }
                if (Read(Read(model, "EntityId"), "EntityGuid") is Guid id && ServerBlock(id, out block)) { source = $"{viewModel.GetType().Name}.BlockTerminalSelection via server model"; return true; }
            }
        source = $"{viewModel.GetType().Name} has no block selection"; block = null!; return false;
    }

    private static bool FirstBlock(object model, out CubeBlockComponent block)
    {
        if (Read(model, "Model") is { } nested && Read(nested, "Blocks") is IEnumerable pairs)
            foreach (object? pair in pairs) if (pair is ITuple tuple && tuple.Length > 0 && tuple[0] is CubeBlockComponent found) { block = found; return true; }
        block = null!; return false;
    }

    private static bool ServerBlock(Guid id, out CubeBlockComponent block)
    {
        var panel = Sessions.Server?.SessionComponents.TryGet<StreamedControlPanelSessionComponent>();
        if (panel is not null && Read(panel, "_blockModels") is IEnumerable lists)
            foreach (object? pair in lists) if (Read(pair, "Value") is IEnumerable models)
                foreach (object? entry in models)
                { object? model = Read(entry, "Value"); if (Read(Read(model, "EntityId"), "EntityGuid") is Guid candidate && candidate == id && AsBlock(Read(model, "Entity"), out block)) return true; }
        block = null!; return false;
    }

    private static bool AsBlock(object? entity, out CubeBlockComponent block)
    {
        if (entity is CubeBlockComponent direct) { block = direct; return true; }
        MethodInfo? method = entity?.GetType().GetMethods(Flags).FirstOrDefault(m => m.Name == "TryGet" && m.IsGenericMethodDefinition && m.GetParameters().All(p => p.IsOptional));
        if (method is not null)
        { object?[] args = method.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : Activator.CreateInstance(p.ParameterType)).ToArray(); if (method.MakeGenericMethod(typeof(CubeBlockComponent)).Invoke(entity, args) is CubeBlockComponent found) { block = found; return true; } }
        block = null!; return false;
    }

    private static object? Read(object? target, string name) => target is null ? null : target.GetType().GetProperty(name, Flags)?.GetValue(target) ?? target.GetType().GetField(name, Flags)?.GetValue(target);
    private static void Log(Control screen, string message, string signature)
    { var diagnostics = Diagnostics.GetValue(screen, static _ => new BindingDiagnostics()); if (diagnostics.Last == signature) return; diagnostics.Last = signature; ThermalAviatorLog.Write($"Thermal Control Panel binding [{RuntimeHelpers.GetHashCode(screen)}]: {message}."); }
    private sealed class BindingDiagnostics { public string? Last { get; set; } }
}




