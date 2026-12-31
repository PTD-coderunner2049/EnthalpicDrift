using EnthalpicDrift.Thersys.Shared;

namespace EnthalpicDrift.Thersys.Enthalpy;

/// <summary>Aspect Enthalpy: a block's recipe to its thresholds.</summary>
internal static class ThresholdCalculator
{
    /// <param name="massByMaterial">kg per material column.</param>
    public static EnthalpyThresholds Calculate(IReadOnlyList<double> massByMaterial, ThersysThermalTable table)
        => throw new NotImplementedException();
}
