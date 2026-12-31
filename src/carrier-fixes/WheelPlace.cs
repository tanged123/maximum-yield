using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The game pushes an aircraft up at the top of each strut, not where the wheel touches the ground. The MiG-21K's main legs
/// lean, so that point is 25 cm ahead of where its wheels stand, and most of its weight is just as far forward. With missiles under
/// the wings it fell back onto its tail. This holds it up further back, like the main wheels of the real one, which leave
/// about a tenth of the weight on the nose wheel. Nothing changes in the air, and the wheels stay where they are drawn.
/// </summary>
internal static class WheelPlace
{
    /// <summary>How far forward the main legs hold the MiG-21K up, in metres from its middle.</summary>
    internal const float Mig21Main = -1f;

    private static readonly AccessTools.FieldRef<LandingGear, Transform> CastPoint = AccessTools.FieldRefAccess<LandingGear, Transform>("castPoint");
    private static readonly AccessTools.FieldRef<LandingGear, GameObject> BumpStop = AccessTools.FieldRefAccess<LandingGear, GameObject>("bumpStop");
    private static readonly AccessTools.FieldRef<LandingGear, float> Travel = AccessTools.FieldRefAccess<LandingGear, float>("suspensionTravel");
    private static readonly AccessTools.FieldRef<LandingGear, bool> Steering = AccessTools.FieldRefAccess<LandingGear, bool>("steering");

    /// <summary>The top of the strut: the game looks for the ground from here and pushes the aircraft up here.</summary>
    internal static Transform Top(LandingGear gear) => CastPoint(gear) != null ? CastPoint(gear) : BumpStop(gear).transform;

    /// <summary>Runs after the leg has chosen its own point, and before the aircraft first stands on it.</summary>
    internal static void AfterAwake(LandingGear __instance, Aircraft ___aircraft)
    {
        if (___aircraft == null || ___aircraft.definition == null || !Moves(___aircraft.definition.jsonKey, Steering(__instance))) return;
        Transform top = Top(__instance), body = ___aircraft.transform;
        Transform point = new GameObject("wheel load").transform;
        point.SetParent(top.parent, false); // So it folds away with the leg.
        point.SetPositionAndRotation(body.TransformPoint(Moved(__instance, top, body)), body.rotation);
        CastPoint(__instance) = point;
    }

    /// <summary>Where a leg holds its aircraft up, seen from the aircraft, also for a stored one whose legs haven't woken up.</summary>
    internal static Vector3 HoldsAt(Aircraft aircraft, string key, LandingGear gear)
    {
        Transform top = Top(gear), body = aircraft.transform;
        return Moves(key, Steering(gear)) ? Moved(gear, top, body) : body.InverseTransformPoint(top.position);
    }

    internal static bool Moves(string key, bool steering) => Plugin.HoldFurtherBack.Value && key == PartWeights.Mig21 && !steering;

    private static Vector3 Moved(LandingGear gear, Transform top, Transform body) =>
        Moved(body.InverseTransformPoint(top.position - top.up * Travel(gear)), Travel(gear));

    /// <summary>Straight above where the leg reaches at full length, so the aircraft stands as high as before, and further back.</summary>
    internal static Vector3 Moved(Vector3 reach, float travel) => new Vector3(reach.x, reach.y + travel, Mig21Main);
}
