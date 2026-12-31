using System.Text.Json;

namespace EnthalpicDrift.Thersys.Shared;

/// <summary>
/// The live settings every feature reads. Both files sit next to the plugin DLL:
/// config.json (edits apply within a second) and simbreaker.off (its presence stops the mod).
/// Refreshed on the engine thread.
/// </summary>
public static class SharedConfig
{
    public const string ConfigFileName = "config.json";
    public const string BreakerFileName = "simbreaker.off";

    private static DateTime _stamp;
    private static string? _path;

    public static ModConfig Current { get; private set; } = new();

    /// <summary>False while simbreaker.off exists.</summary>
    public static bool SimEnabled { get; private set; } = true;

    /// <summary>Goes up each time a new config is applied, so features know to redo their work.</summary>
    public static int Revision { get; private set; }

    public static void Refresh(string folder, Action<string> log)
    {
        bool enabled = !File.Exists(Path.Combine(folder, BreakerFileName));
        if (enabled != SimEnabled)
        {
            SimEnabled = enabled;
            log($"Simbreaker: {(enabled ? "OFF" : "ON")}."); // ON = tripped, mod stopped
        }

        string path = Path.Combine(folder, ConfigFileName);
        try
        {
            if (!File.Exists(path))
            {
                File.WriteAllText(path, new ModConfig().ToJson());
                log($"Created {path} with default settings.");
            }

            var stamp = File.GetLastWriteTimeUtc(path);
            if (path == _path && stamp == _stamp) return;
            _path = path;
            _stamp = stamp; // set first: a broken file is reported once, not every tick

            Current = ModConfig.Parse(File.ReadAllText(path), log);
            Revision++;
            log("config.json loaded.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            log($"config.json not applied, keeping previous settings: {ex.Message}");
        }
    }
}
