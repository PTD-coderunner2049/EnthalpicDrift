namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>One block type's baked thermal attributes.</summary>
/// <param name="T_s">Temperature (K) at C_s. For display only, not an input to any flag.</param>
internal sealed record BlockThermalProfile(
    string BlockId, string BlockName, double TotalKg, EnthalpyThresholds Thresholds, double T_s,
    double InitialThermalEnergy);

/// <summary>
/// Thermal profiles of the loaded world, keyed by block definition GUID. A block that is not listed takes
/// no part in the heat system (TE-10). Engine thread only.
/// </summary>
internal static class BlockThermalProfileStore
{
    private static Dictionary<string, BlockThermalProfile> _profiles = new();

    public static IReadOnlyCollection<BlockThermalProfile> All => _profiles.Values;

    /// <summary>Goes up on every change, so readers know to drop what they cached.</summary>
    public static int Revision { get; private set; }

    public static bool TryGet(string blockId, out BlockThermalProfile profile) => _profiles.TryGetValue(blockId, out profile!);

    public static void Replace(IEnumerable<BlockThermalProfile> profiles)
    {
        _profiles = profiles.ToDictionary(p => p.BlockId);
        Revision++;
    }
}
