using System.Diagnostics;
using Avalonia;
using Keen.VRage.Core;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace AutoSorter.Game;

/// <summary>
/// 0.6.1: waits until the game has finished starting before the plugin touches anything.
///
/// Up to 0.6.0 the plugin patched the game (Harmony) from a background timer thread 2 s after
/// load - exactly while the game was still creating its window, renderer and UI. With two
/// prototypes loaded both did it in the same 0.1 s, and some starts ended on a black screen.
///
/// Now: wait for (1) the engine thread to run our ping, (2) the game's Avalonia application to
/// exist (Application.Current - a plain read, it creates nothing), then (3) a few quiet seconds.
/// Only then is installing queued, and it runs on the ENGINE thread, never on the timer thread.
/// If the UI never shows up, install anyway after <see cref="FallbackSeconds"/> so the plugin
/// still works on a game build that starts differently. Every step is logged with its time, so a
/// black screen can be told apart: "UI exists" logged = the game got that far before we did anything.
/// </summary>
internal sealed class StartGate
{
    private const double SettleSeconds = 5;
    private const double FallbackSeconds = 90;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _engineAt = -1;
    private double _uiAt = -1;
    private int _pingQueued;
    private volatile bool _engineTicks;
    private bool _done;

    /// <summary>Timer thread, once a second. True exactly once: the moment to queue the install.</summary>
    public bool ReadyToInstall()
    {
        if (_done || !VRageCore.HasValue)
            return false;

        double now = _clock.Elapsed.TotalSeconds;
        if (_engineAt < 0)
        {
            _engineAt = now;
            Log.Write($"Start: engine is up ({now:0.0} s after load). Waiting for the game UI before touching the game.");
        }

        if (!_engineTicks && Interlocked.CompareExchange(ref _pingQueued, 1, 0) == 0)
            Singleton<VRageCore>.Instance.UpdateQueue.Enqueue(() =>
            {
                _engineTicks = true;
                Interlocked.Exchange(ref _pingQueued, 0);
            });

        if (_uiAt < 0 && Application.Current != null)
        {
            _uiAt = now;
            Log.Write($"Start: game UI exists ({now:0.0} s).");
        }

        bool ready = _engineTicks && _uiAt >= 0 && now - _uiAt >= SettleSeconds;
        bool fallback = !ready && _engineTicks && now - _engineAt >= FallbackSeconds;
        if (!ready && !fallback)
            return false;

        _done = true;
        Log.Write(ready
            ? $"Start: game started ({now:0.0} s) - installing on the engine thread."
            : $"Start: no game UI after {FallbackSeconds:0} s - installing anyway, on the engine thread.");
        return true;
    }
}
