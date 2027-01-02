using DeltaEnthalpy.ThermaVis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using DeltaEnthalpy.Game.ThermaSys;
using DeltaEnthalpy.ThermaSys.Shared;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Lifecycle adapter for the HUD visualizer; kept separate from Control Panel research probes.</summary>
internal static class HeatGaugeInjector
{
    private const string IntegrityScreenName = "Keen.Game2.Client.UI.HUD.Blocks.BlockIntegrityScreen";
    private static readonly ConditionalWeakTable<Control, HeatGaugeVisualizer> Attached = new();
    private static readonly ConditionalWeakTable<object, Control> ScreensByViewModel = new();
    private static readonly ConditionalWeakTable<Control, BindingDiagnostics> Diagnostics = new();
    private const BindingFlags ReflectionFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static PropertyInfo? _modelProperty;
    private static FieldInfo? _blocksField;
    private static bool _modelAccessResolved;

    public static void AttachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is not Control screen
                || !string.Equals(screen.GetType().FullName, IntegrityScreenName, StringComparison.Ordinal)
                || screen is not UserControl { Content: Border { Child: { } root } })
                return;

            if (Attached.TryGetValue(screen, out var existingVisualizer))
            {
                RegisterViewModel(screen);
                existingVisualizer.SetUnavailable();
                ThermalAviatorLog.Write($"Thermal HUD: reused overlay for BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)}.");
                Refresh(screen, screen.DataContext);
                return;
            }

            if (!TryFindIntegrityStack(root, out var stack, out int barIndex))
            {
                ThermalAviatorLog.Write($"Thermal HUD: no integrity ProgressBar found for screen {RuntimeHelpers.GetHashCode(screen)}.");
                return;
            }

            TextBlock? status = stack.Children.OfType<TextBlock>()
                .FirstOrDefault(text => text.Text?.StartsWith("Status:", StringComparison.OrdinalIgnoreCase) == true);
            var visualizer = HeatGaugeVisualizer.Attach(stack, barIndex, status);
            Attached.Add(screen, visualizer);
            RegisterViewModel(screen);
            Refresh(screen, screen.DataContext);
            ThermalAviatorLog.Write($"Thermal HUD: attached overlay to BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)}.");
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD attach failed: {ex}");
        }
    }

    /// <summary>Refreshes the visible HUD from the model's first targeted block after its game update.</summary>
    public static void ViewModelUpdatePostfix(object __instance)
    {
        try
        {
            if (ScreensByViewModel.TryGetValue(__instance, out var screen))
                Refresh(screen, __instance);
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD target refresh failed: {ex}");
        }
    }

    public static void DetachedPostfix(Visual __instance)
    {
        try
        {
            if (__instance is Control screen && Attached.TryGetValue(screen, out var visualizer))
            {
                // Avalonia invokes this while unrooting the containing HUD. Keep
                // the modified subtree intact for a possible reattach; restoring
                // children here can throw because its visual root is already gone.
                visualizer.SetUnavailable();
                ThermalAviatorLog.Write($"Thermal HUD: BlockIntegrityScreen {RuntimeHelpers.GetHashCode(screen)} detached; overlay reset for reuse.");
            }
        }
        catch (Exception ex)
        {
            ThermalAviatorLog.Write($"Thermal HUD detach failed: {ex}");
        }
    }

    /// <summary>Called by the thermal target adapter once the HUD target resolves to a tracked block.</summary>
    public static bool Update(Control screen, ThermalEnergyDisplayData data, BlockThermalProfile? profile, ThermalFlag flag, string? statusNote)
    {
        if (!Attached.TryGetValue(screen, out var visualizer))
            return false;
        visualizer.Update(data, profile, flag, statusNote);
        return true;
    }

    private static void RegisterViewModel(Control screen)
    {
        if (screen.DataContext is not { } viewModel)
            return;
        ScreensByViewModel.Remove(viewModel);
        ScreensByViewModel.Add(viewModel, screen);
    }

    private static void Refresh(Control screen, object? viewModel)
    {
        if (!Attached.TryGetValue(screen, out var visualizer))
            return;
        if (viewModel is null || !TryGetFirstTargetBlock(viewModel, out var block))
        {
            visualizer.SetUnavailable("Target block unavailable");
            LogBinding(screen, "target void", "target-unavailable");
            return;
        }

        if (!ThermalTracer.TryGetBlockKey(block, out string key))
        {
            visualizer.SetUnavailable("Grid identity unavailable");
            LogBinding(screen, "grid identity unavailable", "grid-unavailable");
            return;
        }

        if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile))
        {
            visualizer.Update(default, null, ThermalFlag.None, "Unsupported block");
            LogBinding(screen, $"unsupported block {key}; definition={block.Definition.Guid:D}", $"unsupported:{key}");
            return;
        }

        if (!BlockThermalStateStore.TryGet(key, out var state) || !state.IsInitialized)
        {
            visualizer.Update(default, profile, ThermalFlag.None, "No heat value");
            LogBinding(screen, $"target {key}; thermal state uninitialized", $"uninitialized:{key}");
            return;
        }

        var display = ThermalEnergyDisplayData.Create(state, profile);
        ThermalFlag flag = ResolveFlag(state.ThermalEnergy, profile.Thresholds, state.Flag);
        string note = display.IsAvailable
            ? display.FormatEnergy()
            : "Thermal data unavailable";
        visualizer.Update(display, profile, flag, note);
        LogBinding(screen,
            display.IsAvailable
                ? $"target {key}; {display.FormatEnergy()}; {display.FormatTemperature()}"
                : $"target {key}; thermal display data unavailable",
            display.IsAvailable ? $"available:{key}" : $"invalid:{key}");
    }

    internal static ThermalFlag ResolveFlag(double energy, EnthalpyThresholds thresholds, ThermalFlag storedFlag = ThermalFlag.None)
    {
        if (storedFlag == ThermalFlag.Meltdown && energy >= thresholds.C_s)
            return ThermalFlag.Meltdown;
        if (energy >= thresholds.C_m) return ThermalFlag.Meltdown;
        if (energy >= thresholds.C_s) return ThermalFlag.Overheated;
        if (energy < thresholds.C_z) return ThermalFlag.Deepfreeze;
        if (energy < thresholds.C_f) return ThermalFlag.Frozen;
        return ThermalFlag.None;
    }

    private static void LogBinding(Control screen, string message, string signature)
    {
        var diagnostics = Diagnostics.GetValue(screen, static _ => new BindingDiagnostics());
        if (string.Equals(diagnostics.LastSignature, signature, StringComparison.Ordinal))
            return;
        diagnostics.LastSignature = signature;
        ThermalAviatorLog.Write($"Thermal HUD binding [{RuntimeHelpers.GetHashCode(screen)}]: {message}.");
    }

    private static bool TryGetFirstTargetBlock(object viewModel, out CubeBlockComponent block)
    {
        if (!_modelAccessResolved)
        {
            _modelProperty = viewModel.GetType().GetProperty("Model", ReflectionFlags);
            Type? modelType = _modelProperty?.PropertyType;
            _blocksField = modelType?.GetField("Blocks", ReflectionFlags);
            _modelAccessResolved = true;
        }

        object? model = _modelProperty?.GetValue(viewModel);
        if (model is not null && _blocksField?.GetValue(model) is IEnumerable blockPairs)
        {
            foreach (object? pair in blockPairs)
            {
                if (pair is ITuple tuple && tuple.Length > 0 && tuple[0] is CubeBlockComponent target)
                {
                    block = target;
                    return true;
                }
            }
        }

        block = null!;
        return false;
    }

    private static bool TryFindIntegrityStack(Control root, out StackPanel statusStack, out int progressIndex)
    {
        if (root is StackPanel stack)
        {
            var progressBar = stack.Children.OfType<ProgressBar>().FirstOrDefault();
            int index = progressBar is null ? -1 : stack.Children.IndexOf(progressBar);
            if (index >= 0)
            {
                statusStack = stack;
                progressIndex = index;
                return true;
            }
        }

        if (root is Panel panel)
        {
            foreach (var child in panel.Children.OfType<Control>())
            {
                if (TryFindIntegrityStack(child, out statusStack, out progressIndex))
                    return true;
            }
        }
        else if (root is Decorator { Child: { } child }
            && TryFindIntegrityStack(child, out statusStack, out progressIndex))
        {
            return true;
        }

        statusStack = null!;
        progressIndex = -1;
        return false;
    }

    private sealed class BindingDiagnostics
    {
        public string? LastSignature { get; set; }
    }
}
