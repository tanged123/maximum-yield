using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Chaff;

/// <summary>
/// Replaces the game's sums for what chaff does to a missile. The game adds it up as jamming, which blinds a missile with its own
/// radar for longer than an old one, and a missile that homes on jammers never. Here chaff weakens the echo, as ECM does.
/// </summary>
internal static class Clouds
{
    /// <summary>When the latest bundles of an aircraft left it. Forgets an aircraft together with the game.</summary>
    private sealed class Cloud
    {
        internal readonly float[] Times = new float[Rules.FullCloud];
        internal int Next;

        public Cloud() // GetOrCreateValue wants it public
        {
            for (int i = 0; i < Times.Length; i++) Times[i] = float.NegativeInfinity;
        }
    }

    private static readonly ConditionalWeakTable<Aircraft, Cloud> Around = new();

    internal static void Install(Harmony harmony)
    {
        var skip = new HarmonyMethod(typeof(Clouds), nameof(Skip));
        harmony.Patch(Methods.Of(typeof(SARHSeeker), "SARHSeeker_OnChaff"), prefix: skip);
        harmony.Patch(Methods.Of(typeof(ARHSeeker), "ARHSeeker_OnChaff"), prefix: skip);
        harmony.Patch(Methods.Of(typeof(RadarChaff), nameof(RadarChaff.LaunchChaff)), postfix: new HarmonyMethod(typeof(Clouds), nameof(Launched)));
        harmony.Patch(Methods.Of(typeof(Aircraft), nameof(Aircraft.GetRadarReturn)), postfix: new HarmonyMethod(typeof(Clouds), nameof(Weaken)));
    }

    private static bool Skip() => false;

    private static void Launched(Aircraft aircraft) => Add(aircraft, Time.timeSinceLevelLoad);

    internal static void Add(Aircraft aircraft, float now)
    {
        Cloud cloud = Around.GetOrCreateValue(aircraft);
        cloud.Times[cloud.Next] = now; // the oldest one goes
        cloud.Next = (cloud.Next + 1) % cloud.Times.Length;
    }

    /// <summary>Radars of aircraft, ships and the ground ask here too. Only missiles are fooled.</summary>
    private static void Weaken(Aircraft __instance, Unit emitter, ref float __result)
    {
        if (emitter is Missile missile && Around.TryGetValue(__instance, out Cloud cloud))
            __result -= Rules.Weakening(missile.GetSeekerType(), cloud.Times, Time.timeSinceLevelLoad);
    }
}
