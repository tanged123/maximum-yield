using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// Near the camera, each part of an aircraft weighs where its shape is. Far from it, and in the encyclopedia, the game joins
/// the parts and puts each one's weight at the part's origin, unless its author marked another place. The MiG-21K's author
/// left nearly all origins at the middle of the aircraft, so with empty tanks its weight was behind the main wheels and it
/// sat on its tail. This marks where those parts really are. Total weight and fuel stay the same.
/// </summary>
internal static class PartWeights
{
    internal const string Mig21 = "MiG21K";

    /// <summary>An origin further than this from the middle was placed on purpose, so the part is left alone.</summary>
    private const float Misplaced = 0.5f;

    /// <summary>
    /// Centres of the MiG-21K's parts in metres, seen from the aircraft: starboard, up, forward. Worked out from the shapes
    /// the parts collide with, which is where the game puts their weight near the camera.
    /// </summary>
    internal static readonly Dictionary<string, Vector3> Mig21Centres = new Dictionary<string, Vector3>
    {
        [Mig21Body] = new Vector3(0f, 0.40f, 0.38f),
        ["cone"] = new Vector3(0f, 0.07f, 6.61f),
        ["Fuselage_cover_nose"] = new Vector3(0f, 0.10f, 5.85f),
        ["Cockpit"] = new Vector3(0f, 0.52f, 3.35f),
        ["Fuselage_cover_middle"] = new Vector3(0f, 0.23f, -2.92f),
        ["Fuselage_cover_tail"] = new Vector3(0f, 0.30f, -5.26f),
        ["Tail_panel"] = new Vector3(0f, 1.81f, -6.09f),
        ["Belly_ducts_R"] = new Vector3(0.46f, -0.52f, 2.11f),
        ["Belly_ducts_L"] = new Vector3(-0.45f, -0.51f, 2.11f),
        ["Right_wing_panel_inner"] = new Vector3(1.37f, 0.10f, -0.53f),
        ["Left_wing_panel_inner"] = new Vector3(-1.36f, 0.10f, -0.53f),
        ["Right_wing_panel_outer"] = new Vector3(2.92f, -0.03f, -1.63f),
        ["Left_wing_panel_outer"] = new Vector3(-2.86f, -0.03f, -1.56f),
        ["Right_gunpod"] = new Vector3(1.45f, -0.44f, -0.25f),
        ["Left_gunpod"] = new Vector3(-1.47f, -0.44f, -0.25f),
    };

    /// <summary>The body is the aircraft itself, and the game renames that one when it spawns.</summary>
    internal const string Mig21Body = "";

    private static readonly AccessTools.FieldRef<UnitPart, Transform> Mark = AccessTools.FieldRefAccess<UnitPart, Transform>("centerOfMass");

    /// <summary>Runs before the game first adds up the weights of a new aircraft.</summary>
    internal static void AfterAwake(Aircraft __instance)
    {
        if (__instance.definition == null || __instance.definition.jsonKey != Mig21) return;
        foreach (UnitPart part in __instance.GetComponentsInChildren<UnitPart>(true))
        {
            if (!TryCentre(__instance, part, out Vector3 centre)) continue;
            Transform mark = new GameObject("weight").transform;
            mark.SetParent(part.transform, false);
            mark.position = __instance.transform.TransformPoint(centre);
            Mark(part) = mark;
        }
    }

    /// <summary>Where the game puts a part's weight far from the camera, seen from the aircraft.</summary>
    internal static Vector3 FarCentre(Aircraft aircraft, string key, UnitPart part)
    {
        if (key == Mig21 && TryCentre(aircraft, part, out Vector3 centre)) return centre;
        return aircraft.transform.InverseTransformPoint((part.CenterOfMass != null ? part.CenterOfMass : part.transform).position);
    }

    private static bool TryCentre(Aircraft aircraft, UnitPart part, out Vector3 centre)
    {
        centre = default;
        return Plugin.WeighPartsInPlace.Value
            && part.CenterOfMass == null
            && Mig21Centres.TryGetValue(part.gameObject == aircraft.gameObject ? Mig21Body : part.name, out centre)
            && aircraft.transform.InverseTransformPoint(part.transform.position).magnitude < Misplaced;
    }
}
