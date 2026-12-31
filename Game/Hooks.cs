using EnthalpicDrift.Game.Thersys;
using SE2Core;

namespace EnthalpicDrift.Game;

[FeatureDeclarations]
internal static class Hooks
{
    public static Feature BlockCompositions = null!;

    public static void Declare()
    {
        BlockCompositions = Feature.Define("RawBaker", _ => { });
    }

    public static void Tick()
    {
        BlockCompositions?.Run(BlockRawBake.Tick);
    }
}
