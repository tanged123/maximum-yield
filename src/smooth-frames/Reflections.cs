using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption;
using UnityEngine;

namespace SmoothFrames
{
    /// <summary>
    /// The game redraws the sky picture that shiny surfaces reflect once a second, and with this pack each redraw makes
    /// two frames late. Here it is redrawn as soon as the sky has visibly changed, and otherwise every ten seconds, or five while passing the clouds.
    /// The brightness of the reflections is still set every second.
    /// The weather mod dims the sun's light while the camera is in the shade of a cloud. The sky doesn't change then, so only
    /// the light's color counts, which the game sets from the time of day.
    /// </summary>
    internal static class Reflections
    {
        /// <summary>How much of the sky may change before the picture is redrawn at once.</summary>
        private const float LongestWait = 10f, SunDegrees = 1f, SunBrightness = 0.05f, Weather = 0.03f, NearClouds = 1500f, Climb = 250f, CloudWait = 5f;

        /// <summary>What the sky looked like when it was last drawn.</summary>
        private struct Sky
        {
            public ReflectionProbe Probe;
            public float Time, Conditions, AboveClouds;
            public Quaternion Sun;
            public Color SunLight;
        }

        /// <summary>The frame of the last redraw, and how many there were.</summary>
        public static int LastFrame, Drawn;
        /// <summary>Why it was redrawn, and how often, since this was last cleared.</summary>
        public static readonly Dictionary<string, int> Reasons = new Dictionary<string, int>();
        private static Sky last;

        public static void Install(Harmony harmony) =>
            Plugin.Rewrite(harmony, AccessTools.Method(typeof(ReflectionProbeManager), nameof(ReflectionProbeManager.UpdateReflectionProbe)), typeof(Reflections), nameof(Replace));

        private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = instructions.ToList();
            var draw = AccessTools.Method(typeof(ReflectionProbe), nameof(ReflectionProbe.RenderProbe), Type.EmptyTypes);
            int calls = code.Count(c => c.Calls(draw));
            if (calls != 1) throw new InvalidOperationException($"the game redraws them in {calls} places, not 1");
            return Transpilers.MethodReplacer(code, draw, AccessTools.Method(typeof(Reflections), nameof(DrawIfChanged)));
        }

        private static int DrawIfChanged(ReflectionProbe probe)
        {
            Sky now = Look(probe);
            string reason = Change(last, now);
            if (reason == null) return 0;
            Reasons.TryGetValue(reason, out int times);
            Reasons[reason] = times + 1;
            last = now;
            LastFrame = Time.frameCount;
            Drawn++;
            return probe.RenderProbe();
        }

        private static Sky Look(ReflectionProbe probe)
        {
            LevelInfo level = NetworkSceneSingleton<LevelInfo>.i;
            return new Sky
            {
                Probe = probe,
                Time = Time.unscaledTime,
                Conditions = level.conditions,
                AboveClouds = level.GetCurrentCam().transform.GlobalPosition().y - level.cloudHeight,
                Sun = level.sun.transform.rotation,
                SunLight = level.sun.color,
            };
        }

        /// <summary>What changed enough to redraw it, or null.</summary>
        private static string Change(in Sky then, in Sky now)
        {
            float waited = now.Time - then.Time;
            if (then.Probe != now.Probe) return "new mission";
            if (waited >= LongestWait) return "time";
            if (Mathf.Abs(now.Conditions - then.Conditions) > Weather) return "weather";
            if (Quaternion.Angle(now.Sun, then.Sun) > SunDegrees) return "sun moved";
            if (Mathf.Abs(now.SunLight.r - then.SunLight.r) + Mathf.Abs(now.SunLight.g - then.SunLight.g) + Mathf.Abs(now.SunLight.b - then.SunLight.b) > SunBrightness) return "sunlight";
            // The sky looks different below, in and above the clouds. A fast jet passes them in seconds, so this waits a little.
            bool nearClouds = Mathf.Min(Mathf.Abs(now.AboveClouds), Mathf.Abs(then.AboveClouds)) < NearClouds;
            return waited >= CloudWait && nearClouds && Mathf.Abs(now.AboveClouds - then.AboveClouds) > Climb ? "clouds" : null;
        }
    }
}
