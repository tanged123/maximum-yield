using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The world is centred on the camera, and an aircraft made of separate parts on breakable joints shakes undamaged joints
/// apart in level flight when it is simulated 60 km from it. The game turns other aircraft into one body at 22 km, but
/// takes a moment to do so, and never does it to the player's. This makes joints unbreakable beyond that distance and
/// puts their limits back once the camera returns. Joints that damage weakens or cuts stay that way.
/// </summary>
internal static class JointHold
{
    // Where the game itself stops simulating other aircraft in parts.
    internal const float FarM = 22000f;

    // Half a second of physics, for the parts to settle after the camera returns.
    private const int SettleSteps = 30;

    private static readonly AccessTools.FieldRef<AeroPart, PartJoint[]> PartJoints = AccessTools.FieldRefAccess<AeroPart, PartJoint[]>("joints");
    private static readonly Dictionary<Aircraft, HeldJoints> Held = new();

    internal static void AfterLocalSimStep(Aircraft __instance)
    {
        bool far = Plugin.HoldJointsWhenFar.Value && !__instance.simplePhysics && __instance.transform.position.sqrMagnitude > FarM * FarM;
        if (!Held.TryGetValue(__instance, out HeldJoints held))
        {
            if (!far)
                return;
            Forget();
            Held[__instance] = held = new HeldJoints();
        }

        held.NearSteps = far ? 0 : held.NearSteps + 1;
        if (!__instance.simplePhysics && held.NearSteps < SettleSteps)
        {
            foreach (UnitPart part in __instance.partLookup)
                if (part is AeroPart aeroPart && !part.IsDetached())
                    held.Hold(PartJoints(aeroPart));
            return;
        }

        held.Release();
        Held.Remove(__instance);
        if (held.WorstRatio >= 1f || GameManager.IsLocalAircraft(__instance))
            Plugin.Log.LogInfo($"Joints of {__instance.definition.unitName} #{__instance.GetInstanceID()} breakable again. Highest load far from the camera: {held.Worst ?? "none"}.");
    }

    /// <summary>Whether the limits of this aircraft's joints are changed for now.</summary>
    internal static bool IsHeld(Aircraft aircraft) => aircraft != null && Held.ContainsKey(aircraft);

    /// <summary>Damage, however slight, gives a part's joints finite limits again, and they could break in the same step.</summary>
    internal static void AfterDamage(AeroPart __instance)
    {
        if (Held.Count > 0 && __instance.parentUnit is Aircraft aircraft && Held.TryGetValue(aircraft, out HeldJoints held))
            held.Hold(PartJoints(__instance));
    }

    /// <summary>Drops aircraft that were destroyed while held.</summary>
    private static void Forget()
    {
        var gone = new List<Aircraft>();
        foreach (Aircraft aircraft in Held.Keys)
            if (aircraft == null)
                gone.Add(aircraft);
        foreach (Aircraft aircraft in gone)
            Held.Remove(aircraft);
    }
}

/// <summary>The joints of one aircraft that cannot break for now, with the limits to give back.</summary>
internal sealed class HeldJoints
{
    private readonly Dictionary<Joint, (float force, float torque)> limits = new();

    internal int NearSteps;
    internal float WorstRatio;
    internal string Worst;

    internal void Hold(PartJoint[] joints)
    {
        foreach (PartJoint partJoint in joints)
        {
            Joint joint = partJoint.joint;
            if (joint == null)
                continue;
            float force = joint.breakForce, torque = joint.breakTorque;
            if (force == 0f || torque == 0f) // The game cuts a joint this way.
            {
                limits.Remove(joint);
                continue;
            }
            if (!float.IsInfinity(force)) // New, or rewritten by damage.
            {
                limits[joint] = (force, torque);
                joint.breakForce = joint.breakTorque = float.PositiveInfinity;
            }
            if (limits.TryGetValue(joint, out (float force, float torque) limit))
                NoteLoad(joint, limit.force);
        }
    }

    internal void Release()
    {
        foreach (KeyValuePair<Joint, (float force, float torque)> entry in limits)
        {
            // Skip destroyed joints, and those the game has given new limits since.
            if (entry.Key == null || !float.IsInfinity(entry.Key.breakForce))
                continue;
            entry.Key.breakForce = entry.Value.force;
            entry.Key.breakTorque = entry.Value.torque;
        }
        limits.Clear();
    }

    private void NoteLoad(Joint joint, float limit)
    {
        float load = joint.currentForce.magnitude;
        if (load <= WorstRatio * limit)
            return;
        WorstRatio = load / limit;
        Worst = $"{joint.name} {load / 1000f:F0} kN of {limit / 1000f:F0} kN";
    }
}
