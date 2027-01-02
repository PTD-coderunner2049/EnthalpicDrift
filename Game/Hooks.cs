using DeltaEnthalpy.ThermaVis;
using DeltaEnthalpy.Game.ThermaSys;
using DeltaEnthalpy.Game.ThermaVis;
using SE2Core;

namespace DeltaEnthalpy.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature BlockCompositions = null!;

    public static Feature ThermalBaker = null!;

    public static Feature ThermalTracer = null!;

    public static Feature ThermalAviator = null!;

    public static void Declare()
    {
        BlockCompositions = Feature.Define("RawBaker", _ => { });
        ThermalBaker = Feature.Define("ThermalBaker", _ => { });
        ThermalTracer = Feature.Define("ThermalTracer", _ => { });
        ThermalAviator = Feature.Define("ThermalAviator", f =>
        {
            f.Postfix(typeof(Avalonia.Visual),
                "OnAttachedToVisualTree", typeof(FnBlockDetailScInjector), nameof(FnBlockDetailScInjector.AttachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnDetachedFromVisualTree", typeof(FnBlockDetailScInjector), nameof(FnBlockDetailScInjector.DetachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnAttachedToVisualTree", typeof(ControlPannelInjector), nameof(ControlPannelInjector.AttachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnDetachedFromVisualTree", typeof(ControlPannelInjector), nameof(ControlPannelInjector.DetachedPostfix),
                allOverloads: true);
            Type? integrityViewModel = Type.GetType(
                "Keen.Game2.Client.UI.HUD.Blocks.BlockIntegrityScreenViewModel, Game2.Client",
                throwOnError: false);
            if (integrityViewModel is not null)
            {
                f.Postfix(integrityViewModel,
                    "Update", typeof(ControlPannelInjector), nameof(ControlPannelInjector.ViewModelUpdatePostfix),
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
                    "UpdateBlockDetailsInfo", typeof(FnBlockDetailScInjector), nameof(FnBlockDetailScInjector.ControlPanelUpdatedPostfix),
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
        BlockCompositions?.Run(BlockRawBaker.Tick);
        ThermalBaker?.Run(BlockThermalBaker.Tick); // after RawBaker: reads its output
        ThermalTracer?.Run(ThermaSys.ThermalTracer.Tick); // after profiles: initializes supported blocks
        ThermalAviator?.Run(FnBlockDetailScInjector.Tick); // only while the UI feature is on
    }
}
