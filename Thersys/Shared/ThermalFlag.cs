namespace EnthalpicDrift.Thersys.Shared;

/// <summary>A block carries at most one flag (TE-06).</summary>
internal enum ThermalFlag
{
    None,
    Deepfreeze,
    Freezed,
    Overheated,
    Meltdown,
}
