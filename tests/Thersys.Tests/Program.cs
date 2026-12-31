using EnthalpicDrift.Thersys.Baker;
using EnthalpicDrift.Thersys.Shared;

// Ore "fe" and "si" (1 kg); 2 fe -> 1 plate; 1 plate + 3 si -> 2 motor.
var items = new[]
{
    new ItemData("fe", "Iron", true, 1), new ItemData("si", "Silicon", true, 1),
    new ItemData("plate", "Plate", false, 2), new ItemData("motor", "Motor", false, 2),
    new ItemData("loop", "Loop", false, 1), new ItemData("orphan", "Orphan", false, 1),
}.ToDictionary(i => i.Id);
static ItemAmountData A(string id, double n) => new(id, n);
var recipes = new[]
{
    new RecipeData("r1", [A("fe", 2)], [A("plate", 1)]),
    new RecipeData("r2", [A("plate", 1), A("si", 3)], [A("motor", 2)]),
    new RecipeData("r3", [A("fe", 5)], [A("plate", 1)]),
    new RecipeData("r4", [A("loop", 1)], [A("loop", 1)]),
};
BakeResult Bake(params ItemAmountData[] parts) => RawRecipeBaker.Bake([new BlockData("b", "Block", parts)], items, recipes);
double Kg(BakeResult r, string id) => r.Compositions[0].Materials.Single(m => m.ItemId == id).MassKg;

// Add a line per test. Run: dotnet run --project tests\Thersys.Tests
var tests = new (string Name, Func<bool> Run)[]
{
    ("A new block carries no flag", () => new BlockState().Flag == ThermalFlag.None),
    ("Components expand to ore mass and merge", () =>
    {
        var r = Bake(A("plate", 3), A("motor", 4)); // 6 fe + (4 fe + 6 si)
        return Kg(r, "fe") == 10 && Kg(r, "si") == 6 && r.Compositions[0].Materials.Count == 2;
    }),
    ("The cheaper of two recipes is used and reported", () =>
        Kg(Bake(A("plate", 1)), "fe") == 2 && Bake(A("plate", 1)).Issues.Any(i => i.Kind == "recipe choice")),
    ("A missing recipe skips the block", () => Bake(A("plate", 1), A("orphan", 1)).Compositions.Count == 0),
    ("A recipe cycle skips the block", () => Bake(A("loop", 1)).Issues[0].Detail.Contains("cycle")),
    ("Blocks sharing a name show their total mass", () =>
        RawRecipeBaker.Bake([new BlockData("s", "Block", [A("plate", 1)]), new BlockData("l", "Block", [A("plate", 2)])], items, recipes)
            .Compositions.Select(p => p.BlockName).Order().SequenceEqual(["Block [2 kg]", "Block [4 kg]"])),
    ("CSV uses dot decimals on a comma-decimal PC", () =>
    {
        System.Globalization.CultureInfo.CurrentCulture = new("vi-VN");
        var dir = Path.Combine(Path.GetTempPath(), "thersys-test-" + Guid.NewGuid());
        RawRecipeCsv.Write(dir, Bake(A("plate", 0.25)));
        var text = File.ReadAllText(Path.Combine(dir, RawRecipeCsv.CompositionsFile));
        Directory.Delete(dir, true);
        return text.Contains("Block,b,Iron,0.5");
    }),
};

int failed = 0;
foreach (var (name, run) in tests)
{
    bool ok;
    try { ok = run(); }
    catch (Exception ex) { Console.WriteLine(ex.Message); ok = false; }
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
}
return failed == 0 ? 0 : 1;
