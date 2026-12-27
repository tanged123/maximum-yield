using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using AceTiers.Paint;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AceTiers
{
    /// <summary>
    /// Paints the liveries that NO Aces High generates. The mod still chooses the style and colours, places emblems and
    /// numbers and puts the result on the jet; only the paint under them is ours. If it fails, the mod paints as before.
    /// </summary>
    internal static class Liveries
    {
        private static ManualLogSource log;
        private static Settings settings;
        private static Skin skin;
        private static FieldInfo style, seed;

        /// <summary>The mod hands its painter only the style, so this remembers whose it is.</summary>
        private static readonly ConditionalWeakTable<object, string> squadrons = new ConditionalWeakTable<object, string>();
        private static readonly HashSet<string> told = new HashSet<string>();

        internal static void Apply(Harmony harmony, Assembly acesHigh, Settings chosen, ManualLogSource logger)
        {
            log = logger;
            settings = chosen;
            skin = new Skin(acesHigh);
            Type recipe = AccessTools.TypeByName("NOAcesHigh.LiveryRecipe") ?? throw new MissingMemberException("NOAcesHigh", "LiveryRecipe");
            Type painter = AccessTools.TypeByName("NOAcesHigh.LiveryPaint") ?? throw new MissingMemberException("NOAcesHigh", "LiveryPaint");
            style = AccessTools.DeclaredField(recipe, "Style") ?? throw new MissingFieldException("LiveryRecipe", "Style");
            seed = AccessTools.DeclaredField(style.FieldType, "Seed") ?? throw new MissingFieldException("LiveryStyle", "Seed");
            MethodInfo made = AccessTools.DeclaredMethod(recipe, "For") ?? throw new MissingMethodException("LiveryRecipe", "For");
            MethodInfo paint = AccessTools.DeclaredMethod(painter, "Paint") ?? throw new MissingMethodException("LiveryPaint", "Paint");
            harmony.Patch(made, postfix: new HarmonyMethod(typeof(Liveries), nameof(Remember)));
            harmony.Patch(paint, prefix: new HarmonyMethod(typeof(Liveries), nameof(Paint)));
        }

        private static void Remember(object __result, string squadron)
        {
            object made = __result == null ? null : style.GetValue(__result);
            if (made == null || squadron == null) return;
            squadrons.Remove(made);
            squadrons.Add(made, squadron);
        }

        /// <summary>Runs on the mod's own background thread, like the painter it replaces.</summary>
        /// <returns>False when the livery is painted, which skips the mod's painter.</returns>
        private static bool Paint(object surface, byte[] detail, int size, object s, float finLow, float finHigh, float bandAt, bool sidesDiffer, ref Color32[] __result)
        {
            if (!settings.OwnLiveries) return true;
            try
            {
                squadrons.TryGetValue(s, out string squadron);
                Scheme own = Schemes.Of(squadron);
                // Only the low bits: the pattern functions multiply the seed.
                __result = skin.Paint(surface, detail, size, own ?? Common.Of(s, bandAt), (int)seed.GetValue(s) & 0xffff, finLow, finHigh, sidesDiffer);
                bool first;
                lock (told) first = told.Add(squadron ?? "");
                if (first) log.LogInfo($"Painted {(own == null ? "a livery" : "the own scheme")} for {squadron ?? "a squadron"}.");
                return false;
            }
            catch (Exception ex)
            {
                log.LogError($"An ace livery could not be painted, so NO Aces High paints it: {ex}");
                return true;
            }
        }
    }
}
