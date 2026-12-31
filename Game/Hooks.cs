using EnthalpicDrift.Game.Thersys;
using SE2Core;

namespace EnthalpicDrift.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature BlockCompositions = null!;

    public static Feature ThermalProfiles = null!;

    public static void Declare()
    {
        BlockCompositions = Feature.Define("RawBaker", _ => { });
        ThermalProfiles = Feature.Define("ThermalProfileBaker", _ => { });
    }

    public static void Tick()
    {
        BlockCompositions?.Run(BlockRawBake.Tick);
        ThermalProfiles?.Run(BlockThermalProfileBake.Tick); // after RawBaker: reads its output
    }
}
