namespace EnthalpicDrift.Thersys.Shared;

/// <summary>Stored-energy thresholds in MJ, calculated once per block type.</summary>
internal readonly record struct EnthalpyThresholds(double Cz, double Cf, double Cs, double Cm, double Cl);
