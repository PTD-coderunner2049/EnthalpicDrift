using EnthalpicDrift.Thersys.Shared;

namespace EnthalpicDrift.Thersys.Temperature;

/// <summary>Aspect Temperature: stored energy (MJ) to temperature (K).</summary>
internal static class TemperatureLookup
{
    /// <param name="massByMaterial">kg per material column.</param>
    public static double FromEnergy(double energy, IReadOnlyList<double> massByMaterial, ThersysThermalTable table)
        => throw new NotImplementedException();
}
