using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Limits the YJ-17, YJ-20 and Dark Eagle on ships. The Eroge naval collection gives a Type 055 24 of these hypersonic
    /// missiles and lets each launcher fire twice a second, faster than any escort can shoot them down. The game's own ships
    /// carry none.
    /// Each launcher now holds a third as many and waits between launches. The missiles themselves stay as they are.
    /// </summary>
    internal static class ShipMissiles
    {
        internal static readonly HashSet<string> Hypersonic = new HashSet<string> { "YJ17_ship", "YJ20_Missile_ship", DarkEagle.Key };

        private static readonly AccessTools.FieldRef<MissileLauncher, float> Interval = AccessTools.FieldRefAccess<MissileLauncher, float>("fireInterval");

        /// <summary>Launchers that have their limit. The game may enable one again later, with fewer missiles left.</summary>
        private static readonly ConditionalWeakTable<MissileLauncher, object> limited = new ConditionalWeakTable<MissileLauncher, object>();

        private static float share = 1f;
        private static float seconds;

        /// <summary>Runs last before the game reads the magazine as full, when the naval mod has already chosen the missile.</summary>
        internal static void Install(Harmony harmony, float shareKept, float secondsBetween)
        {
            share = shareKept;
            seconds = secondsBetween;
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MissileLauncher), "OnEnable"),
                prefix: new HarmonyMethod(typeof(ShipMissiles), nameof(BeforeEnable)) { priority = Priority.Last });
        }

        private static void BeforeEnable(MissileLauncher __instance)
        {
            // Compared without Unity's lifetime check, which asks the engine.
            MissileDefinition missile = __instance.missile;
            if (missile is null || missile.jsonKey == null || !Hypersonic.Contains(missile.jsonKey)) return;
            if (limited.TryGetValue(__instance, out _)) return;
            limited.Add(__instance, null);
            __instance.ammo = Kept(__instance.ammo, share);
            Interval(__instance) = Mathf.Max(Interval(__instance), seconds);
        }

        /// <summary>Rounded up, so that a launcher never ends up empty.</summary>
        internal static int Kept(int missiles, float share)
        {
            // The small step back keeps 0.3333 of 12 at 4 and 0.1 of 10 at 1, whatever the rounding of the share.
            return Mathf.Min(missiles, (int)System.Math.Ceiling(missiles * (double)share - 0.01));
        }
    }
}
