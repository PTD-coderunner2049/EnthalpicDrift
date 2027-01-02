namespace DeltaEnthalpy.ThermaSys.Baker;

/// <summary>
/// Expands each block's components through production recipes until only ores remain, then
/// converts the units to kilograms. Amounts are proportional: no batch rounding.
/// When several recipes make an item, the one needing the least raw mass wins (ties: recipe id).
/// A block that cannot be fully expanded gets no composition; it is reported instead of undercounted.
/// </summary>
public sealed class RawRecipeBaker
{
    private readonly IReadOnlyDictionary<string, ItemData> _items;
    private readonly Dictionary<string, List<RecipeData>> _producers = new();
    // Raw units needed for ONE unit of an item. Only successful expansions are cached.
    private readonly Dictionary<string, Dictionary<string, double>> _cache = new();
    private readonly HashSet<string> _path = new();
    private readonly SortedDictionary<string, BakeIssue> _notes = new(StringComparer.Ordinal);

    private RawRecipeBaker(IReadOnlyDictionary<string, ItemData> items, IEnumerable<RecipeData> recipes)
    {
        _items = items;
        foreach (var recipe in recipes.DistinctBy(r => r.Id).OrderBy(r => r.Id, StringComparer.Ordinal))
            foreach (var id in recipe.Outputs.Where(o => o.Amount > 0).Select(o => o.ItemId).Distinct())
            {
                if (!_producers.TryGetValue(id, out var list))
                    _producers[id] = list = new();
                list.Add(recipe);
            }
    }

    public static BakeResult Bake(IEnumerable<BlockData> blocks, IReadOnlyDictionary<string, ItemData> items,
        IEnumerable<RecipeData> recipes)
    {
        var baker = new RawRecipeBaker(items, recipes);
        var compositions = new List<BlockComposition>();
        var failed = new List<BakeIssue>();

        foreach (var block in blocks.OrderBy(b => b.Name, StringComparer.Ordinal).ThenBy(b => b.Id, StringComparer.Ordinal))
        {
            string? why = block.Components.Count == 0 ? "block has no components" : null;
            var total = why == null ? baker.Sum(block.Components, 1, out why) : null;
            var materials = new List<RawMaterialMass>();
            if (total != null)
                foreach (var (id, units) in total)
                {
                    var item = items[id];
                    if (item.MassPerUnit is not double mass || mass <= 0)
                    {
                        why = $"no unit mass for {item.Name}";
                        break;
                    }
                    materials.Add(new(id, item.Name, units * mass));
                }

            if (why != null)
                failed.Add(new("block skipped", $"{block.Name} [{block.Id}]", why));
            else
                compositions.Add(new(block.Id, block.Name, materials.OrderBy(m => m.Name, StringComparer.Ordinal).ToList()));
        }

        // Size variants can share a name: add the total mass so they can be told apart.
        var shared = compositions.GroupBy(p => p.BlockName).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        for (int i = 0; i < compositions.Count; i++)
            if (shared.Contains(compositions[i].BlockName))
            {
                var kg = compositions[i].Materials.Sum(m => m.MassKg);
                compositions[i] = compositions[i] with
                {
                    BlockName = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{compositions[i].BlockName} [{kg:0.###} kg]"),
                };
            }

        return new(compositions, failed.Concat(baker._notes.Values).ToList());
    }

    /// <summary>Raw units for a list of items, or null with the reason.</summary>
    private Dictionary<string, double>? Sum(IEnumerable<ItemAmountData> amounts, double scale, out string? why)
    {
        var total = new Dictionary<string, double>();
        foreach (var amount in amounts)
        {
            var unit = PerUnit(amount.ItemId, out why);
            if (unit == null)
                return null;
            foreach (var (id, units) in unit)
                total[id] = total.GetValueOrDefault(id) + units * amount.Amount * scale;
        }
        why = null;
        return total;
    }

    private Dictionary<string, double>? PerUnit(string itemId, out string? why)
    {
        why = null;
        if (!_items.TryGetValue(itemId, out var item)) { why = $"unknown item {itemId}"; return null; }
        if (item.IsRaw) return new() { [itemId] = 1 };
        if (_cache.TryGetValue(itemId, out var cached)) return cached;
        if (!_producers.TryGetValue(itemId, out var candidates)) { why = $"no recipe makes {item.Name}"; return null; }
        if (!_path.Add(itemId)) { why = $"recipe cycle at {item.Name}"; return null; }

        Dictionary<string, double>? best = null;
        string bestId = "";
        double bestMass = double.MaxValue;
        foreach (var recipe in candidates)
        {
            double made = recipe.Outputs.Where(o => o.ItemId == itemId).Sum(o => o.Amount);
            var raw = Sum(recipe.Inputs, 1 / made, out var reason);
            if (raw == null || raw.Count == 0) { why = reason ?? $"recipe for {item.Name} has no inputs"; continue; }
            double mass = raw.Sum(kv => kv.Value * (_items[kv.Key].MassPerUnit ?? 1));
            if (mass < bestMass - 1e-9) { best = raw; bestMass = mass; bestId = recipe.Id; }
        }
        _path.Remove(itemId);

        if (best == null) return null;
        why = null;
        if (candidates.Count > 1)
            _notes[itemId] = new("recipe choice", item.Name, $"{candidates.Count} recipes; used {bestId} (least raw mass)");
        return _cache[itemId] = best;
    }
}
