using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace LegacyModCompat
{
    /// <summary>
    /// A warhead needs an explosion for hits on ground, armour and under water. When a modded one lacks the explosion it
    /// needs, the game stops halfway through the detonation, before a small warhead has done its blast damage.
    /// The missing ones are replaced with another explosion of the same warhead. The game copes without one for air bursts.
    /// </summary>
    [HarmonyPatch(typeof(Missile.Warhead), nameof(Missile.Warhead.Detonate))]
    internal static class WarheadEffects
    {
        private static readonly HashSet<string> Reported = new HashSet<string>();

        [HarmonyPrefix]
        private static bool FillIn(Rigidbody rb, bool armed, GameObject ___airEffect,
            ref GameObject ___armorEffect, ref GameObject ___terrainEffect, ref GameObject ___underwaterEffect)
        {
            if (!armed || (___armorEffect && ___terrainEffect && ___underwaterEffect)) return true;

            var any = new[] { ___armorEffect, ___terrainEffect, ___airEffect, ___underwaterEffect }.FirstOrDefault(e => e);
            if (Reported.Add(rb.name))
                Plugin.Log.LogInfo($"{rb.name} lacks explosions for:{Missing(___armorEffect, " armour")}"
                    + $"{Missing(___terrainEffect, " ground")}{Missing(___underwaterEffect, " under water")}. "
                    + (any ? $"Using {any.name}." : "It has none at all, so it goes off without one."));
            if (!any) return false;

            if (!___armorEffect) ___armorEffect = any;
            if (!___terrainEffect) ___terrainEffect = any;
            if (!___underwaterEffect) ___underwaterEffect = any;
            return true;
        }

        private static string Missing(GameObject effect, string name) => effect ? "" : name;
    }
}
