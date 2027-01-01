using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Pilot;

/// <summary>Works on that mod's body, whose classes are closed to other plugins. There is one body at a time: that of the local pilot.</summary>
internal sealed class Body
{
    /// <summary>From the eye to the head's joint in the game's own aircraft, for a pilot whose chest is <see cref="Neck"/> below the head.</summary>
    private static readonly Vector3 headAt = new Vector3(0f, -.1f, -.04f);
    private const float Neck = .442f;

    /// <summary>A head this close to its place is left where the aircraft has it, in metres.</summary>
    private const float Near = .06f;

    /// <summary>A hand this far from its control didn't reach it, in metres.</summary>
    private const float Missed = .04f;

    /// <summary>How much farther away a control gets when it moves, in metres.</summary>
    private const float Travel = .05f;

    private const int Looks = 6;

    private readonly Action<string> say;
    private readonly FieldInfo aircraftOf, rigOf, rootOf, stickOf, throttleOf;
    private readonly MethodInfo bone, attach, fit, copyPose, solve, stickError, throttleError, stickOnRight;

    private object rig;
    private Aircraft aircraft;
    private Lever stick, throttle;
    private int looks;
    private Transform eye;

    internal Body(Type pilot, Type rigs, Action<string> say)
    {
        this.say = say;
        aircraftOf = Find.Field(pilot, "aircraft");
        rigOf = Find.Field(pilot, "rig");
        rootOf = Find.Field(rigs, "root");
        stickOf = Find.Field(rigs, "stick");
        throttleOf = Find.Field(rigs, "throttle");
        bone = Find.Method(rigs, "Bone");
        attach = Find.Method(rigs, "AttachControls");
        fit = Find.Method(rigs, "FitControlReach");
        copyPose = Find.Method(rigs, "CopySeatedPose");
        solve = Find.Method(rigs, "SolveArm");
        stickError = Find.Method(rigs, "get_StickGripError");
        throttleError = Find.Method(rigs, "get_ThrottleGripError");
        stickOnRight = Find.Method(rigs, "get_StickOnRight");
    }

    private Transform Bone(string name) => (Transform)bone.Invoke(rig, new object[] { name });

    private Transform Frame => aircraft.cockpit.transform;

    /// <summary>A new body was made. It has the pose of the aircraft's own pilot, who isn't always below the eye.</summary>
    internal void Sit(object pilot)
    {
        rig = rigOf.GetValue(pilot);
        aircraft = (Aircraft)aircraftOf.GetValue(pilot);
        eye = ((Unit)aircraft).cockpitViewPoint;
        stick = throttle = null;
        looks = 0;
        Align();
    }

    private void Align()
    {
        Transform head = Bone("head"), chest = Bone("chest");
        if (eye == null || head == null || chest == null) return;
        float size = Vector3.Distance(head.position, chest.position) / Neck;
        Vector3 off = eye.position + Frame.rotation * (headAt * size) - head.position;
        if (off.magnitude > Near) ((GameObject)rootOf.GetValue(rig)).transform.position += off;
    }

    /// <summary>The mod has looked through the game's lists. It does so once a second until both hands hold something.</summary>
    internal void TakeControls(object pilot)
    {
        if (rig == null || rig != rigOf.GetValue(pilot) || eye == null) return;
        Look();
        // Some mods leave the copied aircraft's own stick on the list and only hide it. A yoke it holds by its middle.
        if (!Lever.Seen(stickOf.GetValue(rig) as Transform) || stick != null && stick.IsYoke(Frame)) stickOf.SetValue(rig, null);
        if (!Lever.Seen(throttleOf.GetValue(rig) as Transform)) throttleOf.SetValue(rig, null);
        bool right = (bool)stickOnRight.Invoke(rig, null);
        bool took = Take(stick, right, true) | Take(throttle, !right, false);
        if (took) copyPose.Invoke(rig, null);
    }

    /// <summary>Gives a control to a hand that has none, and lets the arm be as long as the mod allows.</summary>
    private bool Take(Lever lever, bool rightHand, bool isStick)
    {
        if (lever == null || (isStick ? stickOf : throttleOf).GetValue(rig) as Transform != null) return false;
        Transform shoulder = Bone(rightHand ? "upperarm_R" : "upperarm_L");
        (Transform on, Vector3 at, Quaternion turned) = lever.Hold(Frame, shoulder, rightHand);
        attach.Invoke(rig, isStick ? new object[] { on, at, turned, null, Vector3.zero, Quaternion.identity } : new object[] { null, Vector3.zero, Quaternion.identity, on, at, turned });
        fit.Invoke(rig, new object[] { isStick, Vector3.Distance(shoulder.position, on.TransformPoint(at)) + Travel });
        return true;
    }

    /// <summary>Some mods finish their cockpit a moment later, so it looks a few times.</summary>
    private void Look()
    {
        if (looks >= Looks || stick != null && throttle != null) return;
        looks++;
        stick = Lever.Near(Frame, eye.position, true);
        throttle = Lever.Near(Frame, eye.position, false);
        if (looks == Looks || stick != null && throttle != null) say($"{aircraft.name}: stick {(stick == null ? "none" : stick.Name)}, throttle {(throttle == null ? "none" : throttle.Name)}");
    }

    /// <summary>In the left seat of a large aircraft the throttles are on the right, so the left hand steers.</summary>
    internal bool ThrottleOnRight(object pilot, Array listed, bool right)
    {
        if (rig == null || rig != rigOf.GetValue(pilot) || eye == null || listed != null && listed.Length > 0 && Lever.Seen(throttleOf.GetValue(rig) as Transform)) return right;
        Look();
        return throttle == null ? right : Vector3.Dot(throttle.Middle(Frame) - eye.position, Frame.right) > .1f;
    }

    internal void RestIdleHands(object posed)
    {
        if (posed != rig || aircraft == null || aircraft.cockpit == null) return;
        bool right = (bool)stickOnRight.Invoke(rig, null);
        if (Idle(stickError)) Rest(right);
        if (Idle(throttleError)) Rest(!right);
    }

    /// <summary>The mod says -1 for a hand without a control, and leaves the arm as it was when the control is too far away.</summary>
    private bool Idle(MethodInfo error)
    {
        float missing = (float)error.Invoke(rig, null);
        return missing < 0f || missing > Missed;
    }

    /// <summary>Lays a hand on the outer side of its own thigh, beside the card that the mod puts there.</summary>
    private void Rest(bool right)
    {
        string side = right ? "_R" : "_L";
        Transform hip = Bone("thigh" + side), knee = Bone("shin" + side), hand = Bone("hand" + side);
        if (hip == null || knee == null || hand == null) return;
        Vector3 along = (knee.position - hip.position).normalized, outward = Frame.right * (right ? 1f : -1f);
        Vector3 up = Vector3.Cross(along, Frame.right).normalized;
        if (Vector3.Dot(up, Frame.up) < 0f) up = -up;
        Vector3 wrist = Vector3.Lerp(hip.position, knee.position, .5f) + up * .1f + outward * .04f;
        solve.Invoke(null, new object[] { Bone("upperarm" + side), Bone("forearm" + side), hand, wrist, Quaternion.LookRotation(-up, along - outward * .15f) });
    }
}
