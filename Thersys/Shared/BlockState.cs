namespace EnthalpicDrift.Thersys.Shared;

/// <summary>One placed block as Thersys sees it: plain data, no game types.</summary>
internal sealed class BlockState
{
    /// <summary>Stored heat in MJ.</summary>
    public double Energy { get; set; }

    public ThermalFlag Flag { get; set; }
}
