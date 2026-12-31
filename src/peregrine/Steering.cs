using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// Which parts of the wings are seen to steer. The Huntsman turns its whole wing tips. Here the tips stand still, and the elevons behind
/// and two flaps on each leading edge move instead. How it flies stays the same: the tips' lift still turns with the controls, only
/// nothing drawn hangs on it any more, and the leading edge flaps have no lift of their own.
/// </summary>
internal static class Steering
{
    // Degrees at full stick, leading edge down when pulling, and the same way round on the wing that rises.
    private const float FlapPitch = -12f, FlapRoll = 6f, FlapSpeed = 60f;

    // The innermost flap, "Inner", stays the Huntsman's. It is beside the wing's joint, and its slat schedule needs at least one.
    private static readonly string[] Flaps = { "Mid", "Outer" };

    private static readonly AccessTools.FieldRef<ControlSurface, GameObject> Turned = AccessTools.FieldRefAccess<ControlSurface, GameObject>("visibleMesh");
    private static readonly AccessTools.FieldRef<ControlSurface, UnitPart> Surface = AccessTools.FieldRefAccess<ControlSurface, UnitPart>("attachedSurface");

    internal static void Apply(Func<string, Transform> part)
    {
        foreach (string side in new[] { "R", "L" })
        {
            HoldTip(part("NX_Tiperon_" + side).GetComponent<ControlSurface>(), part("CS_Tiperon_" + side), part($"CS_Tiperon_{side}_liftNormal"));
            foreach (string flap in Flaps)
                AddFlap(part($"NX_Slat_{flap}_{side}"), part($"CS_Slat_{flap}_{side}"), side == "R" ? 1f : -1f);
        }
    }

    /// <summary>The controls turn a holder with nothing but the lift on it, in the place of the whole tip.</summary>
    private static void HoldTip(ControlSurface surface, Transform tip, Transform lift)
    {
        var holder = new GameObject(tip.name + " lift");
        holder.transform.SetParent(tip.parent, false);
        holder.transform.localPosition = tip.localPosition;
        holder.transform.localRotation = tip.localRotation;
        lift.SetParent(holder.transform, true);
        Turned(surface) = holder;
    }

    private static void AddFlap(Transform slat, Transform hinge, float right)
    {
        ControlSurface surface = slat.gameObject.AddComponent<ControlSurface>();
        Surface(surface) = slat.GetComponent<UnitPart>();
        Turned(surface) = hinge.gameObject;
        Set(surface, "pitchRange", FlapPitch);
        Set(surface, "rollRange", -FlapRoll * right);
        Set(surface, "servoSpeed", FlapSpeed);
    }

    private static void Set(ControlSurface surface, string field, float value)
    {
        FieldInfo found = AccessTools.Field(typeof(ControlSurface), field) ?? throw new MissingFieldException(nameof(ControlSurface), field);
        found.SetValue(surface, value);
    }
}
