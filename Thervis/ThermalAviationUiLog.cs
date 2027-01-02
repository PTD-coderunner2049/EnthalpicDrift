using System.Collections.Concurrent;

namespace EnthalpicDrift.Game.Thervis;

/// <summary>Writes ThermalAviationUI diagnostics to its own per-process log.</summary>
internal static class ThermalAviationUiLog
{
    private static readonly ConcurrentQueue<string> Queue = new();
    private static readonly object WriterLock = new();
    private static StreamWriter? _writer;
    private static bool _initialized;

    public static void Write(string message) => Queue.Enqueue(
        $"{DateTime.Now:HH:mm:ss.fff} [ThermalAviationUI] {message}");

    public static void Flush()
    {
        lock (WriterLock)
        {
            if (!_initialized)
            {
                _initialized = true;
                try
                {
                    string directory = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SpaceEngineers2", "EnthalpicDrift_SimulationLog", "ThermalAviationUI");
                    Directory.CreateDirectory(directory);
                    string path = Path.Combine(directory,
                        $"ThermalAviationUI_{DateTime.Now:yyyyMMdd_HHmmss}_{Environment.ProcessId}.log");
                    _writer = new StreamWriter(path, append: false) { AutoFlush = true };
                }
                catch
                {
                    _writer = null;
                }
            }

            while (Queue.TryDequeue(out string? line))
            {
                try { _writer?.WriteLine(line); }
                catch { }
            }
        }
    }
}
