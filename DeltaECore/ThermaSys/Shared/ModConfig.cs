using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Design doc "Modifier variables". Material properties are deliberately not here.</summary>
public sealed record Modifiers
{
    public double X { get; init; } = 0.35;    // meltdown share of block mass
    public double O { get; init; } = 0.8;     // overheated threshold, share of C_m
    public double Oup { get; init; } = 1.9;   // overheated performance boost
    public double Zup { get; init; } = 3;     // frozen performance boost
    public double Zdup { get; init; } = 1.5;  // frozen external damage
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
    /// <summary>One-shot request: restore every setting to its default, then clear this toggle.</summary>
    public bool ResetParameter { get; init; } = false;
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

    // Keep the human-edited guidance in the canonical file; JsonSerializer intentionally omits comments.
    public const string DefaultJsonc = """
    {
      // DeltaEnthalpy / ThermaSys settings for this deployed plugin. Shared by every world and reloaded when saved.
      "Toggles": {
        "SimBreaker": false,
        "RawBake": true,
        "ThermalProfileBake": true,
        "UseBakeCache": true,
        "ExportCsv": true,
        // Thermal profiles are rebaked when modifiers change; only RawBake currently uses its cache.
        "ResetParameter": false
        // Set true and save to restore all toggles, modifiers, and ore names to defaults. It clears itself after reset.
        // Malformed JSON or unknown keys cause the config to be rebuilt with defaults.
      },
      "Modifiers": {
        "X": 0.35, // ThermaSys X: melted share of total block mass required to trigger the meltdown flag.
        "O": 0.8, // ThermaSys O: overheated threshold as a share of the meltdown threshold.
        "Oup": 1.9, // ThermalVis performance multiplier while overheated.
        "Zup": 3, // ThermalVis performance multiplier while frozen.
        "Zdup": 1.5, // ThermalVis external damage multiplier while frozen.
        "Ddup": 5, // ThermalVis external damage multiplier while deep-frozen.
        "Od": 0.01, // ThermalVis integrity damage per update while overheated.
        "Omd": 0.03 // ThermalVis integrity damage per update during meltdown.
      },
      "OreNames": {}
      /* Map game ore names to material symbols when automatic matching fails. For example:
        "OreNames": {
          "Silicium": "Si"
        }
        That tells the plugin to treat an ore named Silicium as silicon. Leave it as {} if the plugin already recognizes your ore names (if your own resources even change the vanilla names). If you want to add more, just add a comma after the last entry and add another line with the same format. The plugin will automatically recognize the ore name if it matches the vanilla name or a known modded name.
        This is useful when mods change ore names or when an ore needs a non-default material symbol.
      */
    }
    """;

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
