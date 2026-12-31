using EnthalpicDrift.Thersys;
using EnthalpicDrift.Thersys.Baker;
using EnthalpicDrift.Thersys.Enthalpy;
using EnthalpicDrift.Thersys.Temperature;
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

// Design doc example: 100 kg Fe + 20 kg Si.
var example = new double[ThersysThermalTable.MaterialCount];
example[(int)Material.Fe] = 100;
example[(int)Material.Si] = 20;
static bool Near(double actual, double expected, double within = 0.05) => Math.Abs(actual - expected) <= within;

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
    ("Every material has latent heat and energy never falls", () =>
        Enum.GetValues<Material>().All(m => ThersysThermalTable.Default.LatentHeat(m) > 0
            && Enumerable.Range(1, ThersysThermalTable.Default.EnergyTemperatures.Count - 1)
                .All(row => ThersysThermalTable.Default.EnergyAt(row, m) >= ThersysThermalTable.Default.EnergyAt(row - 1, m)))),
    ("E(T) agrees with c(T)", () =>
    {
        var table = ThersysThermalTable.Default;
        foreach (var m in Enum.GetValues<Material>())
        {
            double sum = 0;
            for (int row = 1; row < table.EnergyTemperatures.Count; row++)
            {
                double t = table.EnergyTemperatures[row], before = table.EnergyTemperatures[row - 1];
                if (t == before)
                    sum += t == table.MeltingPoint(m) ? table.LatentHeat(m) : 0;
                else
                {
                    int heat = table.HeatTemperatures.ToList().IndexOf(before == 0 ? t : before);
                    sum += table.SpecificHeat(heat, m) * (t - before) / (before == 0 ? 2e6 : 1e6);
                }
                if (Math.Abs(sum - table.EnergyAt(row, m)) > 0.006) return false;
            }
        }
        return true;
    }),
    ("The store puts ore mass in material columns", () =>
    {
        var result = new BakeResult([new BlockComposition("b", "Block",
            [new("1", "Iron Ore", 10), new("2", "Silicium", 2)])], []);
        var unknown = RawBakeStore.Publish(result, new Dictionary<string, string> { ["Silicium"] = "Si" });
        return unknown.Count == 0 && RawBakeStore.TryGet("b", out var b)
            && b.MassKg[(int)Material.Fe] == 10 && b.MassKg[(int)Material.Si] == 2 && b.Incompatible == null;
    }),
    ("An unsupported ore marks the block incompatible", () =>
        RawBakeStore.Publish(new BakeResult([new BlockComposition("u", "Block", [new("9", "Uranium", 1)])], []),
            new Dictionary<string, string>()).Count == 1
        && RawBakeStore.TryGet("u", out var u) && u.Incompatible != null),
    ("Config keeps defaults for missing and bad values", () =>
    {
        var c = ModConfig.Parse("{ // note\n \"modifiers\": { \"X\": 7, \"O\": 0.5 }, }", _ => { });
        return c.Modifiers.X == 0.35 && c.Modifiers.O == 0.5 && c.Modifiers.Zup == 3 && c.Toggles.RawBake;
    }),
    ("Config file is created, reloaded and the breaker read", () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var file = Path.Combine(dir, SharedConfig.ConfigFileName);
        SharedConfig.Refresh(dir, _ => { });
        bool created = File.Exists(file) && SharedConfig.SimEnabled;
        File.WriteAllText(file, "{ \"toggles\": { \"simBreaker\": true, \"exportCsv\": false } }");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));
        SharedConfig.Refresh(dir, _ => { });
        bool ok = created && !SharedConfig.SimEnabled && !SharedConfig.Current.Toggles.ExportCsv;
        File.WriteAllText(file, "broken");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(10));
        SharedConfig.Refresh(dir, _ => { });
        // A damaged file is rebuilt, so every setting returns to its default.
        ok &= SharedConfig.SimEnabled && SharedConfig.Current.Toggles.ExportCsv
            && File.ReadAllText(file) == ModConfig.DefaultJsonc;
        Directory.Delete(dir, true);
        return ok;
    }),
    ("Thresholds of the doc example", () =>
    {
        var c = ThresholdCalculator.Calculate(example, ThersysThermalTable.Default, 0.30, 0.8);
        return Near(c.C_z, 1.286, 0.001) && Near(c.C_f, 7.67, 0.001) && Near(c.C_m, 179.14) && Near(c.C_s, 143.32)
            && Near(c.C_l, 199.92) && c.T_l == 1768;
    }),
    ("A share met by the first material stops at its melting point", () =>
        ThresholdCalculator.Calculate(example, ThersysThermalTable.Default, 0.10, 0.8).T_l == 1687),
    ("Materials sharing a melting row use a weighted latent heat", () =>
    {
        var mass = new double[ThersysThermalTable.MaterialCount];
        mass[(int)Material.Cu] = 10;
        mass[(int)Material.Au] = 30;
        var table = ThersysThermalTable.Default;
        var c = ThresholdCalculator.Calculate(mass, table, 0.5, 0.8);
        double solid = table.BlockEnergy(table.RowAt(1358), mass);
        double latent = (10 * table.LatentHeat(Material.Cu) + 30 * table.LatentHeat(Material.Au)) / 40;
        return c.T_l == 1358 && Near(c.C_m, solid + 20 * latent, 1e-9);
    }),
    ("T(E) of the doc example, a plateau and both ends", () =>
    {
        double T(double e) => TemperatureLookup.FromEnergy(e, example, ThersysThermalTable.Default);
        return Near(T(100), 1309.7, 0.1) && T(143.32) == 1687 && T(0) == 0 && T(1e9) == 2180;
    }),
    ("Thermal profiles skip incompatible blocks and follow the modifiers", () =>
    {
        var blocks = new[]
        {
            new BlockRawMaterials("ok", "Block", example, null),
            new BlockRawMaterials("no", "Other", example, "unsupported material"),
        };
        var profiles = ThermalProfileBaker.Bake(blocks, new Modifiers { X = 0.30, O = 0.5 });
        return profiles.Count == 1 && profiles[0].BlockId == "ok" && profiles[0].TotalKg == 120
            && Near(profiles[0].Thresholds.C_s, 89.57);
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
