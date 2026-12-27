using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MaximumYield.Shared;

/// <summary>
/// Does a plugin's slow first-time work while a mission loads, where nobody sees a stall. The work is a list of small steps, so that
/// what is left when the mission begins takes a few milliseconds a frame. Each plugin that includes this file has its own copy.
/// </summary>
internal static class MissionLoading
{
    /// <summary>How long the steps of one frame may take together. A single step isn't cut short.</summary>
    internal const double Slice = 12;

    private static IEnumerator<bool> waiting;
    private static Action<string> finished;
    private static Action<Exception> failed;

    /// <param name="steps">Yields true after each piece of work, and false to go on in the next frame, because something isn't ready yet.</param>
    /// <param name="done">Gets a line for the log.</param>
    /// <param name="problem">Gets what went wrong. The rest of the steps is left out, so whoever needs the result must still be able to make it.</param>
    internal static void Prepare(Harmony harmony, IEnumerable<bool> steps, Action<string> done, Action<Exception> problem)
    {
        waiting = steps.GetEnumerator();
        finished = done;
        failed = problem;
        // The game sets this right before it loads the map, on a server and when joining one.
        harmony.Patch(AccessTools.Method(typeof(GameManager), nameof(GameManager.SetGameState)), postfix: new HarmonyMethod(typeof(MissionLoading), nameof(AfterStateSet)));
    }

    private static void AfterStateSet(GameState gameState)
    {
        if (waiting == null || (gameState != GameState.SinglePlayer && gameState != GameState.Multiplayer)) return;
        var carrier = new GameObject("Maximum Yield mission loading") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(carrier);
        carrier.AddComponent<Worker>().Take(waiting);
        waiting = null;
    }

    /// <summary>Has the runtime compile every method of the plugin, which it otherwise does at the first call.</summary>
    internal static IEnumerable<bool> Compile(Assembly plugin)
    {
        foreach (Type type in plugin.GetTypes())
        {
            if (type.ContainsGenericParameters) continue;
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                method.MethodHandle.GetFunctionPointer();
                yield return true;
            }
        }
    }

    /// <summary>One frame's share of the work. Returns false when nothing is left.</summary>
    internal static bool Run(IEnumerator<bool> steps, Func<double> milliseconds)
    {
        double start = milliseconds();
        do
        {
            if (!steps.MoveNext()) return false;
            if (!steps.Current) return true;
        }
        while (milliseconds() - start < Slice);
        return true;
    }

    private sealed class Worker : MonoBehaviour
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private IEnumerator<bool> steps;
        private double spent, longest;
        private int frames;

        internal void Take(IEnumerator<bool> work) => steps = work;

        private void Update()
        {
            bool more = false;
            double before = clock.Elapsed.TotalMilliseconds;
            try
            {
                more = Run(steps, () => clock.Elapsed.TotalMilliseconds);
            }
            catch (Exception problem)
            {
                failed(problem);
                Destroy(gameObject);
                return;
            }
            double took = clock.Elapsed.TotalMilliseconds - before;
            spent += took;
            longest = Math.Max(longest, took);
            frames++;
            if (more) return;
            finished($"prepared while the mission loads: {spent:F0} ms over {frames} frames, at most {longest:F0} in one");
            Destroy(gameObject);
        }
    }
}
