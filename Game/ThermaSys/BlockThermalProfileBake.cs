using System.Diagnostics;
using DeltaEnthalpy.ThermaSys;
using DeltaEnthalpy.ThermaSys.Shared;
using SE2Core;

namespace DeltaEnthalpy.Game.ThermaSys;

/// <summary>Rebakes block thermal profiles whenever the material store changes (world load or config edit).</summary>
internal static class BlockThermalProfileBake
{
    private static int _materialRevision;

    public static void Tick()
    {
        if (_materialRevision == RawBakerStore.Revision)
            return;
        _materialRevision = RawBakerStore.Revision;

        var config = SharedConfig.Current;
        var watch = Stopwatch.StartNew();
        var profiles = config.Toggles.ThermalProfileBake
            ? ThermalProfileBaker.Bake(RawBakerStore.All, config.Modifiers)
            : new List<BlockThermalProfile>();
        BlockThermalProfileStore.Replace(profiles); // also clears the previous world's thermal profiles
        if (profiles.Count == 0)
            return;

        Log.Write($"Block thermal profiles: {profiles.Count} baked in {watch.ElapsedMilliseconds} ms "
            + $"(X = {config.Modifiers.X}, O = {config.Modifiers.O}).");
        if (!config.Toggles.ExportCsv)
            return;
        try
        {
            string folder = BakerOutputPaths.GetFolder("ThermalProfileBaker");
            ThermalProfileBaker.WriteCsv(folder, profiles);
            Log.Write($"Block thermal profiles written to {folder}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Could not write block thermal profiles (is the CSV open in Excel?): {ex.Message}");
        }
    }
}
