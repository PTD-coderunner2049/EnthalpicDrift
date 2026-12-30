using Keen.VRage.Core;
using Keen.VRage.Core.Plugins;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace EnthalpicDrift;

/// <summary>Minimal SE2 plugin entry point. Keep constructor work safe for the bootstrap process.</summary>
public sealed class EnthalpicDriftPlugin : IPlugin, IDisposable
{
    private readonly Timer _timer;
    private bool _installed;
    private bool _reportedActive;
    private int _tickQueued;
    private volatile bool _disposed;

    public EnthalpicDriftPlugin(PluginHost host)
    {
        Log.Init("EnthalDlog");
        
        Log.Write(
        "⟬EnthalpicDrift⟭ by St. Milan #ilovemilord.op@gmail.com\n" +
        "  ██████╗ ███████╗██╗   ██╗ ██████╗ ███╗   ██╗\n" +
        "  ██╔══██╗██╔════╝ ██║   ██║██╔═══██╗████╗  ██║\n" +
        "  ██║   ██║█████╗    ██║   ██║██║   ██║██╔██╗ ██║\n" +
        "  ██║   ██║██╔══╝   ╚██╗ ██╔╝██║   ██║██║╚██╗██║\n" +
        "  ██████╔╝███████╗ ╚████╔╝ ╚██████╔╝██║ ╚████║\n" +
        "  ╚═════╝ ╚══════╝  ╚═══╝   ╚═════╝ ╚═╝  ╚═══╝\n" +
        "         --- ProtoDevon Consortium ---\n" +
        "  Plugin loaded; waiting for the game engine."
        );
        _timer = new Timer(_ => Pump(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
    }

    private void Pump()
    {
        try
        {
            if (!_disposed && VRageCore.HasValue)
            {
                if (!_installed)
                {
                    _installed = true;
                    try { Feature.InstallAll(new HarmonyLib.Harmony("se2.enthalpicdrift")); }
                    catch (Exception ex) { Log.Write($"Install failed: {ex}"); }
                }

                if (Interlocked.CompareExchange(ref _tickQueued, 1, 0) == 0)
                {
                    Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
                    {
                        Interlocked.Exchange(ref _tickQueued, 0);
                        if (_disposed)
                            return;
                        try { Sessions.Refresh(); }
                        catch (Exception ex) { Log.Write($"Session refresh failed: {ex.Message}"); }

                        SimBreaker.Refresh();
                        if (SimBreaker.Enabled)
                            global::EnthalpicDrift.Game.Hooks.Tick();
                        //New-Item bin\Deploy\simbreaker.off      # off
                        //Remove - Item bin\Deploy\simbreaker.off   # on

                        if (!_reportedActive)
                        {
                            _reportedActive = true;
                            Log.Write("PROTOTYPE ACTIVE: game-thread tick is running.");
                        }
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Pump error: {ex.Message}");
        }
        Log.Flush();
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        Log.Close();
    }
}
