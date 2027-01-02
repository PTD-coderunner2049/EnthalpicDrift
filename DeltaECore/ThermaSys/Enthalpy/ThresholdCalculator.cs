using DeltaEnthalpy.ThermaSys.Shared;

namespace DeltaEnthalpy.ThermaSys.Enthalpy;

/// <summary>Aspect Enthalpy: a block's material masses to its thresholds.</summary>
internal static class ThresholdCalculator
{
    private const double Tolerance = 1e-9;

    /// <param name="massByMaterial">kg per material column.</param>
    /// <param name="x">Meltdown share of the block's mass.</param>
    /// <param name="o">Overheated threshold as a share of C_m.</param>
    public static EnthalpyThresholds Calculate(IReadOnlyList<double> massByMaterial, ThermaSysThermalTable table,
        double x, double o)
    {
        var present = Enum.GetValues<Material>().Where(m => massByMaterial[(int)m] > 0).ToList();
        double total = present.Sum(m => massByMaterial[(int)m]);
        if (total <= 0)
            throw new ArgumentException("A block needs mass to have thresholds.", nameof(massByMaterial));

        // T_l (block) = the lowest material melting point at which the melted mass can reach X * M.
        double target = x * total, done = 0, latent = 0, meltingNow = 0, tl = 0;
        foreach (var group in present.GroupBy(table.MeltingPoint).OrderBy(g => g.Key))
        {
            tl = group.Key;
            meltingNow = group.Sum(m => massByMaterial[(int)m]);
            latent = group.Sum(m => massByMaterial[(int)m] * table.LatentHeat(m)) / meltingNow; // mass-weighted
            if (done + meltingNow >= target - Tolerance)
                break;
            done += meltingNow;
        }

        double cm = table.BlockEnergy(table.SolidusRow(tl), massByMaterial) + (target - done) * latent;
        double highest = present.Max(table.MeltingPoint);

        return new(
            C_z: table.BlockEnergy(table.RowAt(97.7), massByMaterial),
            C_f: table.BlockEnergy(table.RowAt(273.15), massByMaterial),
            C_s: o * cm,
            C_m: cm,
            // The liquidus row of the highest melting point in the recipe.
            C_l: table.BlockEnergy(table.SolidusRow(highest) + 1, massByMaterial),
            T_l: tl);
    }
}
