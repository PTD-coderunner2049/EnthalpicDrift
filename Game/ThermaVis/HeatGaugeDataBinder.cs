using Avalonia.Controls;
using DeltaEnthalpy.Game.ThermaSys;
using DeltaEnthalpy.ThermaVis;
using DeltaEnthalpy.ThermaSys.Shared;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DeltaEnthalpy.Game.ThermaVis;

/// <summary>Reads the HUD's targeted block from ThermaSys and updates its gauge.</summary>
internal static class HeatGaugeDataBinder
{
    private static readonly ConditionalWeakTable<object, Control> ScreensByViewModel = new();
    private static readonly ConditionalWeakTable<Control, BindingDiagnostics> Diagnostics = new();
    private const BindingFlags ReflectionFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static PropertyInfo? _modelProperty;
    private static FieldInfo? _blocksField;
    private static bool _modelAccessResolved;

    public static void RegisterViewModel(Control screen)
    {
        if (screen.DataContext is not { } viewModel) return;
        ScreensByViewModel.Remove(viewModel);
        ScreensByViewModel.Add(viewModel, screen);
    }

    public static void ViewModelUpdated(object viewModel)
    {
        if (ScreensByViewModel.TryGetValue(viewModel, out var screen)) Refresh(screen, viewModel);
    }

    public static void Refresh(Control screen, object? viewModel)
    {
        bool hasHub = HeatGaugeHUBVisualizer.TryGet(screen, out var hub);
        if (!hasHub) return;
        void Unavailable(string note, string log, string signature)
        {
            hub.SetUnavailable(note);
            Log(screen, log, signature);
        }

        if (viewModel is null || !TryGetFirstTargetBlock(viewModel, out var block))
        {
            Unavailable("Target block unavailable", "target void", "target-unavailable");
            return;
        }
        if (!ThermalTracer.TryGetBlockKey(block, out string key))
        {
            Unavailable("Grid identity unavailable", "grid identity unavailable", "grid-unavailable");
            return;
        }
        if (!BlockThermalProfileStore.TryGet(block.Definition.Guid.ToString(), out var profile))
        {
            Unavailable("Unsupported block", $"unsupported block {key}; definition={block.Definition.Guid:D}", $"unsupported:{key}");
            return;
        }
        if (!BlockThermalStateStore.TryGet(key, out var state) || !state.IsInitialized)
        {
            hub.Update(default, profile, ThermalFlag.None, "No heat value");
            Log(screen, $"target {key}; thermal state uninitialized", $"uninitialized:{key}");
            return;
        }

        var display = ThermalEnergyDisplayData.Create(state, profile);
        ThermalFlag flag = ResolveFlag(state.ThermalEnergy, profile.Thresholds, state.Flag);
        string note = display.IsAvailable ? display.FormatEnergy() : "Thermal data unavailable";
        hub.Update(display, profile, flag, note);
        Log(screen, display.IsAvailable
            ? $"target {key}; {display.FormatEnergy()}; {display.FormatTemperature()}"
            : $"target {key}; thermal display data unavailable",
            display.IsAvailable ? $"available:{key}" : $"invalid:{key}");
    }

    internal static ThermalFlag ResolveFlag(double energy, EnthalpyThresholds thresholds, ThermalFlag storedFlag = ThermalFlag.None)
    {
        if (storedFlag == ThermalFlag.Meltdown && energy >= thresholds.C_s) return ThermalFlag.Meltdown;
        if (energy >= thresholds.C_m) return ThermalFlag.Meltdown;
        if (energy >= thresholds.C_s) return ThermalFlag.Overheated;
        if (energy < thresholds.C_z) return ThermalFlag.Deepfreeze;
        if (energy < thresholds.C_f) return ThermalFlag.Frozen;
        return ThermalFlag.None;
    }

    private static void Log(Control screen, string message, string signature)
    {
        var diagnostics = Diagnostics.GetValue(screen, static _ => new BindingDiagnostics());
        if (string.Equals(diagnostics.LastSignature, signature, StringComparison.Ordinal)) return;
        diagnostics.LastSignature = signature;
        ThermalAviatorLog.Write($"Thermal HUD binding [{RuntimeHelpers.GetHashCode(screen)}]: {message}.");
    }

    private static bool TryGetFirstTargetBlock(object viewModel, out CubeBlockComponent block)
    {
        if (!_modelAccessResolved)
        {
            _modelProperty = viewModel.GetType().GetProperty("Model", ReflectionFlags);
            _blocksField = _modelProperty?.PropertyType.GetField("Blocks", ReflectionFlags);
            _modelAccessResolved = true;
        }
        if (_modelProperty?.GetValue(viewModel) is { } model && _blocksField?.GetValue(model) is IEnumerable pairs)
            foreach (object? pair in pairs)
                if (pair is ITuple tuple && tuple.Length > 0 && tuple[0] is CubeBlockComponent target)
                { block = target; return true; }
        block = null!;
        return false;
    }

    private sealed class BindingDiagnostics { public string? LastSignature { get; set; } }
}
