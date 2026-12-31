using System.Diagnostics;
using EnthalpicDrift.Thersys;
using EnthalpicDrift.Thersys.Shared;
using SE2Core;

namespace EnthalpicDrift.Game.Thersys;

/// <summary>Rebakes block thermal profiles whenever the material store changes (world load or config edit).</summary>
internal static class BlockThermalProfileBake
{
    private static int _materialRevision;

    public static void Tick()
    {
        if (_materialRevision == RawBakeStore.Revision)
            return;
        _materialRevision = RawBakeStore.Revision;

        var config = SharedConfig.Current;
        var watch = Stopwatch.StartNew();
        var profiles = config.Toggles.ThermalProfileBake
            ? ThermalProfileBaker.Bake(RawBakeStore.All, config.Modifiers)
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
            string folder = Path.Combine(Path.GetDirectoryName(Log.Path)
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", Log.Short),
                "Baker");
            ThermalProfileBaker.WriteCsv(folder, profiles);
            Log.Write($"Block thermal profiles written to {folder}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Could not write block thermal profiles (is the CSV open in Excel?): {ex.Message}");
        }
    }
}
