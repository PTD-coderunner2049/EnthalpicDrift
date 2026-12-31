using System.Diagnostics;
using EnthalpicDrift.Thersys.Baker;
using SE2Core;

namespace EnthalpicDrift.Game.Thersys;

/// <summary>Bakes block compositions once per world load and writes them for review. Engine thread only.</summary>
internal static class BlockRawBake
{
    private const int MaxAttempts = 30; // ticks are about 1 s apart

    private static object? _session;
    private static bool _done;
    private static int _attempts;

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
        }
        if (_session == null || _done || _attempts >= MaxAttempts)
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

        var result = RawRecipeBaker.Bake(blocks, items, recipes);
        Compositions = result.Compositions.ToDictionary(p => p.BlockId);

        var folder = Path.Combine(Path.GetDirectoryName(Log.Path)
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SpaceEngineers2", Log.Short),
            "BakerReviews");
        Log.Write($"Block compositions: {result.Compositions.Count} of {blocks.Count} baked from {recipes.Count} recipes in {watch.ElapsedMilliseconds} ms.");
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
