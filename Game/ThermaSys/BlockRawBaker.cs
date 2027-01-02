using System.Diagnostics;
using DeltaEnthalpy.ThermaSys.Baker;
using DeltaEnthalpy.ThermaSys.Shared;
using SE2Core;

namespace DeltaEnthalpy.Game.ThermaSys;

/// <summary>Bakes block compositions once per world load and writes them for review. Engine thread only.</summary>
internal static class BlockRawBaker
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
            RawBakerStore.Clear();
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
        if (!toggles.RawBaker || _attempts >= MaxAttempts)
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

        string fingerprint = RawBakerCache.Fingerprint(blocks, items, recipes);
        var result = toggles.UseBakeCache ? RawBakerCache.TryRead(fingerprint) : null;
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
        RawBakerCache.Write(fingerprint, result);
        Publish(result);

        WriteReview(BakerOutputPaths.GetFolder("RawBaker"), result, blocks.Count, recipes.Count,
            watch.ElapsedMilliseconds, fromCache: false);
    }

    private static void Publish(BakeResult result)
    {
        _result = result;
        _configRevision = SharedConfig.Revision;
        foreach (var ore in RawBakerStore.Publish(result, SharedConfig.Current.OreNames))
            Log.Write($"Ore matches no material: {ore}. Add it to oreNames in config.jsonc if it should.");
        Log.Write($"RawBaker store: {RawBakerStore.All.Count(b => b.Incompatible == null)} of {RawBakerStore.All.Count} baked blocks usable.");
    }

    private static void WriteReview(string? folder, BakeResult result, int blockCount, int recipeCount,
        long elapsedMilliseconds, bool fromCache)
    {
        if (folder == null)
            folder = BakerOutputPaths.GetFolder("RawBaker");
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
