using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace LeanMemory
{
    /// <summary>
    /// Unity can load a texture only as sharp as the cameras can show it, if the texture is marked for that when it is
    /// built. Hardly any mod does. This marks the textures, and the songs, of every pack in Blueprinter's cache, which is a copy that
    /// Blueprinter makes itself, before Blueprinter loads them, and turns the feature on in the game.
    /// Without this plugin the marks do nothing.
    /// </summary>
    internal static class Streaming
    {
        private const string Format = "3"; // raise it to look at every pack again
        private const int MostStepsDown = 2; // a texture never drops below a quarter of its width and height
        private const float Megabyte = 1 << 20;
        private const int SmallestRoom = 1024; // megabytes
        private const int SpareRoom = 384; // megabytes for textures that were just in view, so that looking away and back loads nothing

        private static readonly WaitForSecondsRealtime Pause = new WaitForSecondsRealtime(2f);
        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> preparedPaths;
        private static string donePath;
        private static int roomMegabytes;

        public static void Install(Harmony harmony, Assembly blueprinter, string folder, int room)
        {
            if (!SystemInfo.supportsMipStreaming) throw new NotSupportedException("this graphics card cannot stream textures");
            Type cache = blueprinter.GetType("Blueprinter.BundleCache", true);
            preparedPaths = (Dictionary<string, string>)(AccessTools.Field(cache, "PreparedPaths")?.GetValue(null) ?? throw new MissingFieldException("BundleCache.PreparedPaths"));
            donePath = Path.Combine(folder, "streaming.txt");
            roomMegabytes = room;
            harmony.Patch(AccessTools.Method(cache, "TryGetPreparedPath") ?? throw new MissingMethodException("BundleCache.TryGetPreparedPath"),
                prefix: new HarmonyMethod(typeof(Streaming), nameof(BeforePackLoads)));
        }

        // Blueprinter has filled its cache and is about to load the packs from it, one after the other.
        private static void BeforePackLoads()
        {
            if (preparedPaths.Values.All(Seen.Contains)) return;
            try
            {
                Apply();
                MarkNew();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("New packs load at full size: " + e);
            }
        }

        private static void MarkNew()
        {
            var clock = Stopwatch.StartNew();
            Directory.CreateDirectory(Path.GetDirectoryName(donePath));
            var done = new HashSet<string>(File.Exists(donePath) ? File.ReadAllLines(donePath) : new string[0]);
            List<string> packs = preparedPaths.Values.Where(path => Seen.Add(path) && File.Exists(path)).ToList();
            List<string> waiting = packs.Where(path => !done.Contains(Identity(path))).ToList();
            if (waiting.Count == 0) return;

            int textures = 0, songs = 0;
            long bytes = 0, songBytes = 0;
            Parallel.ForEach(waiting, new ParallelOptions { MaxDegreeOfParallelism = 4 }, path =>
            {
                string copy = path + ".leanmemory";
                try
                {
                    PackTextures.Result result = PackTextures.Mark(path, copy);
                    if (result.Textures + result.Songs == 0) return;
                    File.Delete(path);
                    File.Move(copy, path);
                    Interlocked.Add(ref textures, result.Textures);
                    Interlocked.Add(ref bytes, result.Bytes);
                    Interlocked.Add(ref songs, result.Songs);
                    Interlocked.Add(ref songBytes, result.SongBytes);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("This pack loads at full size: " + Path.GetFileName(path) + ". " + e);
                }
                finally
                {
                    File.Delete(copy);
                }
            });
            // Packs that could not be marked are listed too: trying again at every start would not help them.
            File.WriteAllLines(donePath, Seen.Where(File.Exists).Select(Identity));
            Plugin.Log.LogInfo("Streaming: marked " + textures + " textures (" + (bytes >> 20) + " MB at full size) and " + songs + " songs (" + (songBytes >> 20) + " MB unpacked) in " + waiting.Count
                + " new or changed packs, took " + clock.ElapsedMilliseconds + " ms. Later starts skip this.");
        }

        private static string Identity(string path)
        {
            var file = new FileInfo(path);
            return Format + "|" + file.Name + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
        }

        // The game sets its quality level again at times, which puts these back.
        private static void Apply()
        {
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsAddAllCameras = true;
            QualitySettings.streamingMipmapsMaxLevelReduction = MostStepsDown;
            // The budget also counts every texture that cannot be streamed.
            QualitySettings.streamingMipmapsMemoryBudget = Texture.nonStreamingTextureMemory / Megabyte + Room();
        }

        /// <summary>What the cameras can show right now needs this much, in megabytes, as Unity works it out before any limit.</summary>
        private static int Wanted() => (int)((Texture.desiredTextureMemory - (float)Texture.nonStreamingTextureMemory) / Megabyte);

        /// <summary>
        /// Unity only drops textures that nothing shows any more once its budget is full. The room follows what is in
        /// view, so that they don't pile up over a session, and never cuts into what is in view below the setting.
        /// </summary>
        private static int Room() => Mathf.Min(Mathf.Max(Wanted() + SpareRoom, SmallestRoom), roomMegabytes);

        /// <summary>Runs for as long as the game does.</summary>
        public static IEnumerator Run()
        {
            while (true)
            {
                Apply();
                foreach (Camera camera in Camera.allCameras)
                {
                    if (camera.TryGetComponent(out StreamingController _)) continue;
                    // One step sharper than Unity works out, for models whose texture is spread unevenly.
                    camera.gameObject.AddComponent<StreamingController>().streamingMipmapBias = -1f;
                }
                yield return Pause;
            }
        }

        /// <summary>Logs once a minute how sharp the streamed textures are, when that has changed.</summary>
        public static IEnumerator Report()
        {
            var pause = new WaitForSecondsRealtime(60f);
            string last = null;
            while (true)
            {
                yield return pause;
                var atLevel = new int[MostStepsDown + 1];
                Texture2D sharp = null;
                foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
                {
                    if (!texture.streamingMipmaps) continue;
                    int level = Mathf.Clamp(texture.loadedMipmapLevel, 0, MostStepsDown);
                    atLevel[level]++;
                    if (level == 0) sharp = texture;
                }
                string now = atLevel[0] + " at full size, " + atLevel[1] + " at half, " + atLevel[2] + " at a quarter; they hold "
                    + ((long)(Texture.currentTextureMemory - Texture.nonStreamingTextureMemory) >> 20) + " of " + Room()
                    + " MB, " + Wanted() + " MB of it for what is in view, all other textures " + (Texture.nonStreamingTextureMemory >> 20) + " MB";
                if (now != last) Plugin.Log.LogInfo("Streaming: " + now + (sharp ? ". One at full size: " + sharp.name : "") + ".");
                last = now;
            }
        }
    }
}
