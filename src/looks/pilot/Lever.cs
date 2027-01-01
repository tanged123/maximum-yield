using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Looks.Pilot;

/// <summary>A stick, yoke or throttle that is drawn in a cockpit, found by its name.</summary>
internal sealed class Lever
{
    private static readonly Regex sticks = new Regex("stick|yoke|cyclic|control column", RegexOptions.IgnoreCase), throttles = new Regex("throttle|collective|power_?lever", RegexOptions.IgnoreCase),
        others = new Regex("base|slot|gate|quadrant|mount|(?<!control )column|_col_|placard|label|cuff|housing|panel|track|gauge|bar|glass", RegexOptions.IgnoreCase);

    /// <summary>From the wrist to the middle of a closed hand, along the fingers and into the palm. The mod's own numbers.</summary>
    private static readonly Vector3 palm = new Vector3(0f, .085f, .02f);

    /// <summary>Where the pilot can have a control, as seen from the eye: far to the sides, down, and ahead, in metres.</summary>
    private const float Sideways = .65f, Highest = -.2f, Lowest = -.95f, Behind = -.05f, Ahead = .85f;

    /// <summary>Wider than this is a yoke, which is held at its ends.</summary>
    private const float Wide = .28f;

    /// <summary>From front to back: a stick that leans, and a lever that lies, in metres.</summary>
    private const float Leaning = .15f, Lying = .3f;

    /// <summary>The height of a grip, in metres.</summary>
    private const float Tall = .1f;

    /// <summary>Larger is no control but a whole piece of cockpit, smaller is one that a mod has shrunk away, in metres.</summary>
    private const float Largest = 1f, Smallest = .03f;

    private readonly MeshFilter shape;
    private readonly bool stick;

    private Lever(MeshFilter shape, bool stick)
    {
        this.shape = shape;
        this.stick = stick;
    }

    internal string Name => shape.name;

    /// <summary>Whether anything of this control is drawn at the moment.</summary>
    internal static bool Seen(Transform lever) => lever != null && lever.GetComponentsInChildren<MeshFilter>(true).Any(Drawn);

    private static bool Drawn(MeshFilter shape) => shape != null && shape.sharedMesh != null && shape.gameObject.activeInHierarchy &&
        shape.TryGetComponent(out MeshRenderer renderer) && renderer.enabled && !renderer.forceRenderingOff;

    /// <summary>True for the name of a stick, false for that of a throttle (which some mods call "throttle stick"), null for anything else.</summary>
    private static bool? Holds(string name) => throttles.IsMatch(name) ? false : sticks.IsMatch(name) ? true : (bool?)null;

    /// <summary>The control for this eye, or null. A stick stands before its pilot or beside them; of two, the nearer one counts.</summary>
    internal static Lever Near(Transform cockpit, Vector3 eye, bool stick)
    {
        Lever best = null;
        float nearest = float.MaxValue;
        foreach (MeshFilter shape in cockpit.GetComponentsInChildren<MeshFilter>(true))
        {
            string name = shape.name, above = shape.transform.parent == null ? "" : shape.transform.parent.name;
            if (!Drawn(shape) || (Holds(name) ?? Holds(above)) != stick || others.IsMatch(Holds(name) == null ? above : name)) continue;
            var lever = new Lever(shape, stick);
            Bounds box = lever.Box(cockpit);
            Vector3 size = box.size;
            if (size.y > Largest || size.z > Largest || size.magnitude < Smallest) continue;
            Vector3 at = Quaternion.Inverse(cockpit.rotation) * (cockpit.TransformPoint(lever.Grip(cockpit, box)) - eye);
            if (Mathf.Abs(at.x) > Sideways || at.y > Highest || at.y < Lowest || at.z < Behind || at.z > Ahead || at.magnitude >= nearest) continue;
            nearest = at.magnitude;
            best = lever;
        }
        return best;
    }

    internal bool IsYoke(Transform cockpit) => stick && Box(cockpit).size.x > Wide;

    internal Vector3 Middle(Transform cockpit) => cockpit.TransformPoint(Box(cockpit).center);

    /// <summary>
    /// Its grip, in the cockpit's axes: a hand's width below its top, in the middle of what is up there. A helicopter's collective lies
    /// along the seat and is held at its front end. Not every mod lets others read its shapes: then a long stick counts as leaning
    /// towards its pilot.
    /// </summary>
    private Vector3 Grip(Transform cockpit, Bounds box)
    {
        var grip = new Vector3(box.center.x, Mathf.Max(Mathf.Lerp(box.min.y, box.max.y, .9f), box.max.y - .06f), box.center.z);
        if (!stick && box.size.z > Lying) grip.z = box.max.z - .06f;
        else if (shape.sharedMesh.isReadable)
        {
            Vector3[] top = shape.sharedMesh.vertices.Select(corner => cockpit.InverseTransformPoint(shape.transform.TransformPoint(corner))).Where(corner => corner.y > box.max.y - Tall).ToArray();
            if (top.Length == 0) return grip;
            grip.x = (top.Min(corner => corner.x) + top.Max(corner => corner.x)) / 2f;
            grip.z = (top.Min(corner => corner.z) + top.Max(corner => corner.z)) / 2f;
        }
        else if (stick && box.size.y > .3f && box.size.z > Leaning) grip.z = box.min.z + .06f;
        return grip;
    }

    /// <summary>Its size along the cockpit's own axes. Mods draw their parts about all kinds of axes.</summary>
    private Bounds Box(Transform cockpit)
    {
        Bounds own = shape.sharedMesh.bounds;
        var box = new Bounds(Corner(0), Vector3.zero);
        for (int i = 1; i < 8; i++) box.Encapsulate(Corner(i));
        return box;

        Vector3 Corner(int i) => cockpit.InverseTransformPoint(shape.transform.TransformPoint(own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
    }

    /// <summary>Where the wrist goes and how the hand turns, both seen from the control, so that the hand follows it.</summary>
    internal (Transform on, Vector3 at, Quaternion turned) Hold(Transform cockpit, Transform shoulder, bool right)
    {
        Bounds box = Box(cockpit);
        bool yoke = IsYoke(cockpit);
        float side = right ? 1f : -1f;
        Vector3 held = cockpit.TransformPoint(yoke ? new Vector3(box.center.x + side * (box.extents.x - .02f), box.center.y, box.center.z) : Grip(cockpit, box));
        Quaternion turned;
        if (stick) turned = Quaternion.LookRotation(cockpit.right * -side, cockpit.forward);
        else
        {
            Vector3 reach = (held - shoulder.position).normalized, up = Vector3.ProjectOnPlane(cockpit.up, reach).normalized;
            turned = Quaternion.LookRotation(right ? Vector3.Cross(reach, up) : Vector3.Cross(up, reach), reach);
        }
        Transform on = shape.transform;
        return (on, on.InverseTransformPoint(held - turned * palm), Quaternion.Inverse(on.rotation) * turned);
    }
}
