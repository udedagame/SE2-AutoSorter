using Keen.VRage.Core;
using Keen.VRage.Core.Plugins;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace AutoSorter;

/// <summary>
/// SE2 prototype: AutoSorter (by "У Деда").
///
/// A sort button in every terminal inventory list: one press gathers each kind of item into one
/// container ("home"), spills to the next container only when full, merges duplicate stacks and
/// honours "Ore"/"Руда" style container names. Tools and weapons (vanilla and modded) are never
/// moved, and the game's quick deposit (Alt + right mouse button) keeps them in the backpack.
///
/// Layout (Keen's SE2 Prototype Skill):
///   Game\      the ONLY code that touches the game: feature declarations + hooks (Game\Hooks.cs)
///              and the sorter's game-side code. A game update means fixing this folder.
///   *.cs       the sorting rules on plain data (SortPlan, Rules, Settings) - covered by tests\.
///   SE2Core\   shared core, vendored from the skill. Don't edit.
///
/// Load: SpaceEngineers2.exe "-plugins:C:\path\to\AutoSorter.dll"
/// Log:  %APPDATA%\SpaceEngineers2\AutoSorter\AutoSorter*.log
/// Settings: AutoSorter.json next to the DLL.
/// </summary>
public class AutoSorterPlugin : IPlugin, IDisposable
{
    private readonly Timer _timer;
    private readonly global::AutoSorter.Game.StartGate _gate = new();
    private volatile bool _installed;
    private int _tickQueued;
    private volatile bool _disposed;

    public AutoSorterPlugin(PluginHost host)
    {
        // Keep the constructor tiny. The game relaunches itself once at startup, so this runs in
        // a bootstrapper process too, long before the engine or Avalonia exist.
        Log.Init("AutoSorter");
        Log.Write($"Plugin loaded. AutoSorter {typeof(AutoSorterPlugin).Assembly.GetName().Version?.ToString(3)}");
        _timer = new Timer(_ => Pump(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
    }

    private void Pump()
    {
        try
        {
            if (!_disposed && VRageCore.HasValue && !_installed)
            {
                // 0.6.1: nothing touches the game until it has finished starting (Game\StartGate.cs),
                // and the install runs on the engine thread, not on this timer thread.
                if (_gate.ReadyToInstall())
                    Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
                    {
                        if (_disposed)
                            return;
                        Install();
                        _installed = true;
                    });
            }
            else if (!_disposed && VRageCore.HasValue)
            {
                if (Settings.Current.Enabled && Interlocked.CompareExchange(ref _tickQueued, 1, 0) == 0)
                {
                    Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
                    {
                        Interlocked.Exchange(ref _tickQueued, 0);
                        if (_disposed)
                            return;
                        try { Sessions.Refresh(); }
                        catch (Exception ex) { Log.Write($"Session refresh failed: {ex.Message}"); }
                        global::AutoSorter.Game.Hooks.Tick();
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

    private static void Install()
    {
        string dir = Path.GetDirectoryName(typeof(AutoSorterPlugin).Assembly.Location)!;
        try
        {
            Settings.Current = Settings.Load(dir);
        }
        catch (Exception e)
        {
            Settings.Current = new Settings { Enabled = false };
            Log.Write("DISABLED: AutoSorter.json is invalid: " + e.Message);
            return;
        }
        var s = Settings.Current;
        Log.Write($"Settings: Enabled={s.Enabled}, ManualButton={s.ManualButton}, AutoSort={s.AutoSort}, DryRun={s.DryRun}.");
        if (!s.Enabled)
            return;
        // Declares every feature, checks all its game hooks/members exist, then patches only the
        // features that are complete. Logs one ON/OFF line per feature.
        try { Feature.InstallAll(new HarmonyLib.Harmony("udeda.autosorter")); }
        catch (Exception ex) { Log.Write($"Install failed: {ex}"); }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
        Log.Close();
    }
}
