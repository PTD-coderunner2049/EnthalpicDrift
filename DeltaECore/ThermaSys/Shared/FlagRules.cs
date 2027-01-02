namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Design doc, "Flag conditions". Meltdown stays on until E drops below C_s.</summary>
internal static class FlagRules
{
    public static ThermalFlag Next(ThermalFlag current, double energy, in EnthalpyThresholds thresholds)
        => throw new NotImplementedException();
}
