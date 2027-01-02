using DeltaEnthalpy.ThermaSys.Shared;

namespace DeltaEnthalpy.ThermaSys;

/// <summary>
/// Runs one step and combines the aspects: E_new = E + (S - P - Q_out) * dt.
/// </summary>
internal sealed class HeatSimulation
{
    public void Step(IReadOnlyList<BlockThermalState> blocks, double deltaSeconds)
        => throw new NotImplementedException();
}
