using EnthalpicDrift.Game.Thersys;
using EnthalpicDrift.Game.Thervis;
using SE2Core;

namespace EnthalpicDrift.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature BlockCompositions = null!;

    public static Feature ThermalProfiles = null!;

    public static Feature ThermalEnergy = null!;

    public static Feature ThermalEnergyUiProbe = null!;

    public static void Declare()
    {
        BlockCompositions = Feature.Define("RawBaker", _ => { });
        ThermalProfiles = Feature.Define("ThermalProfileBaker", _ => { });
        ThermalEnergy = Feature.Define("BlockThermalEnergyWatch", _ => { });
        ThermalEnergyUiProbe = Feature.Define("ThermalEnergy Control Panel and target HUD discovery probe", f =>
        {
            f.Postfix(typeof(Avalonia.Visual),
                "OnAttachedToVisualTree", typeof(ThermalEnergyControlPanelProbe), nameof(ThermalEnergyControlPanelProbe.AttachedPostfix),
                allOverloads: true);
            f.Postfix(typeof(Avalonia.Visual),
                "OnDetachedFromVisualTree", typeof(ThermalEnergyControlPanelProbe), nameof(ThermalEnergyControlPanelProbe.DetachedPostfix),
                allOverloads: true);
        });
    }

    public static void Tick()
    {
        BlockCompositions?.Run(BlockRawBake.Tick);
        ThermalProfiles?.Run(BlockThermalProfileBake.Tick); // after RawBaker: reads its output
        ThermalEnergy?.Run(BlockThermalEnergyWatch.Tick); // after profiles: initializes supported blocks
    }
}
