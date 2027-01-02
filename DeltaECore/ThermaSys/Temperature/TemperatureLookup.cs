using DeltaEnthalpy.ThermaSys.Shared;

namespace DeltaEnthalpy.ThermaSys.Temperature;

/// <summary>Aspect Temperature: stored energy (MJ) to temperature (K), by the doc's reference method.</summary>
internal static class TemperatureLookup
{
    /// <param name="massByMaterial">kg per material column.</param>
    public static double FromEnergy(double energy, IReadOnlyList<double> massByMaterial, ThermaSysThermalTable table)
    {
        var temperatures = table.EnergyTemperatures;
        if (energy <= 0)
            return 0;

        double below = 0; // N at row 0
        for (int row = 1; row < temperatures.Count; row++)
        {
            double above = table.BlockEnergy(row, massByMaterial);
            // On a melt plateau both rows share T, so the result stays flat without a special case.
            if (energy < above)
                return temperatures[row - 1]
                    + (temperatures[row] - temperatures[row - 1]) * (energy - below) / (above - below);
            below = above;
        }
        return temperatures[^1];
    }
}
