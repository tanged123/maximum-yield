using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmoothFrames
{
    /// <summary>
    /// Finds out which part of a slow picture costs the graphics card its time. In a pause the picture stands still, so it leaves out one part after
    /// the other for a few frames each and compares. That flickers for some seconds, so it is off unless its setting is on, stops at once
    /// when the pause ends, and turns the setting off when it is through.
    /// </summary>
    internal sealed class PictureTest : MonoBehaviour
    {
        private const float PauseSeconds = 5;
        private const double SlowCardMs = 12;

        internal static ConfigEntry<bool> Wanted;

        private ProfilerRecorder card;
        private Action putBack;     // undoes the part that is left out now
        private Coroutine running;
        private float pausedSince = -1;
        private bool gaveUp;

        private static bool Paused => GameManager.gameState == GameState.SinglePlayer && Time.timeScale == 0 && Application.isFocused;

        private void Start() => card = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time");

        private void OnDestroy()
        {
            PutBack();
            card.Dispose();
        }

        private void Update()
        {
            if (!Wanted.Value || !card.Valid) return;
            if (GameManager.gameState != GameState.SinglePlayer) gaveUp = false;   // the next mission may go better
            if (!Paused)
            {
                pausedSince = -1;
                if (running == null) return;
                StopAllCoroutines();
                running = null;
                PutBack();
                Plugin.Log.LogInfo("Picture test: stopped, the pause ended first. The next slow pause tries again.");
                return;
            }
            if (pausedSince < 0) pausedSince = Time.realtimeSinceStartup;
            if (gaveUp || running != null || Time.realtimeSinceStartup - pausedSince < PauseSeconds || card.LastValue / 1e6 < SlowCardMs) return;
            running = StartCoroutine(Test());
            if (gaveUp) running = null;
        }

        private IEnumerator Test()
        {
            List<(string Name, Action Off, Action On)> parts;
            try { parts = Parts(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Picture test: not possible. " + e);
                gaveUp = true;
                running = null;
                yield break;
            }
            var cost = new PictureCost();
            double ms = 0;
            for (int i = 0; i <= parts.Count; i++)
            {
                if (i % PictureCost.PartsPerWhole == 0 || i == parts.Count)
                {
                    yield return Read(value => ms = value);
                    cost.Whole(ms);
                }
                if (i == parts.Count) break;
                putBack = parts[i].On;
                try { parts[i].Off(); }
                catch (Exception e) { Plugin.Log.LogWarning($"Picture test: {parts[i].Name} can't be left out. {e.Message}"); }
                yield return Read(value => ms = value);
                PutBack();
                cost.Without(parts[i].Name, ms);
            }
            running = null;
            Wanted.Value = false;
            Plugin.Log.LogInfo(cost.Line());
        }

        private IEnumerator Read(Action<double> result)
        {
            for (int i = 0; i < PictureCost.Settle; i++) yield return null;
            double sum = 0;
            for (int i = 0; i < PictureCost.Read; i++)
            {
                yield return null;
                sum += card.LastValue / 1e6;
            }
            result(sum / PictureCost.Read);
        }

        private void PutBack()
        {
            Action undo = putBack;
            putBack = null;
            try { undo?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogWarning("Picture test: a part couldn't be put back. " + e); }
        }

        /// <summary>Everything that can be left out alone: the sun's shadows, New Maps' ground, finishing touches, every step a mod or the game
        /// adds to drawing, every layer of objects and every other camera.</summary>
        private static List<(string, Action, Action)> Parts()
        {
            var parts = new List<(string, Action, Action)>();
            Camera main = Camera.main;
            if (main == null) throw new InvalidOperationException("there is no main camera");
            UniversalAdditionalCameraData data = main.GetUniversalAdditionalCameraData();

            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                LightShadows shadows = sun.shadows;
                parts.Add(("the sun's shadows", () => sun.shadows = LightShadows.None, () => { if (sun != null) sun.shadows = shadows; }));
            }
            Type terrain = AccessTools.TypeByName("NewMaps.MapTerrain");
            if (terrain != null && FindAnyObjectByType(terrain) is Behaviour { enabled: true } ground)
                parts.Add(("New Maps' ground", () => ground.enabled = false, () => { if (ground != null) ground.enabled = true; }));
            if (data.renderPostProcessing)
                parts.Add(("finishing touches", () => data.renderPostProcessing = false, () => { if (data != null) data.renderPostProcessing = true; }));

            var steps = (List<ScriptableRendererFeature>)AccessTools.Property(typeof(ScriptableRenderer), "rendererFeatures").GetValue(data.scriptableRenderer);
            foreach (ScriptableRendererFeature step in steps)
                if (step != null && step.isActive)
                    parts.Add(("step " + step.name, () => step.SetActive(false), () => { if (step != null) step.SetActive(true); }));

            int mask = main.cullingMask;
            for (int i = 0; i < 32; i++)
            {
                int layer = 1 << i;
                if ((mask & layer) == 0 || string.IsNullOrEmpty(LayerMask.LayerToName(i))) continue;
                parts.Add(("layer " + LayerMask.LayerToName(i), () => main.cullingMask = mask & ~layer, () => { if (main != null) main.cullingMask = mask; }));
            }
            foreach (Camera camera in Camera.allCameras)
                if (camera != main)
                    parts.Add(("camera " + camera.name, () => camera.enabled = false, () => { if (camera != null) camera.enabled = true; }));
            return parts;
        }
    }
}
