using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using NuclearOption;
using Unity.Profiling;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// Writes BepInEx/frame-cost.log: once a minute of flight, how long frames took and which mods and methods used
    /// that time, and for each much slower frame what took longest in it.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    internal sealed class FrameCost : MonoBehaviour
    {
        private const double ReportEvery = 60, MenuReportEvery = 15, ShortestReport = 10, Enough = 600, ShortestWait = 15;
        private const int MethodsShown = 100, SlowFramesShown = 40;

        /// <summary>Called once enough has been measured.</summary>
        public Action Done;

        private static readonly string[] Counters =
        {
            "CPU Main Thread Frame Time", "CPU Render Thread Frame Time", "GPU Frame Time",
            "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count",
        };

        /// <summary>What the graphics card is given. A jump in one of these may be why the game waits for it.</summary>
        private static readonly string[] Uploads =
        {
            "Render Textures Count", "Render Textures Bytes", "Render Textures Changes Count", "Used Buffers Count", "Used Buffers Bytes",
            "Vertex Buffer Upload In Frame Bytes", "Index Buffer Upload In Frame Bytes", "Used Textures Bytes", "Video Memory Bytes",
        };

        private readonly List<float> frames = new List<float>();
        private readonly Dictionary<string, ProfilerRecorder> counters = new Dictionary<string, ProfilerRecorder>();
        private readonly Dictionary<string, ProfilerRecorder> uploads = new Dictionary<string, ProfilerRecorder>();
        private readonly Dictionary<string, long> lastUploads = new Dictionary<string, long>();
        /// <summary>How the counters in <see cref="Uploads"/> changed in each of the last frames, bytes in MB.</summary>
        private readonly Queue<string> recent = new Queue<string>();
        private readonly List<string> changes = new List<string>();
        private const int FramesBefore = 5;
        private Suspects suspects;
        private readonly Dictionary<string, double> counted = new Dictionary<string, double>();
        private List<Target> targets;
        private System.Reflection.FieldInfo menuBattle;
        private bool ready;
        private long lastFrame;
        private double measured, sinceReport, usual;
        private int slowFrames, cleanUps, physicsSteps;
        /// <summary>The frames being counted show NOWT's battle behind the main menu and not a flight.</summary>
        private bool menu;
        /// <summary>The last slow frame. It is written a few frames later, as the graphics card's time comes late.</summary>
        private string slowFrame;
        private int slowFrameAge;
        private double slowFrameGpu, slowFrameDrawing, lastSlowFrame;
        private int allSlowFrames, reflectionsBefore;
        private string path;

        private IEnumerator Start()
        {
            path = Path.Combine(Paths.BepInExRootPath, "frame-cost.log");
            // Mods still add changes to the game while they load.
            while (GameManager.gameState != GameState.Menu || MainMenu.State != MainMenu.LoadingState.Loaded) yield return null;
            yield return new WaitForSecondsRealtime(25);
            var clock = Stopwatch.StartNew();
            targets = Targets.Find();
            Meter.Begin(targets.Count);
            var harmony = new Harmony("tanged123.smoothframes.measure");
            int failed = 0;
            long pause = Stopwatch.GetTimestamp();
            for (int i = 0; i < targets.Count; i++)
            {
                try { TimerPatch.Install(harmony, targets[i].Method, i); }
                catch (Exception) { failed++; }
                if (Meter.Ms(Stopwatch.GetTimestamp() - pause) < 8) continue;
                yield return null;
                pause = Stopwatch.GetTimestamp();
            }
            // NOWT flies a battle behind the main menu, which looks like a mission to the game.
            menuBattle = SceneSearch.FindType("NOWT.NowtCore")?.GetField("MenuWorld", AccessTools.all);
            Phases.Install();
            try { Menus.Install(); }
            catch (Exception e) { Plugin.Log.LogWarning($"frame-cost.log can't tell when the RTS view is open. {e.Message}"); }
            Cameras.Install();
            Creations.Install();
            Contacts.Install();
            Count(Counters, counters);
            Count(Uploads, uploads);
            suspects = new Suspects(targets.Count);
            try { Content.WriteSizes(); }
            catch (Exception e) { Plugin.Log.LogWarning($"content-sizes.log could not be written. {e.Message}"); }
            Meter.Reset();
            File.WriteAllText(path, $"# {DateTime.Now:yyyy-MM-dd HH:mm:ss}. {targets.Count - failed} methods timed, {failed} could not be, took {clock.Elapsed.TotalSeconds:F0} s. Each is charged with its own time only. Uploads counted: {string.Join(", ", uploads.Keys)}.\n");
            Plugin.Log.LogInfo($"Measuring {targets.Count - failed} methods, {failed} left out. The results go to frame-cost.log.");
            ready = true;
        }

        private static void Count(string[] names, Dictionary<string, ProfilerRecorder> into)
        {
            foreach (string name in names)
            {
                ProfilerRecorder counter = ProfilerRecorder.StartNew(ProfilerCategory.Render, name);
                if (counter.Valid) into[name] = counter;
                else counter.Dispose();
            }
        }

        private void OnDestroy()
        {
            Cameras.Remove();
            Contacts.Remove();
            foreach (ProfilerRecorder counter in counters.Values.Concat(uploads.Values)) counter.Dispose();
        }

        /// <summary>Tells <see cref="suspects"/> what the frame that has just ended did.</summary>
        private void LookForSuspects(bool slowOne)
        {
            for (int i = 0; i < Meter.Frame.Length; i++)
                if (Meter.Frame[i] > 0) suspects.Ran(i);
            foreach (string camera in Cameras.DrawnThisFrame) suspects.Happened(camera);
            Cameras.DrawnThisFrame.Clear();
            foreach (string made in Creations.ThisFrame) suspects.Happened(made);
            Creations.ThisFrame.Clear();
            changes.Clear();
            foreach (KeyValuePair<string, ProfilerRecorder> counter in uploads)
            {
                long value = counter.Value.LastValue;
                lastUploads.TryGetValue(counter.Key, out long before);
                if (value > before) suspects.Happened(counter.Key + " rose");
                if (value > before + (counter.Key.EndsWith("Bytes") ? 4 << 20 : 3)) suspects.Happened(counter.Key + " rose a lot");
                if (value != before) changes.Add($"{counter.Key} {(value - before) / (counter.Key.EndsWith("Bytes") ? 1048576.0 : 1):+0.##;-0.##}");
                lastUploads[counter.Key] = value;
            }
            recent.Enqueue(string.Join(", ", changes));
            if (recent.Count > FramesBefore + 1) recent.Dequeue();
            suspects.EndFrame(slowOne && Phases.Longest(Phases.Frame, 4)
                .Where(p => p.Name.EndsWith("WaitForLastPresentationAndUpdateTime") || p.Name.EndsWith("FinishFrameRendering")).Sum(p => p.Ms) > ShortestWait);
        }

        // Runs before every other Update, so a frame here lasts from one Update to the next.
        private void Update()
        {
            if (!ready) return;
            long now = Stopwatch.GetTimestamp();
            double ms = Meter.Ms(now - lastFrame);
            bool first = lastFrame == 0;
            lastFrame = now;
            bool playing = (GameManager.gameState == GameState.SinglePlayer || GameManager.gameState == GameState.Multiplayer) && UnitRegistry.allUnits.Count > 0;
            int cleaned = GC.CollectionCount(0) - cleanUps;
            cleanUps += cleaned;
            bool inMenu = menuBattle?.GetValue(null) is true;
            if (!playing || inMenu != menu)
            {
                // A short flight counts too. The next one starts a new minute.
                if (sinceReport >= ShortestReport) WriteReport();
                Clear();
                usual = 0;
                menu = inMenu;
                return;
            }
            if (first || ms > 5000)
            {
                Meter.EndFrame();
                Phases.EndFrame();
                Contacts.EndFrame();
                return;
            }
            if (slowFrame != null)
            {
                if (counters.TryGetValue("GPU Frame Time", out ProfilerRecorder gpu)) slowFrameGpu = Math.Max(slowFrameGpu, gpu.LastValue);
                if (counters.TryGetValue("CPU Render Thread Frame Time", out ProfilerRecorder drawing)) slowFrameDrawing = Math.Max(slowFrameDrawing, drawing.LastValue);
                if (++slowFrameAge >= 8) WriteWaitingSlowFrame();
            }
            bool slowOne = usual > 0 && ms > usual + 12 && ms > usual * 2;
            LookForSuspects(slowOne);
            if (slowOne)
            {
                allSlowFrames++;
                if (slowFrames++ < SlowFramesShown) WriteSlowFrame(ms, cleaned);
            }
            usual = usual == 0 ? ms : usual + (Math.Min(ms, usual * 2) - usual) * 0.02;
            int steps = Phases.PhysicsSteps;
            Meter.EndFrame();
            Phases.EndFrame();
            Contacts.EndFrame();
            frames.Add((float)ms);
            if (!menu) measured += ms / 1000;
            physicsSteps += steps;
            sinceReport += ms / 1000;
            foreach (KeyValuePair<string, ProfilerRecorder> counter in counters)
            {
                counted.TryGetValue(counter.Key, out double sum);
                counted[counter.Key] = sum + counter.Value.LastValue;
            }
            if (sinceReport < (menu ? MenuReportEvery : ReportEvery)) return;
            WriteReport();
            Clear();
            // The time that writing took is not a slow frame of the game.
            lastFrame = 0;
            if (measured < Enough || Done == null) return;
            Done();
            Done = null;
        }

        private void Clear()
        {
            frames.Clear();
            counted.Clear();
            slowFrames = allSlowFrames = physicsSteps = 0;
            reflectionsBefore = Reflections.Drawn;
            Reflections.Reasons.Clear();
            sinceReport = 0;
            Meter.EndFrame();
            Meter.Reset();
            Phases.EndFrame();
            Contacts.EndFrame();
            Phases.Reset();
            Cameras.Reset();
            Creations.Reset();
            suspects.Reset();
        }

        private void WriteSlowFrame(double ms, int cleaned)
        {
            IEnumerable<string> top = Enumerable.Range(0, targets.Count).OrderByDescending(i => Meter.Frame[i]).Take(4)
                .Where(i => Meter.Ms(Meter.Frame[i]) > 0.5).Select(i => $"{targets[i].Mod}: {targets[i].Name} {Meter.Ms(Meter.Frame[i]):F1}");
            WriteWaitingSlowFrame();
            slowFrame = $"slow frame {ms:F0} ms (usual {usual:F1}); timed {Meter.Ms(Meter.Frame.Sum()):F1}; {string.Join(" | ", top)}\n" +
                   $"    {Phases.PhysicsSteps} physics steps, {cleaned} memory clean-ups; {string.Join(", ", Phases.Longest(Phases.Frame, 4).Select(p => $"{p.Name} {p.Ms:F1}"))}, {Time.unscaledTimeAsDouble - lastSlowFrame:F2} s after the last one, {Time.frameCount - Reflections.LastFrame} frames after the reflections were redrawn, textures loading {Texture.streamingTextureLoadingCount} and waiting {Texture.streamingTexturePendingLoadCount}\n" +
                   $"    changes up to it, frame by frame: {string.Join(" / ", recent.Select(r => r == "" ? "none" : r))}\n" +
                   $"    {Contacts.Most(4)}; low and slow aircraft: {string.Join(", ", UnitRegistry.allAircraft.Where(a => a != null && a.radarAlt < 40 && a.speed < 90).Select(a => $"{a.unitName} {a.speed:F0} m/s").Take(6).DefaultIfEmpty("none"))}";
            lastSlowFrame = Time.unscaledTimeAsDouble;
            slowFrameAge = 0;
            slowFrameGpu = slowFrameDrawing = 0;
        }

        private void WriteWaitingSlowFrame()
        {
            if (slowFrame == null) return;
            Append($"{slowFrame}; graphics card at most {slowFrameGpu / 1e6:F1} ms, drawing thread at most {slowFrameDrawing / 1e6:F1} ms\n");
            slowFrame = null;
        }

        private void WriteReport()
        {
            int count = frames.Count;
            float[] sorted = frames.OrderBy(f => f).ToArray();
            var text = new StringBuilder();
            text.Append($"\n== {DateTime.Now:HH:mm:ss}{(menu ? " main menu" : "")}: {count} frames, mean {sorted.Average():F2} ms ({1000 / sorted.Average():F0} a second), ")
                .Append($"middle {sorted[count / 2]:F2}, slowest 1% above {sorted[count * 99 / 100]:F1}; {UnitRegistry.allUnits.Count} units, {UnitRegistry.allAircraft.Count} aircraft, camera {Camera.allCamerasCount}, {(double)physicsSteps / count:F1} physics steps a frame\n");
            foreach (KeyValuePair<string, double> counter in counted)
                text.Append($"{counter.Key}: {counter.Value / count:F0}\n");
            text.Append($"textures: {Texture.currentTextureMemory / 1048576} MB, {Texture.streamingMipmapUploadCount} sizes loaded since the start\n");
            text.Append($"{allSlowFrames} slow frames; reflections redrawn {Reflections.Drawn - reflectionsBefore} times ({string.Join(", ", Reflections.Reasons.Select(r => $"{r.Key} {r.Value}"))})\n");
            double timed = Meter.Ms(Meter.Total.Sum()) / count;
            text.Append($"timed {timed:F2} ms a frame; the rest is drawing, physics, waiting and methods that aren't timed\n-- Unity's steps, ms a frame, with the scripts in them\n");
            foreach ((string name, double ms) in Phases.Longest(Phases.Total, 25, count)) text.Append($"{ms:F3}\t{name}\n");
            (int waits, List<(string Name, double OfSlow, double OfAll)> found) = suspects.Find(i => $"{targets[i].Mod}: {targets[i].Name}", 25);
            text.Append($"-- {waits} slow frames only waited or drew. What happened up to 5 frames before them: share of those frames, share of all frames\n");
            foreach ((string name, double ofSlow, double ofAll) in found) text.Append($"{ofSlow:P0}\t{ofAll:P0}\t{name}\n");
            Cameras.Write(text, count);
            text.Append("-- mods, ms a frame\n");
            foreach (var mod in Enumerable.Range(0, targets.Count).GroupBy(i => targets[i].Mod)
                         .Select(g => (Name: g.Key, Ms: Meter.Ms(g.Sum(i => Meter.Total[i])) / count)).Where(m => m.Ms >= 0.002).OrderByDescending(m => m.Ms))
                text.Append($"{mod.Ms:F3}\t{mod.Name}\n");
            text.Append("-- methods, ms a frame, calls a frame, microseconds a call\n");
            foreach (int i in Enumerable.Range(0, targets.Count).OrderByDescending(i => Meter.Total[i]).Take(MethodsShown))
                if (Meter.Calls[i] > 0)
                    text.Append($"{Meter.Ms(Meter.Total[i]) / count:F3}\t{(double)Meter.Calls[i] / count:F1}\t{Meter.Ms(Meter.Total[i]) * 1000 / Meter.Calls[i]:F1}\t{targets[i].Mod}: {targets[i].Name}\n");
            // Looking through everything in the world takes a moment, so it comes after the numbers of this minute.
            if (sinceReport >= ReportEvery)
            {
                try { Content.WriteDrawn(text); }
                catch (Exception e) { text.Append($"what is drawn could not be read: {e.Message}\n"); }
                try { Menus.Write(text); }
                catch (Exception e) { text.Append($"the menus could not be read: {e.Message}\n"); }
            }
            Append(text.Append('\n').ToString());
        }

        private void Append(string text)
        {
            try { File.AppendAllText(path, text); }
            catch (IOException) { }
        }
    }
}
