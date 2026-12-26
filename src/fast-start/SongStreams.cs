using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace FastStart
{
    /// <summary>
    /// The aircraft mods load their takeoff music as whole songs, and Unity unpacks each at once: 0.1 to 0.45 s and 20
    /// to 50 MB per song, even where the mod asks for a compressed one. As a stream a song stays packed in memory and
    /// is unpacked while it plays. Whether that works can only be tried in the running game, so the first start
    /// streams one song and plays it unheard in the menu; once that has worked, later starts stream them all.
    /// Only used once Unity has loaded.
    /// </summary>
    internal static class SongStreams
    {
        /// <summary>Smaller files are sound effects, which must be ready at once.</summary>
        private const long SmallestSong = 1200 * 1024;

        private static readonly string Proof = Path.Combine(Paths.CachePath, "FastStart", "streamed-songs.txt");

        /// <summary>The trial counts for this version of the game's engine and of this class only.</summary>
        private static string Works => $"works 1 {Application.unityVersion}";

        private static bool proven;
        private static UnityWebRequest trialRequest;
        private static AudioClip trial;
        private static int streamed;

        public static void Install()
        {
            var settings = new ConfigFile(Path.Combine(Paths.ConfigPath, "tanged123.faststart.cfg"), true);
            if (!settings.Bind("Loading", "Stream Takeoff Music", true,
                "Keep the aircraft mods' songs packed in memory and unpack them while they play. Turn off if a takeoff has no music.").Value) return;
            proven = File.Exists(Proof) && File.ReadAllText(Proof) == Works;
            var harmony = new Harmony("tanged123.faststart.songs");
            harmony.Patch(AccessTools.Method(typeof(UnityWebRequest), nameof(UnityWebRequest.SendWebRequest)),
                prefix: Patcher.Method(typeof(SongStreams), nameof(BeforeSend)));
            harmony.Patch(AccessTools.Method(typeof(DownloadHandlerAudioClip), nameof(DownloadHandlerAudioClip.GetContent)),
                postfix: Patcher.Method(typeof(SongStreams), nameof(AfterGet)));
            if (!proven)
            {
                var host = new GameObject("Fast Start song trial") { hideFlags = HideFlags.HideAndDontSave };
                host.AddComponent<Trial>();
            }
        }

        private static void BeforeSend(UnityWebRequest __instance)
        {
            try
            {
                if (!proven && trialRequest != null || !(__instance.downloadHandler is DownloadHandlerAudioClip handler) || !IsSong(__instance.url)) return;
                handler.streamAudio = true;
                streamed++;
                if (!proven) trialRequest = __instance;
            }
            catch (Exception e) { Patcher.Log.LogWarning($"songs: one is unpacked as before. {e.GetType().Name}: {e.Message}"); }
        }

        private static bool IsSong(string url)
        {
            if (!url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || !url.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) return false;
            var file = new FileInfo(new Uri(url).LocalPath);
            return file.Exists && file.Length >= SmallestSong;
        }

        private static void AfterGet(UnityWebRequest www, AudioClip __result)
        {
            if (www == trialRequest && trial == null) trial = __result;
        }

        /// <summary>Plays the first streamed song at a volume nobody hears: the start, the middle and the start again.</summary>
        private sealed class Trial : MonoBehaviour
        {
            private const float CalmFor = 5, GiveUpAfter = 300;

            private IEnumerator Start()
            {
                float calm = 0, waited = 0;
                while (trial == null || calm < CalmFor)
                {
                    yield return null;
                    calm = Time.unscaledDeltaTime < 0.1f && Application.isFocused ? calm + Time.unscaledDeltaTime : 0;
                    waited += Time.unscaledDeltaTime;
                    if (waited > GiveUpAfter) { End("no song to try, or the game was never calm"); yield break; }
                }

                var source = gameObject.AddComponent<AudioSource>();
                source.clip = trial;
                source.volume = 0.002f;
                source.spatialBlend = 0;
                source.ignoreListenerPause = true;
                var failed = new List<string>();
                foreach (float from in new[] { 0f, 0.5f, 0f })
                {
                    source.Stop();
                    source.Play();
                    if (from > 0) source.time = trial.length * from;
                    int began = source.timeSamples;
                    float loudest = 0;
                    var heard = new float[1024];
                    for (float t = 0; t < 4; t += Time.unscaledDeltaTime)
                    {
                        yield return null;
                        source.GetOutputData(heard, 0);
                        foreach (float sample in heard) loudest = Math.Max(loudest, Math.Abs(sample));
                    }
                    if (!source.isPlaying || source.timeSamples <= began || loudest <= 0)
                        failed.Add($"from {from:P0}: playing {source.isPlaying}, moved {source.timeSamples - began}, loudest {loudest}");
                }
                source.Stop();
                if (failed.Count > 0) { End("the trial failed, " + string.Join("; ", failed)); yield break; }
                Directory.CreateDirectory(Path.GetDirectoryName(Proof));
                File.WriteAllText(Proof, Works);
                End($"'{trial.name}' plays as a stream ({trial.length:F0} s). All of them are streamed from the next start on");
            }

            private void End(string result)
            {
                Patcher.Log.LogInfo($"Songs: {result}. {streamed} streamed in this start.");
                Destroy(gameObject);
            }
        }
    }
}
