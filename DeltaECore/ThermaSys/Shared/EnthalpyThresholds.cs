namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Stored-energy thresholds in MJ, calculated once per block type. T_l (K) is the block's own: the melting point where it reaches meltdown.</summary>
internal readonly record struct EnthalpyThresholds(double C_z, double C_f, double C_s, double C_m, double C_l, double T_l);
