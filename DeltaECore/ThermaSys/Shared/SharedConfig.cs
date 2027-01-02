using System.Text.Json;

namespace DeltaEnthalpy.ThermaSys.Shared;

/// <summary>Live, deployment-wide settings loaded from config.jsonc on the engine thread.</summary>
public static class SharedConfig
{
    public const string ConfigFileName = "config.jsonc";

    private static DateTime _stamp;
    private static string? _path;

    public static ModConfig Current { get; private set; } = new();
    /// <summary>False while the SimBreaker toggle is enabled.</summary>
    public static bool SimEnabled { get; private set; } = true;
    /// <summary>Goes up each time a new config is applied, so features know to redo their work.</summary>
    public static int Revision { get; private set; }

    public static void Refresh(string folder, Action<string> log)
    {
        string path = Path.Combine(folder, ConfigFileName);
        try
        {
            Directory.CreateDirectory(folder);
            if (!File.Exists(path))
            {
                WriteDefaultConfig(path);
                log($"Created {path} with default settings.");
            }

            var stamp = File.GetLastWriteTimeUtc(path);
            if (path == _path && stamp == _stamp) return;
            _path = path;
            _stamp = stamp; // report malformed content once, then retry after the next edit

            ModConfig next;
            try
            {
                next = ModConfig.Parse(File.ReadAllText(path), log);
            }
            catch (JsonException ex)
            {
                next = new ModConfig();
                WriteDefaultConfig(path);
                _stamp = File.GetLastWriteTimeUtc(path);
                log($"config.jsonc was damaged and has been rebuilt with default settings: {ex.Message}");
            }

            if (next.Toggles.ResetParameter)
            {
                next = new ModConfig();
                WriteDefaultConfig(path);
                _stamp = File.GetLastWriteTimeUtc(path);
                log("ResetParameter was enabled; all settings were reset to defaults and the toggle was cleared.");
            }
            Current = next;
            bool enabled = !next.Toggles.SimBreaker;
            if (enabled != SimEnabled)
            {
                SimEnabled = enabled;
                log($"Simbreaker: {(enabled ? "OFF" : "ON")}."); // ON = tripped, mod stopped
            }
            Revision++;
            log("config.jsonc loaded.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log($"config.jsonc not applied, keeping previous settings: {ex.Message}");
        }
    }

    private static void WriteDefaultConfig(string path)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, ModConfig.DefaultJsonc);
        File.Move(temp, path, overwrite: true);
    }
}
