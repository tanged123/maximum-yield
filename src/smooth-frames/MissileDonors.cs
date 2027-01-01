using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SmoothFrames
{
    /// <summary>
    /// Each missile of four kinds from the Eroge weapon pack (PL-10, PL-15, PL-16, PL-17) borrows its flame, sound and explosions
    /// from one of the game's own missiles when it is launched. To find that one, the pack goes through all objects in memory, up
    /// to three times for every launch. It finds the same one each time, so the first answer is kept.
    /// </summary>
    internal static class MissileDonors
    {
        private static readonly (string Type, string[] Methods)[] Searches =
        {
            ("PL10MissileMod.EffectsBorrowPatch", new[] { "FindDonorIR" }),
            ("PL15MissileMod.EffectsBorrowPatch", new[] { "FindDonorAAM", "FindDonorArad" }),
            ("PL16MissileMod.EffectsBorrowPatch", new[] { "FindDonorAAM", "FindDonorArad" }),
            ("PL17MissileMod.EffectsBorrowPatch", new[] { "FindDonorAAM", "FindDonorScythe", "FindDonorArad" }),
        };

        private static readonly Dictionary<MethodBase, Missile> Found = new Dictionary<MethodBase, Missile>();

        public static void Install(Harmony harmony)
        {
            int done = 0;
            foreach ((string name, string[] methods) in Searches)
            {
                Type type = SceneSearch.FindType(name);
                if (type == null) continue; // the pack isn't installed
                foreach (string method in methods)
                {
                    MethodInfo search = AccessTools.DeclaredMethod(type, method);
                    if (search == null || search.ReturnType != typeof(Missile) || search.GetParameters().Length != 0)
                    {
                        Plugin.Log.LogWarning($"{name} has no {method} that is known here, so it still searches at every launch.");
                        continue;
                    }
                    harmony.Patch(search, prefix: new HarmonyMethod(typeof(MissileDonors), nameof(Known)),
                        postfix: new HarmonyMethod(typeof(MissileDonors), nameof(Keep)));
                    done++;
                }
            }
            if (done > 0) Plugin.Log.LogInfo($"The missiles that borrow their flames look for them only once ({done} searches).");
        }

        private static bool Known(MethodBase __originalMethod, ref Missile __result)
        {
            if (!Found.TryGetValue(__originalMethod, out Missile known) || !known) return true;
            __result = known;
            return false;
        }

        /// <summary>Only a missile that others are made from is kept. One that is flying is gone soon.</summary>
        private static void Keep(MethodBase __originalMethod, Missile __result)
        {
            if (__result && !__result.gameObject.scene.IsValid()) Found[__originalMethod] = __result;
        }
    }
}
