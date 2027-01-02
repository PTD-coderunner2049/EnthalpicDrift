namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Live thermal states keyed by a game-adapter-defined placed-block key.</summary>
internal static class BlockThermalStateStore
{
    private static readonly Dictionary<string, BlockThermalState> States = new(StringComparer.Ordinal);
    public static int Revision { get; private set; }

    public static IReadOnlyDictionary<string, BlockThermalState> All => States;

    /// <summary>Creates an uninitialized state if none exists. Existing state is never changed.</summary>
    public static BlockThermalState GetOrCreate(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!States.TryGetValue(key, out var state))
        {
            States[key] = state = new BlockThermalState();
            Revision++;
        }
        return state;
    }

    /// <summary>Initializes once. A real value of zero remains distinguishable from uninitialized.</summary>
    public static bool TryInitialize(string key, double initialThermalEnergy)
    {
        if (!double.IsFinite(initialThermalEnergy) || initialThermalEnergy < 0)
            throw new ArgumentOutOfRangeException(nameof(initialThermalEnergy));
        var state = GetOrCreate(key);
        if (state.IsInitialized)
            return false;
        state.ThermalEnergy = initialThermalEnergy;
        state.IsInitialized = true;
        Revision++;
        return true;
    }

    public static bool TryGet(string key, out BlockThermalState state) => States.TryGetValue(key, out state!);

    /// <summary>Restores persisted state without reinitializing it from the current profile.</summary>
    public static bool Restore(string key, double thermalEnergy)
    {
        if (!double.IsFinite(thermalEnergy) || thermalEnergy < 0)
            return false;
        var state = GetOrCreate(key);
        state.ThermalEnergy = thermalEnergy;
        state.IsInitialized = true;
        Revision++;
        return true;
    }

    public static bool Remove(string key)
    {
        bool removed = States.Remove(key);
        if (removed) Revision++;
        return removed;
    }

    public static void Clear()
    {
        if (States.Count == 0) return;
        States.Clear();
        Revision++;
    }

    public static void Restore(IEnumerable<ThermalEnergyEntry> entries)
    {
        States.Clear();
        foreach (var entry in entries)
            Restore(entry.BlockKey, entry.ThermalEnergy);
        Revision++;
    }

    public static void KeepOnlyInLoadedGrids(IReadOnlySet<string> activeKeys, IReadOnlySet<int> loadedGridIds)
    {
        string[] removed = States.Keys.Where(key =>
        {
            int slash = key.IndexOf('/');
            return slash > 0 && int.TryParse(key.AsSpan(0, slash), out int id)
                && loadedGridIds.Contains(id) && !activeKeys.Contains(key);
        }).ToArray();
        if (removed.Length == 0) return;
        foreach (var key in removed) States.Remove(key);
        Revision++;
    }

    public static List<ThermalEnergyEntry> Snapshot() => States
        .Where(pair => pair.Value.IsInitialized)
        .Select(pair => new ThermalEnergyEntry(pair.Key, pair.Value.ThermalEnergy))
        .OrderBy(entry => entry.BlockKey, StringComparer.Ordinal).ToList();
}
