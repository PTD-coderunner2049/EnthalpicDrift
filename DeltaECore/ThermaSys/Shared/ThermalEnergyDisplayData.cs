using System.Globalization;
using DeltaEnthalpy.ThermaSys.Temperature;

namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Read-only, game-independent values needed to render one block's thermal state.</summary>
internal readonly record struct ThermalEnergyDisplayData(
    bool IsAvailable,
    double ThermalEnergyMj,
    double EnergyLimitMj,
    double LimitTemperatureK,
    double CurrentTemperatureK,
    double Progress)
{
    /// <summary>Builds display values from a placed-block state and its baked type profile.</summary>
    public static ThermalEnergyDisplayData Create(BlockThermalState? state, BlockThermalProfile? profile)
    {
        if (state is null || !state.IsInitialized || profile is null
            || !double.IsFinite(state.ThermalEnergy) || state.ThermalEnergy < 0
            || !double.IsFinite(profile.Thresholds.C_m) || profile.Thresholds.C_m <= 0
            || !double.IsFinite(profile.Thresholds.T_l) || profile.Thresholds.T_l <= 0
            || !double.IsFinite(profile.TotalKg) || profile.TotalKg <= 0)
            return default;

        if (!RawBakerStore.TryGet(profile.BlockId, out var composition)
            || composition.Incompatible is not null)
            return default;

        double temperature = TemperatureLookup.FromEnergy(
            state.ThermalEnergy, composition.MassKg, ThermaSysThermalTable.Default);
        if (!double.IsFinite(temperature) || temperature < 0)
            return default;

        double limitMj = profile.Thresholds.C_m;
        return new(true, state.ThermalEnergy, limitMj, profile.Thresholds.T_l,
            temperature, Math.Clamp(state.ThermalEnergy / limitMj, 0, 1));
    }

    public string FormatEnergy() => IsAvailable
        ? $"{ThermalEnergyMj.ToString("0.###", CultureInfo.InvariantCulture)} MJ / {EnergyLimitMj.ToString("0.###", CultureInfo.InvariantCulture)} MJ"
        : "ThermalEnergy unavailable";

    public string FormatTemperature() => IsAvailable
        ? $"{CurrentTemperatureK.ToString("0.#", CultureInfo.InvariantCulture)} K"
        : "Temperature unavailable";
}
