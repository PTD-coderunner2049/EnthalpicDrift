using System.Diagnostics;
using EnthalpicDrift.Thersys.Baker;
using EnthalpicDrift.Thersys.Shared;
using SE2Core;

namespace EnthalpicDrift.Game.Thersys;

/// <summary>Bakes block compositions once per world load and writes them for review. Engine thread only.</summary>
internal static class BlockRawBake
{
    private const int MaxAttempts = 30; // ticks are about 1 s apart

    private static object? _session;
    private static bool _done;
    private static int _attempts;
    private static BakeResult? _result;
    private static int _configRevision;

    /// <summary>Compositions of the current world, keyed by CubeBlockDefinition Guid.</summary>
    public static IReadOnlyDictionary<string, BlockComposition> Compositions { get; private set; } =
        new Dictionary<string, BlockComposition>();

    public static void Tick()
    {
        // The client session exists both when hosting and when joining.
        if (!ReferenceEquals(Sessions.Client, _session))
        {
            _session = Sessions.Client;
            _done = false;
            _attempts = 0;
            Compositions = new Dictionary<string, BlockComposition>();
            _result = null;
            RawBakeStore.Clear();
        }
        if (_session == null)
            return;
        var toggles = SharedConfig.Current.Toggles;
        if (_done)
        {
            // An edited ore name applies without reloading the world.
            if (_result != null && _configRevision != SharedConfig.Revision)
                Publish(_result);
            return;
        }
        if (!toggles.RawBake || _attempts >= MaxAttempts)
            return;
        _attempts++;

        var watch = Stopwatch.StartNew();
        var (blocks, items, recipes) = DefinitionReader.Read();
        if (blocks.Count == 0 || recipes.Count == 0)
        {
            if (_attempts == MaxAttempts)
                Log.Write($"Block composition bake gave up: {blocks.Count} blocks, {recipes.Count} recipes.");
            return; // definitions not ready yet
        }
        _done = true;

        string fingerprint = RawBakeCache.Fingerprint(blocks, items, recipes);
        var result = toggles.UseBakeCache ? RawBakeCache.TryRead(fingerprint) : null;
        if (result != null)
        {
            Compositions = result.Compositions.ToDictionary(p => p.BlockId);
            Publish(result);
            Log.Write($"Loaded {result.Compositions.Count} block compositions from cache.");
            WriteReview(folder: null, result, blocks.Count, recipes.Count, watch.ElapsedMilliseconds, fromCache: true);
            return;
        }

        result = RawRecipeBaker.Bake(blocks, items, recipes);
        Compositions = result.Compositions.ToDictionary(p => p.BlockId);
        RawBakeCache.Write(fingerprint, result);
        Publish(result);

        WriteReview(Path.Combine(Path.GetDirectoryName(Log.Path)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", Log.Short),
            "Baker"), result, blocks.Count, recipes.Count, watch.ElapsedMilliseconds, fromCache: false);
    }

    private static void Publish(BakeResult result)
    {
        _result = result;
        _configRevision = SharedConfig.Revision;
        foreach (var ore in RawBakeStore.Publish(result, SharedConfig.Current.OreNames))
            Log.Write($"Ore matches no material: {ore}. Add it to oreNames in config.jsonc if it should.");
        Log.Write($"RawBake store: {RawBakeStore.All.Count(b => b.Incompatible == null)} of {RawBakeStore.All.Count} baked blocks usable.");
    }

    private static void WriteReview(string? folder, BakeResult result, int blockCount, int recipeCount,
        long elapsedMilliseconds, bool fromCache)
    {
        if (folder == null)
            folder = Path.Combine(Path.GetDirectoryName(Log.Path)
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", Log.Short),
                "Baker");
        Log.Write($"Block compositions: {result.Compositions.Count} of {blockCount} {(fromCache ? "loaded from cache" : "baked")} from {recipeCount} recipes in {elapsedMilliseconds} ms.");
        if (!SharedConfig.Current.Toggles.ExportCsv)
            return;
        try
        {
            RawRecipeCsv.Write(folder, result);
            Log.Write($"Block compositions written to {folder}");
        }
        catch (IOException ex)
        {
            Log.Write($"Could not write block compositions (is the CSV open in Excel?): {ex.Message}");
        }
    }
}
