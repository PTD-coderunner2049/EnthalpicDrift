using System.Text.Json;

namespace EnthalpicDrift.Thersys.Shared;

internal sealed record ThermalEnergyEntry(string BlockKey, double ThermalEnergy);

internal sealed record ThermalEnergySnapshot(int Version, string WorldId, List<ThermalEnergyEntry> Blocks);

/// <summary>Versioned sidecar persistence for initialized thermal values in one world.</summary>
internal static class ThermalEnergySnapshotFile
{
    private const int CurrentVersion = 1;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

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
        File.WriteAllText(temporary, JsonSerializer.Serialize(snapshot, Options));
        File.Move(temporary, fullPath, overwrite: true);
    }
}
