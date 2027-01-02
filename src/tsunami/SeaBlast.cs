using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Tsunami;

/// <summary>
/// Keeps the burnt ground, dust, fires and black smoke of the mod Nuke Aftermath off the sea. It takes the first ground under a blast
/// without asking whether that lies under water, so a blast at sea would set the sea floor alight. Its fireball, flash, clouds and
/// shaking stay, and nothing changes on land. The mod's own file stays as it is.
/// </summary>
internal static class SeaBlast
{
    internal const string Guid = "talamander.no.nukeaftermath";

    private static Func<bool> on;
    private static FieldInfo firePlace;

    /// <summary>Hooks into the mod, if it is there. All three places or none: half of them would leave smoke without fire.</summary>
    /// <param name="mod">The mod's main type, or null when it isn't installed.</param>
    /// <param name="wanted">The setting, asked anew at every blast.</param>
    /// <returns>Whether the sea stays free of fires.</returns>
    internal static bool Connect(Harmony harmony, Type mod, Func<bool> wanted)
    {
        if (mod == null) return false;
        on = wanted;
        MethodInfo blast = Find(mod, "BlastFx", "Init"), burn = Find(mod, "BurnDecal", "Spawn"), fires = Find(mod, "GroundFires", "PlaceFires");
        firePlace = AccessTools.Field(mod.Assembly.GetType(mod.Namespace + ".GroundFires+Fire", true), "pos") ?? throw new MissingFieldException("Fire", "pos");
        harmony.Patch(blast, prefix: new HarmonyMethod(typeof(SeaBlast), nameof(NoGround)));
        harmony.Patch(burn, prefix: new HarmonyMethod(typeof(SeaBlast), nameof(NoBurn)));
        harmony.Patch(fires, postfix: new HarmonyMethod(typeof(SeaBlast), nameof(NoFires)));
        return true;
    }

    private static MethodInfo Find(Type mod, string type, string method) =>
        AccessTools.Method(mod.Assembly.GetType(mod.Namespace + "." + type, true), method) ?? throw new MissingMethodException(type, method);

    /// <summary>Whether a height above the map's origin, which lies at sea level, is under water.</summary>
    internal static bool UnderWater(float heightOnMap) => heightOnMap < 0f;

    // For a blast too high to touch the ground the mod itself leaves out dust, fires, smoke and embers.
    private static void NoGround(Vector3 localGroundZero, ref bool hasGround)
    {
        if (on() && UnderWater(localGroundZero.y - Datum.LocalSeaY)) hasGround = false;
    }

    private static bool NoBurn(Vector3 localGroundZero, ref GameObject __result)
    {
        if (!on() || !UnderWater(localGroundZero.y - Datum.LocalSeaY)) return true;
        __result = null;
        return false;
    }

    // A blast on the shore: the fires on land stay, those in the water go. The mod keeps their places in map coordinates.
    private static void NoFires(IList ___fires)
    {
        if (!on()) return;
        for (int i = ___fires.Count - 1; i >= 0; i--)
            if (UnderWater(((Vector3)firePlace.GetValue(___fires[i])).y)) ___fires.RemoveAt(i);
    }
}
