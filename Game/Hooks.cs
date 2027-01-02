using DeltaEnthalpy.Game.Thersys;
using DeltaEnthalpy.Game.Thervis;
using SE2Core;

namespace DeltaEnthalpy.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature BlockCompositions = null!;

    public static Feature ThermalProfiles = null!;

    public static Feature ThermalEnergy = null!;

    public static Feature ThermalAviator = null!;

    public static void Declare()
    {
        BlockCompositions = Feature.Define("RawBaker", _ => { });
        ThermalProfiles = Feature.Define("ThermalProfileBaker", _ => { });
        ThermalEnergy = Feature.Define("ThermalTracer", _ => { });
        ThermalAviator = Feature.Define("ThermalAviator", f =>
        {
            f.Postfix(typeof(Avalonia.Visual),
                "OnAttachedToVisualTree", typeof(HeatDetailInjection), nameof(HeatDetailInjection.AttachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnDetachedFromVisualTree", typeof(HeatDetailInjection), nameof(HeatDetailInjection.DetachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnAttachedToVisualTree", typeof(HeatGaugeInjection), nameof(HeatGaugeInjection.AttachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnDetachedFromVisualTree", typeof(HeatGaugeInjection), nameof(HeatGaugeInjection.DetachedPostfix),
                allOverloads: true);
            Type? integrityViewModel = Type.GetType(
                "Keen.Game2.Client.UI.HUD.Blocks.BlockIntegrityScreenViewModel, Game2.Client",
                throwOnError: false);
            if (integrityViewModel is not null)
            {
                f.Postfix(integrityViewModel,
                    "Update", typeof(HeatGaugeInjection), nameof(HeatGaugeInjection.ViewModelUpdatePostfix),
                    allOverloads: true);
            }
            else
            {
                ThermalAviatorLog.Write("Thermal HUD target binding hook unavailable: BlockIntegrityScreenViewModel type not found.");
            }
            Type? controlPanelViewModel = Type.GetType(
                "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.ControlPanelViewModel, Game2.Client",
                throwOnError: false);
            if (controlPanelViewModel is not null)
            {
                f.Postfix(controlPanelViewModel,
                    "UpdateBlockDetailsInfo", typeof(HeatDetailInjection), nameof(HeatDetailInjection.ControlPanelUpdatedPostfix),
                    allOverloads: true);
            }
            else
            {
                ThermalAviatorLog.Write("Thermal Control Panel binding hook unavailable: ControlPanelViewModel type not found.");
            }
        });
    }

    public static void Tick()
    {
        BlockCompositions?.Run(BlockRawBake.Tick);
        ThermalProfiles?.Run(BlockThermalProfileBake.Tick); // after RawBaker: reads its output
        ThermalEnergy?.Run(ThermalTracer.Tick); // after profiles: initializes supported blocks
        ThermalAviator?.Run(HeatDetailInjection.Tick); // only while the UI feature is on
    }
}
