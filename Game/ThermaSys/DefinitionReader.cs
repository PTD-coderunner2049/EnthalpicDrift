using System.Globalization;
using System.Reflection;
using DeltaEnthalpy.ThermaSys.Baker;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace DeltaEnthalpy.Game.ThermaSys;

/// <summary>Copies block, recipe and item definitions out of the game into plain ThermaSys data.</summary>
internal static class DefinitionReader
{
    public static (List<BlockData> Blocks, Dictionary<string, ItemData> Items, List<RecipeData> Recipes) Read()
    {
        var definitions = Singleton<DefinitionManager>.Instance;
        var items = new Dictionary<string, ItemData>();
        var blocks = new List<BlockData>();
        var recipes = new Dictionary<string, RecipeData>();

        List<ItemAmountData> Copy(IEnumerable<ItemAmount> amounts, bool wholeUnits)
        {
            var list = new List<ItemAmountData>();
            foreach (var entry in amounts)
            {
                ItemDefinition item = entry.Item;
                string id = item.Guid.ToString();
                if (!items.ContainsKey(id))
                    items[id] = ReadItem(id, item);
                double amount = Number(entry.Amount);
                list.Add(new(id, wholeUnits ? Math.Ceiling(amount) : amount));
            }
            return list;
        }

        // A block's name can sit on the composite definition that contains its CubeBlockDefinition.
        var composites = new Dictionary<string, object>();
        foreach (EntityCompositeDefinition composite in definitions.GetDefinitionsOfTypeAndDescendants<EntityCompositeDefinition>())
            foreach (var part in composite.Definitions.OfType<CubeBlockDefinition>())
                composites.TryAdd(part.Guid.ToString(), composite);

        foreach (CubeBlockDefinition block in definitions.GetDefinitionsOfTypeAndDescendants<CubeBlockDefinition>())
        {
            var id = block.Guid.ToString();
            var name = BlockName(block, composites.GetValueOrDefault(id)) ?? id;
            blocks.Add(new(id, name, Copy(block.Items, wholeUnits: true)));
        }

        // Only recipes some converter offers, so unused definitions cannot affect the result.
        foreach (ItemConverterDefinition converter in definitions.GetDefinitionsOfTypeAndDescendants<ItemConverterDefinition>())
            foreach (var category in converter.RecipeDefinitions)
                foreach (var group in category.Value)
                    foreach (var recipe in group.Recipes)
                    {
                        var id = recipe.Guid.ToString();
                        if (!recipes.ContainsKey(id))
                            recipes[id] = new(id, Copy(recipe.Inputs, false), Copy(recipe.Outputs, false));
                    }

        return (blocks, items, recipes.Values.ToList());
    }

    private static bool _loggedMissingName;

    /// <summary>The name a player sees, in the game's language. Null when none of the sources has one.</summary>
    private static string? BlockName(object block, object? composite)
    {
        var sources = composite == null ? new[] { block } : new[] { block, composite };
        // The full type name includes the size; UIData.Name is the name without it.
        foreach (var path in new[] { "LocalizableBlockTypeDisplayName", "UIData.Name", "DisplayName" })
            foreach (var source in sources)
            {
                object? value = source;
                foreach (var part in path.Split('.'))
                    value = value == null ? null : Member(value, part);
                if (Text(value) is { } name)
                    return name;
            }

        if (!_loggedMissingName)
        {
            _loggedMissingName = true;
            foreach (var source in sources)
            {
                Log.Write($"Block name not found. {Describe(source)}");
                if (Member(source, "UIData") is { } ui)
                    Log.Write($"  UIData: {Describe(ui)}");
            }
        }
        return null;
    }

    private static string Describe(object target) =>
        $"{target.GetType().Name} members: " + string.Join(", ", target.GetType()
            .GetMembers(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => m switch
            {
                PropertyInfo p => $"{p.PropertyType.Name} {p.Name}",
                FieldInfo f => $"{f.FieldType.Name} {f.Name}",
                _ => null,
            })
            .Where(s => s != null));

    private static bool _loggedMissingMass;

    private static ItemData ReadItem(string id, ItemDefinition item)
    {
        string name = item.DisplayName.EvaluateText();
        object? mass = Member(item, "MassPerUnit") ?? Member(item, "Mass");
        if (mass == null && !_loggedMissingMass)
        {
            _loggedMissingMass = true;
            var members = item.GetType().GetMembers(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m is PropertyInfo or FieldInfo).Select(m => m.Name);
            Log.Write($"Item unit mass not found. {item.GetType().Name} members: {string.Join(", ", members)}");
        }
        return new(id, string.IsNullOrWhiteSpace(name) ? id : name, item.Type.ToString() == "Ore",
            mass == null ? null : Number(mass));
    }

    // Reflection for members whose exact type is not confirmed.
    private static object? Member(object target, string name)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            if (type.GetProperty(name, flags | BindingFlags.DeclaredOnly) is { } p) return p.GetValue(target);
            if (type.GetField(name, flags | BindingFlags.DeclaredOnly) is { } f) return f.GetValue(target);
        }
        return null;
    }

    private static string? Text(object? value)
    {
        if (value == null) return null;
        var evaluate = value.GetType().GetMethods().FirstOrDefault(m => m.Name == "EvaluateText" && m.ReturnType == typeof(string));
        var text = evaluate == null
            ? value.ToString()
            : (string?)evaluate.Invoke(value, new object?[evaluate.GetParameters().Length]);
        // Reject a bare type name or an unresolved {tag}. Plain spaces keep "5 m" searchable.
        if (string.IsNullOrWhiteSpace(text) || text == value.GetType().ToString() || text.Contains('{'))
            return null;
        return text.Replace('\u00A0', ' ').Trim();
    }

    /// <summary>Reads the game's numeric types (FixedPoint and friends) without depending on the PC's locale.</summary>
    private static double Number(object value)
    {
        if (value is IConvertible c) return c.ToDouble(CultureInfo.InvariantCulture);
        var convert = value.GetType().GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name is "op_Implicit" or "op_Explicit"
                && m.GetParameters()[0].ParameterType == value.GetType()
                && (m.ReturnType == typeof(double) || m.ReturnType == typeof(float) || m.ReturnType == typeof(decimal)));
        if (convert != null)
            return Convert.ToDouble(convert.Invoke(null, [value]), CultureInfo.InvariantCulture);
        var text = value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
        return double.Parse(text!, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
