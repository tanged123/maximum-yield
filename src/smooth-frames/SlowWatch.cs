using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;

namespace SmoothFrames
{
    /// <summary>
    /// Says in the log what slow stretches of a mission spent their time on: the simulation, drawing or the graphics card.
    /// It reads the clock a few times a frame and a few of Unity's own counters, so unlike <see cref="FrameCost"/> it is always on.
    /// </summary>
    [DefaultExecutionOrder(-31999)]
    internal sealed class SlowWatch : MonoBehaviour
    {
        private struct Clock { }

        /// <summary>Unity's counters, what the line calls them, and what one unit of the line is.</summary>
        private static readonly (string Name, string Shown, double Unit)[] Counters =
        {
            ("GPU Frame Time", "graphics card ms", 1e6),
            ("CPU Render Thread Frame Time", "drawing thread ms", 1e6),
            ("Triangles Count", "million triangles", 1e6),
            ("Draw Calls Count", "draw calls", 1),
            ("Shadow Casters Count", "shadow casters", 1),
            ("Used Textures Bytes", "GB textures", 1 << 30),
        };

        private readonly SlowSpell spell = new SlowSpell();
        private readonly List<(ProfilerRecorder Counter, string Shown, double Unit)> counters = new List<(ProfilerRecorder, string, double)>();
        private static long began, simulation, waiting, drawing;
        private static int steps;
        private long lastFrame;

        private void Start()
        {
            PutClocks();
            foreach ((string name, string shown, double unit) in Counters)
            {
                ProfilerRecorder counter = ProfilerRecorder.StartNew(ProfilerCategory.Render, name);
                if (counter.Valid) counters.Add((counter, shown, unit));
                else counter.Dispose();
            }
        }

        private void OnDestroy()
        {
            foreach ((ProfilerRecorder counter, _, _) in counters) counter.Dispose();
        }

        /// <summary>Puts a clock before and after each round of FixedUpdate, around the wait for the last picture and around drawing this one.</summary>
        private static void PutClocks()
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                ref PlayerLoopSystem phase = ref loop.subSystemList[i];
                if (phase.subSystemList == null) continue;
                if (phase.type?.Name == "FixedUpdate")
                    phase.subSystemList = Around(phase.subSystemList, 0, phase.subSystemList.Length - 1, () =>
                    {
                        simulation += Stopwatch.GetTimestamp() - began;
                        steps++;
                    });
                int wait = Array.FindIndex(phase.subSystemList, step => step.type?.Name == "WaitForLastPresentationAndUpdateTime");
                if (wait >= 0) phase.subSystemList = Around(phase.subSystemList, wait, wait, () => waiting += Stopwatch.GetTimestamp() - began);
                int draw = Array.FindIndex(phase.subSystemList, step => step.type?.Name == "FinishFrameRendering");
                if (draw >= 0) phase.subSystemList = Around(phase.subSystemList, draw, draw, () => drawing += Stopwatch.GetTimestamp() - began);
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static PlayerLoopSystem[] Around(PlayerLoopSystem[] steps, int first, int last, PlayerLoopSystem.UpdateFunction after)
        {
            List<PlayerLoopSystem> all = steps.ToList();
            all.Insert(last + 1, new PlayerLoopSystem { type = typeof(Clock), updateDelegate = after });
            all.Insert(first, new PlayerLoopSystem { type = typeof(Clock), updateDelegate = () => began = Stopwatch.GetTimestamp() });
            return all.ToArray();
        }

        // A frame here lasts from one Update to the next, as in FrameCost.
        private void Update()
        {
            long now = Stopwatch.GetTimestamp();
            double ms = Meter.Ms(now - lastFrame), simulated = Meter.Ms(simulation), waited = Meter.Ms(waiting), drawn = Meter.Ms(drawing);
            bool first = lastFrame == 0;
            int stepped = steps;
            lastFrame = now;
            simulation = waiting = drawing = 0;
            steps = 0;
            bool playing = (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Multiplayer) && UnitRegistry.allUnits.Count > 0;
            if (first || !playing || !Application.isFocused || LoadingSound.Quiet || ms > 5000)
            {
                spell.Clear();
                return;
            }
            foreach ((ProfilerRecorder counter, string shown, double unit) in counters) spell.Count(shown, counter.LastValue / unit);
            spell.Count("drawing on the main thread ms", drawn);
            if (!spell.Frame(ms, simulated, stepped, waited, Time.timeScale == 0)) return;
            Plugin.Log.LogInfo(spell.Line($"{UnitRegistry.allUnits.Count} units{(Time.timeScale == 0 ? ", paused" : "")}{Ground()}"));
            spell.Clear();
            lastFrame = 0; // the time that took is not the game's
        }

        /// <summary>How much ground New Maps draws, on its three maps only. Unity's count of triangles leaves it out.</summary>
        private static string Ground()
        {
            try
            {
                Type terrain = AccessTools.TypeByName("NewMaps.MapTerrain");
                if (terrain == null) return "";
                UnityEngine.Object ground = FindAnyObjectByType(terrain);
                if (ground == null) return "";
                var cameras = (IDictionary)AccessTools.Field(terrain, "cameras").GetValue(ground);
                var said = new List<string>();
                foreach (DictionaryEntry camera in cameras)
                    said.Add($"{((Camera)camera.Key == null ? "a closed camera" : ((Camera)camera.Key).name)} {AccessTools.Field(camera.Value.GetType(), "Visible").GetValue(camera.Value)}");
                return ", pieces of New Maps' ground: " + string.Join(", ", said);
            }
            catch (Exception e) { return ", New Maps' ground unknown (" + e.GetBaseException().Message + ")"; }
        }
    }
}
