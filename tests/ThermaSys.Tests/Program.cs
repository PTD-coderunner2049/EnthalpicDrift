using DeltaEnthalpy.ThermaSys;
using DeltaEnthalpy.ThermaSys.Baker;
using DeltaEnthalpy.ThermaSys.Enthalpy;
using DeltaEnthalpy.ThermaSys.Temperature;
using DeltaEnthalpy.ThermaSys.Shared;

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
var example = new double[ThermaSysThermalTable.MaterialCount];
example[(int)Material.Fe] = 100;
example[(int)Material.Si] = 20;
static bool Near(double actual, double expected, double within = 0.05) => Math.Abs(actual - expected) <= within;

// Add a line per test. Run: dotnet run --project tests\ThermaSys.Tests
var tests = new (string Name, Func<bool> Run)[]
{
    ("A new block thermal state carries no flag", () => new BlockThermalState().Flag == ThermalFlag.None),
    ("Block thermal state distinguishes uninitialized from zero energy", () =>
    {
        BlockThermalStateStore.Clear();
        var state = BlockThermalStateStore.GetOrCreate("zero");
        bool before = !state.IsInitialized && state.ThermalEnergy == 0;
        bool initialized = BlockThermalStateStore.TryInitialize("zero", 0);
        bool after = state.IsInitialized && state.ThermalEnergy == 0;
        BlockThermalStateStore.Clear();
        return before && initialized && after;
    }),
    ("Block thermal state initializes once and survives profile rebakes", () =>
    {
        BlockThermalStateStore.Clear();
        bool first = BlockThermalStateStore.TryInitialize("block", 8.798);
        bool second = BlockThermalStateStore.TryInitialize("block", 12.0);
        bool kept = BlockThermalStateStore.TryGet("block", out var state) && state.IsInitialized
            && Math.Abs(state.ThermalEnergy - 8.798) < 1e-9;
        BlockThermalStateStore.Clear();
        return first && !second && kept;
    }),
    ("Persisted thermal energy restores as initialized", () =>
    {
        BlockThermalStateStore.Clear();
        bool restored = BlockThermalStateStore.Restore("block", 4.25);
        bool initDidNotReplace = !BlockThermalStateStore.TryInitialize("block", 8.798);
        bool kept = BlockThermalStateStore.TryGet("block", out var state) && state.IsInitialized && state.ThermalEnergy == 4.25;
        BlockThermalStateStore.Clear();
        return restored && initDidNotReplace && kept;
    }),
    ("Removing and replacing a block starts uninitialized", () =>
    {
        BlockThermalStateStore.Clear();
        BlockThermalStateStore.TryInitialize("block", 8.798);
        bool removed = BlockThermalStateStore.Remove("block");
        bool fresh = !BlockThermalStateStore.GetOrCreate("block").IsInitialized;
        BlockThermalStateStore.Clear();
        return removed && fresh;
    }),
    ("Reconciliation removes destroyed loaded blocks but keeps unloaded grids", () =>
    {
        BlockThermalStateStore.Clear();
        BlockThermalStateStore.TryInitialize("10/0,0,0/a", 1);
        BlockThermalStateStore.TryInitialize("10/1,0,0/a", 2);
        BlockThermalStateStore.TryInitialize("20/0,0,0/a", 3);
        BlockThermalStateStore.KeepOnlyInLoadedGrids(new HashSet<string> { "10/0,0,0/a" }, new HashSet<int> { 10 });
        bool ok = BlockThermalStateStore.TryGet("10/0,0,0/a", out _)
            && !BlockThermalStateStore.TryGet("10/1,0,0/a", out _)
            && BlockThermalStateStore.TryGet("20/0,0,0/a", out _);
        BlockThermalStateStore.Clear();
        return ok;
    }),
    ("Thermal energy snapshot round trips and is scoped to its world", () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(dir, "thermal.json");
        var snapshot = ThermalEnergySnapshotFile.Create("world-a",
            [new ThermalEnergyEntry("grid:1/block:2", 0), new ThermalEnergyEntry("grid:1/block:3", 4.25)]);
        ThermalEnergySnapshotFile.WriteAtomic(path, snapshot);
        bool roundTrip = ThermalEnergySnapshotFile.TryRead(path, "world-a", out var loaded)
            && loaded.Blocks.Count == 2 && loaded.Blocks[0].ThermalEnergy == 0 && loaded.Blocks[1].ThermalEnergy == 4.25;
        bool rejectsOtherWorld = !ThermalEnergySnapshotFile.TryRead(path, "world-b", out _);
        Directory.Delete(dir, true);
        return roundTrip && rejectsOtherWorld;
    }),
    ("Thermal energy snapshot rejects malformed and duplicate records", () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(dir, "thermal.json");
        File.WriteAllText(path, "not json");
        bool malformed = !ThermalEnergySnapshotFile.TryRead(path, "world-a", out _);
        File.WriteAllText(path, "{\"Version\":1,\"WorldId\":\"world-a\",\"Blocks\":[{\"BlockKey\":\"x\",\"ThermalEnergy\":1},{\"BlockKey\":\"x\",\"ThermalEnergy\":2}]}");
        bool duplicate = !ThermalEnergySnapshotFile.TryRead(path, "world-a", out _);
        Directory.Delete(dir, true);
        return malformed && duplicate;
    }),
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
        Enum.GetValues<Material>().All(m => ThermaSysThermalTable.Default.LatentHeat(m) > 0
            && Enumerable.Range(1, ThermaSysThermalTable.Default.EnergyTemperatures.Count - 1)
                .All(row => ThermaSysThermalTable.Default.EnergyAt(row, m) >= ThermaSysThermalTable.Default.EnergyAt(row - 1, m)))),
    ("E(T) agrees with c(T)", () =>
    {
        var table = ThermaSysThermalTable.Default;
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
        var unknown = RawBakerStore.Publish(result, new Dictionary<string, string> { ["Silicium"] = "Si" });
        return unknown.Count == 0 && RawBakerStore.TryGet("b", out var b)
            && b.MassKg[(int)Material.Fe] == 10 && b.MassKg[(int)Material.Si] == 2 && b.Incompatible == null;
    }),
    ("An unsupported ore marks the block incompatible", () =>
        RawBakerStore.Publish(new BakeResult([new BlockComposition("u", "Block", [new("9", "Uranium", 1)])], []),
            new Dictionary<string, string>()).Count == 1
        && RawBakerStore.TryGet("u", out var u) && u.Incompatible != null),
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
        var c = ThresholdCalculator.Calculate(example, ThermaSysThermalTable.Default, 0.30, 0.8);
        return Near(c.C_z, 1.286, 0.001) && Near(c.C_f, 7.67, 0.001) && Near(c.C_m, 179.14) && Near(c.C_s, 143.32)
            && Near(c.C_l, 199.92) && c.T_l == 1768;
    }),
    ("A share met by the first material stops at its melting point", () =>
        ThresholdCalculator.Calculate(example, ThermaSysThermalTable.Default, 0.10, 0.8).T_l == 1687),
    ("Materials sharing a melting row use a weighted latent heat", () =>
    {
        var mass = new double[ThermaSysThermalTable.MaterialCount];
        mass[(int)Material.Cu] = 10;
        mass[(int)Material.Au] = 30;
        var table = ThermaSysThermalTable.Default;
        var c = ThresholdCalculator.Calculate(mass, table, 0.5, 0.8);
        double solid = table.BlockEnergy(table.RowAt(1358), mass);
        double latent = (10 * table.LatentHeat(Material.Cu) + 30 * table.LatentHeat(Material.Au)) / 40;
        return c.T_l == 1358 && Near(c.C_m, solid + 20 * latent, 1e-9);
    }),
    ("T(E) of the doc example, a plateau and both ends", () =>
    {
        double T(double e) => TemperatureLookup.FromEnergy(e, example, ThermaSysThermalTable.Default);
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
        double initial = ThermaSysThermalTable.Default.BlockEnergy(ThermaSysThermalTable.Default.RowAt(293.15), example);
        return profiles.Count == 1 && profiles[0].BlockId == "ok" && profiles[0].TotalKg == 120
            && Math.Abs(profiles[0].InitialThermalEnergy - initial) < 1e-9 && Near(initial, 8.798)
            && Near(profiles[0].Thresholds.C_s, 89.57);
    }),
    ("Thermal display data uses C_m for energy range and T_l for temperature limit", () =>
    {
        RawBakerStore.Publish(new BakeResult([new BlockComposition("display", "Display", [new("1", "Iron", 100), new("2", "Silicon", 20)])], []), new Dictionary<string, string>());
        var thresholds = ThresholdCalculator.Calculate(example, ThermaSysThermalTable.Default, 0.30, 0.8);
        var profile = new BlockThermalProfile("display", "Display", 120, thresholds,
            TemperatureLookup.FromEnergy(thresholds.C_s, example, ThermaSysThermalTable.Default), 8.798);
        var state = new BlockThermalState { IsInitialized = true, ThermalEnergy = thresholds.C_m / 2 };
        var display = ThermalEnergyDisplayData.Create(state, profile);
        bool good = display.IsAvailable && Near(display.EnergyLimitMj, thresholds.C_m, 1e-9)
            && display.LimitTemperatureK == thresholds.T_l && Near(display.Progress, 0.5, 1e-9)
            && Near(display.CurrentTemperatureK, TemperatureLookup.FromEnergy(state.ThermalEnergy, example, ThermaSysThermalTable.Default), 1e-9)
            && display.FormatEnergy().EndsWith(" MJ", StringComparison.Ordinal)
            && display.FormatTemperature().EndsWith(" K", StringComparison.Ordinal);
        state.ThermalEnergy = thresholds.C_m * 2;
        good &= ThermalEnergyDisplayData.Create(state, profile).Progress == 1;
        good &= !ThermalEnergyDisplayData.Create(new BlockThermalState(), profile).IsAvailable;
        return good;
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
