using EnthalpicDrift.Thersys.Shared;

// Add a line per test. Run: dotnet run --project tests\Thersys.Tests
var tests = new (string Name, Func<bool> Run)[]
{
    ("A new block carries no flag", () => new BlockState().Flag == ThermalFlag.None),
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
