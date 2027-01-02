using System.Text.Json;

namespace DeltaEnthalpy.ThermaSys.Shared;

internal sealed record ThermalEnergyEntry(string BlockKey, double ThermalEnergy);

internal sealed record ThermalEnergySnapshot(int Version, string WorldId, List<ThermalEnergyEntry> Blocks);

/// <summary>Versioned sidecar persistence for initialized thermal values in one world.</summary>
internal static class ThermalEnergySnapshotFile
{
    private const int CurrentVersion = 1;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip };
    private const string JsoncHeader = "// Thermal energy sidecar for one Space Engineers 2 world. ThermalTracer restores these per-block energy values on load and updates this file as block state changes." + "\n";

    public static ThermalEnergySnapshot Create(string worldId, IEnumerable<ThermalEnergyEntry> blocks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        return new(CurrentVersion, worldId, blocks.OrderBy(b => b.BlockKey, StringComparer.Ordinal).ToList());
    }

    public static bool TryRead(string path, string expectedWorldId, out ThermalEnergySnapshot snapshot)
    {
        snapshot = null!;
        try
        {
            var read = JsonSerializer.Deserialize<ThermalEnergySnapshot>(File.ReadAllText(path), Options);
            if (read == null || read.Version != CurrentVersion || read.WorldId != expectedWorldId || read.Blocks == null
                || read.Blocks.Any(b => string.IsNullOrWhiteSpace(b.BlockKey) || !double.IsFinite(b.ThermalEnergy) || b.ThermalEnergy < 0)
                || read.Blocks.Select(b => b.BlockKey).Distinct(StringComparer.Ordinal).Count() != read.Blocks.Count)
                return false;
            snapshot = read;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>If path is missing, writes it from the newest valid legacy file and returns that file's path.</summary>
    public static string? Migrate(string path, string worldId, IEnumerable<string> legacyPaths)
    {
        if (File.Exists(path))
            return null;
        foreach (string source in legacyPaths.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc))
        {
            if (!TryRead(source, worldId, out var snapshot))
                continue;
            WriteAtomic(path, snapshot);
            return source;
        }
        return null;
    }

    public static void WriteAtomic(string path, ThermalEnergySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Version != CurrentVersion || string.IsNullOrWhiteSpace(snapshot.WorldId)
            || snapshot.Blocks.Any(b => string.IsNullOrWhiteSpace(b.BlockKey) || !double.IsFinite(b.ThermalEnergy) || b.ThermalEnergy < 0)
            || snapshot.Blocks.Select(b => b.BlockKey).Distinct(StringComparer.Ordinal).Count() != snapshot.Blocks.Count)
            throw new ArgumentException("Thermal energy snapshot is invalid.", nameof(snapshot));
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporary = fullPath + ".tmp";
        File.WriteAllText(temporary, JsoncHeader + JsonSerializer.Serialize(snapshot, Options));
        File.Move(temporary, fullPath, overwrite: true);
    }
}
