using SE2Core;

namespace EnthalpicDrift
{
    /// <summary>A file named "simbreaker.off" next to the plugin DLL turns the mod off.</summary>
    internal class SimBreaker
    {
        private static readonly string OffFile = System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(typeof(SimBreaker).Assembly.Location) ?? AppContext.BaseDirectory, "simbreaker.off");

        private static volatile bool _enabled = true;

        public static bool Enabled => _enabled;

        public static void Refresh()
        {
            bool enabled = !File.Exists(OffFile);
            if (enabled == _enabled) return;
            _enabled = enabled;
            Log.Write($"Simbreaker: {(enabled ? "OFF" : "ON")}."); // off = enabled, on = disabled aka circuitbreaker.
        }
    }
}
