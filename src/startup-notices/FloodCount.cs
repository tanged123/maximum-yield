using System;
using System.Diagnostics;
using System.Threading;
using Blueprinter;
using HarmonyLib;
using UnityEngine;

namespace StartupNotices;

/// <summary>
/// Blueprinter divides the errors of the last five seconds by the frames in that time, and reports one error per frame.
/// While the game loads, a frame can take 25 seconds, so two or three errors were enough. A few errors in five seconds
/// are no flood, so they are held back until there are <see cref="Few"/> of them, and then all of them count.
/// <para>The game's own note that something was asked for before the main menu loaded it never counts. Every launch has
/// about 50, from several mods, and it stops by itself.</para>
/// </summary>
internal static class FloodCount
{
    /// <summary>At 60 frames per second, Blueprinter needs 300 in the same time.</summary>
    internal const int Few = 30;

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(5);
    private const string LoadedLater = " was not preloaded by menu";

    private static readonly object Lock = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static TimeSpan windowStart;
    private static int held;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(ErrorFloodMonitor), "OnLog"), prefix: new HarmonyMethod(typeof(FloodCount), nameof(Counts)));

    // Unity calls this from any thread. Blueprinter's method, which runs after it, adds the message itself.
    private static bool Counts(string message, LogType type, ref int ___errors)
    {
        if (type is not (LogType.Error or LogType.Assert or LogType.Exception)) return false;
        if (message != null && message.EndsWith(LoadedLater, StringComparison.Ordinal)) return false;
        var release = Release(Clock.Elapsed);
        if (release > 0) Interlocked.Add(ref ___errors, release - 1);
        return release > 0;
    }

    /// <summary>How many errors to count for one that arrives now: none, all those held back, or just this one.</summary>
    internal static int Release(TimeSpan now)
    {
        lock (Lock)
        {
            if (now - windowStart >= Window)
            {
                windowStart = now;
                held = 0;
            }
            held++;
            return held < Few ? 0 : held == Few ? Few : 1;
        }
    }
}
