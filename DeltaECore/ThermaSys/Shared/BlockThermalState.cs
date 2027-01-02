namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>One placed block as ThermaSys sees it: plain data, no game types.</summary>
internal sealed class BlockThermalState
{
    /// <summary>Stored heat in MJ.</summary>
    public double ThermalEnergy { get; set; }

    /// <summary>False until the block has received its first thermal value.</summary>
    public bool IsInitialized { get; set; }

    public ThermalFlag Flag { get; set; }
}
