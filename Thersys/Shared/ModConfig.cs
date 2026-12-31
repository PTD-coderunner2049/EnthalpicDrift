using System.Text.Json;
using System.Text.Json.Serialization;

namespace EnthalpicDrift.Thersys.Shared;

/// <summary>Design doc "Modifier variables". Material properties are deliberately not here.</summary>
public sealed record Modifiers
{
    public double X { get; init; } = 0.35;    // meltdown share of block mass
    public double O { get; init; } = 0.8;     // overheated threshold, share of C_m
    public double Oup { get; init; } = 1.9;   // overheated performance boost
    public double Zup { get; init; } = 3;     // freezed performance boost
    public double Zdup { get; init; } = 1.5;  // freezed external damage
    public double Ddup { get; init; } = 5;    // deepfreeze external damage
    public double Od { get; init; } = 0.01;   // overheated integrity damage
    public double Omd { get; init; } = 0.03;  // meltdown integrity damage
}

public sealed record Toggles
{
    public bool SimBreaker { get; init; } = false;
    public bool RawBake { get; init; } = true;
    public bool ThermalProfileBake { get; init; } = true;
    public bool UseBakeCache { get; init; } = true;
    public bool ExportCsv { get; init; } = true;
}

/// <summary>Contents of config.jsonc. Missing entries keep their defaults.</summary>
public sealed record ModConfig
{
    public Toggles Toggles { get; init; } = new();
    public Modifiers Modifiers { get; init; } = new();

    /// <summary>Game ore name or item id to material symbol, for ores the English names do not match.</summary>
    public Dictionary<string, string> OreNames { get; init; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // catches typos
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>Throws JsonException for bad JSON or unknown keys. Out-of-range values fall back to defaults.</summary>
    public static ModConfig Parse(string json, Action<string> warn)
    {
        var read = JsonSerializer.Deserialize<ModConfig>(json, Options) ?? new();
        var m = read.Modifiers ?? new();
        var d = new Modifiers();

        double Check(string name, double value, double fallback, double max)
        {
            if (value > 0 && value <= max) return value;
            warn($"config.jsonc: {name} = {value} is out of range (0, {max}]; using {fallback}.");
            return fallback;
        }

        return new()
        {
            Toggles = read.Toggles ?? new(),
            OreNames = read.OreNames ?? new(),
            Modifiers = new()
            {
                X = Check("X", m.X, d.X, 1),
                O = Check("O", m.O, d.O, 1),
                Oup = Check("Oup", m.Oup, d.Oup, 100),
                Zup = Check("Zup", m.Zup, d.Zup, 100),
                Zdup = Check("Zdup", m.Zdup, d.Zdup, 100),
                Ddup = Check("Ddup", m.Ddup, d.Ddup, 100),
                Od = Check("Od", m.Od, d.Od, 1),
                Omd = Check("Omd", m.Omd, d.Omd, 1),
            },
        };
    }
}
