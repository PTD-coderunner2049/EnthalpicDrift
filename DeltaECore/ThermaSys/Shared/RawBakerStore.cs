using DeltaEnthalpy.ThermaSys.Baker;

namespace DeltaEnthalpy.ThermaSys.Shared;

/// <param name="MassKg">Indexed by <see cref="Material"/>.</param>
/// <param name="Incompatible">Why the heat system must skip this block (TE-10), or null.</param>
public sealed record BlockRawMaterials(string BlockId, string BlockName, IReadOnlyList<double> MassKg, string? Incompatible)
{
    public double TotalKg => MassKg.Sum();
}

/// <summary>
/// Block type to material masses for the loaded world: the RawBaker output in material-table columns.
/// Other features read from here. A block that is not listed could not be baked. Engine thread only.
/// </summary>
public static class RawBakerStore
{
    private static readonly string[] Names =
        { "silicon", "titanium", "chromium", "iron", "magnesium", "nickel", "cobalt", "copper", "platinum", "silver", "gold", "lead" };

    private static Dictionary<string, BlockRawMaterials> _blocks = new();

    public static IReadOnlyCollection<BlockRawMaterials> All => _blocks.Values;

    /// <summary>Goes up on every change, so readers know to rebuild what they derived.</summary>
    public static int Revision { get; private set; }

    public static bool TryGet(string blockId, out BlockRawMaterials block) => _blocks.TryGetValue(blockId, out block!);

    public static void Clear()
    {
        _blocks = new();
        Revision++;
    }

    /// <summary>Replaces the table. Returns the ores that match no material, as "name [id]".</summary>
    public static IReadOnlyList<string> Publish(BakeResult result, IReadOnlyDictionary<string, string> oreNames)
    {
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        var blocks = new Dictionary<string, BlockRawMaterials>();
        foreach (var block in result.Compositions)
        {
            var mass = new double[ThermaSysThermalTable.MaterialCount];
            string? why = null;
            foreach (var ore in block.Materials)
            {
                if (Find(ore, oreNames) is { } material)
                    mass[(int)material] += ore.MassKg;
                else
                {
                    why ??= $"unsupported material {ore.Name}";
                    unknown.Add($"{ore.Name} [{ore.ItemId}]");
                }
            }
            blocks[block.BlockId] = new(block.BlockId, block.BlockName, Array.AsReadOnly(mass), why);
        }
        _blocks = blocks;
        Revision++;
        return unknown.ToList();
    }

    private static Material? Find(RawMaterialMass ore, IReadOnlyDictionary<string, string> oreNames)
    {
        // Configured entries first: ore names follow the game's language.
        if (oreNames.TryGetValue(ore.ItemId, out var symbol) || oreNames.TryGetValue(ore.Name, out symbol))
            return Enum.TryParse(symbol, true, out Material chosen) && Enum.IsDefined(chosen) ? chosen : null;

        foreach (var word in ore.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = Array.FindIndex(Names, n => n.Equals(word, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) return (Material)i;
        }
        return null;
    }
}
