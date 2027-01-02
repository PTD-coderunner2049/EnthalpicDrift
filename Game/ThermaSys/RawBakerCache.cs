using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DeltaEnthalpy.ThermaSys.Baker;
using SE2Core;

namespace DeltaEnthalpy.Game.ThermaSys;

/// <summary>Persistent cache for the result of the raw-material bake.</summary>
internal static class RawBakerCache
{
    // Raise this whenever RawRecipeBaker or BakeResult changes, so old cache files are ignored.
    private const int BakerVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public static string Fingerprint(IEnumerable<BlockData> blocks,
        IReadOnlyDictionary<string, ItemData> items, IEnumerable<RecipeData> recipes)
    {
        // The inputs are sorted so dictionary/enumeration order cannot invalidate a cache.
        var snapshot = new
        {
            Version = BakerVersion,
            Blocks = blocks.OrderBy(x => x.Id, StringComparer.Ordinal),
            Items = items.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Value),
            Recipes = recipes.OrderBy(x => x.Id, StringComparer.Ordinal),
        };
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot, JsonOptions));
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static BakeResult? TryRead(string fingerprint)
    {
        try
        {
            string path = Path.Combine(Folder, fingerprint + ".json");
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<BakeResult>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Write($"Could not read raw bake cache: {ex.Message}");
            return null;
        }
    }

    public static void Write(string fingerprint, BakeResult result)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, fingerprint + ".json");
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(result, JsonOptions));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Could not write raw bake cache: {ex.Message}");
        }
    }

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SpaceEngineers2", Log.Short, "Caches", "RawBaker");
}
