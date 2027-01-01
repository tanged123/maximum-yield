using System;
using System.Diagnostics;
using HarmonyLib;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// While a mission loads, the game stands still for up to a second or more at a time. The sound system stalls with
    /// it and repeats its last moment over and over, which sounds like a crash. So all sound is turned off as soon as
    /// the loading screen shows, and comes back softly once the game runs evenly again.
    /// </summary>
    internal sealed class LoadingSound : MonoBehaviour
    {
        private const float Steady = 0.06f, FadeIn = 0.8f, WaitAtMost = 5f;
        private const int SteadyFrames = 8;

        private static LoadingSound instance;
        private static readonly AccessTools.FieldRef<LoadingScreen> Screen = AccessTools.StaticFieldRefAccess<LoadingScreen>(AccessTools.Field(typeof(LoadingScreen), "i"));

        /// <summary>Whether the sound is off because a mission loads.</summary>
        internal static bool Quiet => instance && instance.quiet;

        private bool quiet, fading;
        private float hiddenFor;
        private int steady;

        // For the log: how long the loading stood still, and how much sound was lost.
        private readonly Stopwatch clock = new Stopwatch();
        private double soundStarted, longest, lastFrame;
        private int longFrames, cleanUps;

        public static void Install(Harmony harmony, GameObject host)
        {
            harmony.Patch(AccessTools.Method(typeof(LoadingScreen), nameof(LoadingScreen.ShowLoadingScreen)),
                postfix: new HarmonyMethod(typeof(LoadingSound), nameof(Shown)));
            instance = host.AddComponent<LoadingSound>();
        }

        private static void Shown()
        {
            try { if (!GameManager.IsHeadless) instance.Begin(); }
            catch (Exception e) { Plugin.Log.LogWarning("Sound while loading: " + e.Message); }
        }

        private void Begin()
        {
            AudioListener.volume = 0f;
            fading = false;
            hiddenFor = 0f;
            steady = 0;
            if (quiet) return; // one loading screen after another
            quiet = true;
            clock.Restart();
            soundStarted = AudioSettings.dspTime;
            longest = lastFrame = 0;
            longFrames = 0;
            cleanUps = GC.CollectionCount(0);
        }

        private void Update()
        {
            if (fading)
            {
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, 1f, Mathf.Min(Time.unscaledDeltaTime, Steady) / FadeIn);
                fading = AudioListener.volume < 1f;
            }
            if (!quiet) return;

            double now = clock.Elapsed.TotalMilliseconds, frame = now - lastFrame;
            lastFrame = now;
            longest = Math.Max(longest, frame);
            if (frame > 100) longFrames++;

            LoadingScreen screen = Screen();
            if (screen != null && screen.gameObject.activeInHierarchy)
            {
                hiddenFor = 0f;
                steady = 0;
                return;
            }
            hiddenFor += Time.unscaledDeltaTime;
            steady = Time.unscaledDeltaTime < Steady ? steady + 1 : 0;
            if (steady < SteadyFrames && hiddenFor < WaitAtMost) return;
            quiet = false;
            fading = true;
            double seconds = now / 1000;
            Plugin.Log.LogInfo($"Loading: {seconds:F1} s without sound, {longFrames} frames over 100 ms, longest {longest:F0} ms, {GC.CollectionCount(0) - cleanUps} memory clean-ups; "
                + $"the sound system stood still for {Math.Max(0, seconds - (AudioSettings.dspTime - soundStarted)):F1} s of it.");
        }

        private void OnDestroy() => AudioListener.volume = 1f;
    }
}
