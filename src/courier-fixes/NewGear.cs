using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace CourierFixes;

/// <summary>
/// Puts our own landing gear on the Courier and Bastion in place of the mod's twelve single legs: two six-wheel bogies a
/// side and a new nose gear. Only the looks change. The mod's thirteen contacts still carry the aircraft, and the new
/// parts follow their springs, wheels and steering.
/// </summary>
internal static class NewGear
{
    private const string Mod = "Japensou.NuclearOption.Superheavy.";

    internal delegate bool Reader(Aircraft aircraft, string axle, out float press, out float spin, out float steer);

    internal static Reader Read;
    internal static Func<Aircraft, float> Extension;
    internal static FieldInfo Axles, Key, Leg, Contact;
    internal static Type Visuals;
    private static ManualLogSource log;

    /// <summary>Returns what went wrong, or null. Without the Courier mod there is nothing to do.</summary>
    internal static string Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Type visuals = Visuals = AccessTools.TypeByName(Mod + "SuperheavyGroundVisuals");
        if (visuals == null) return null;
        Type physics = visuals.Assembly.GetType(Mod + "SuperheavyGearPhysics"), axle = visuals.GetNestedType("AxleVisual", BindingFlags.NonPublic);
        if (physics == null || axle == null) return "the Courier mod is built differently";
        string problem = LiveryPaint.Find();
        if (problem != null) return problem;
        MethodInfo read = AccessTools.DeclaredMethod(physics, "TryRead"), extension = AccessTools.DeclaredMethod(physics, "Extension"),
            attach = AccessTools.DeclaredMethod(visuals, "Attach");
        Axles = AccessTools.DeclaredField(visuals, "axles");
        Key = AccessTools.DeclaredField(axle, "Key");
        Leg = AccessTools.DeclaredField(axle, "LegFrame");
        Contact = AccessTools.DeclaredField(axle, "Contact");
        if (new object[] { read, extension, attach, Axles, Key, Leg, Contact }.Contains(null)) return "the Courier mod's landing gear has changed";
        Read = (Reader)Delegate.CreateDelegate(typeof(Reader), read);
        Extension = (Func<Aircraft, float>)Delegate.CreateDelegate(typeof(Func<Aircraft, float>), extension);
        LooksView.Hook(harmony, attach, typeof(NewGear), nameof(AfterAttach), nameof(AfterPhysics));
        harmony.Patch(LiveryPaint.Refresh, postfix: new HarmonyMethod(typeof(NewGear), nameof(AfterPaint)));
        PartModel.Prepare("gear.bin");
        return null;
    }

    private static void AfterAttach(Aircraft aircraft) => LooksView.Attach<GearView>(aircraft, "landing gear", log);

    private static void AfterPhysics(Aircraft __instance)
    {
        if (LooksView.OnlyShown(__instance)) AfterAttach(__instance);
    }

    private static void AfterPaint(MonoBehaviour __instance) => __instance.GetComponent<GearView>()?.Repaint();
}

/// <summary>The new gear of one aircraft.</summary>
[DefaultExecutionOrder(12500)]
internal sealed class GearView : LooksView
{
    /// <summary>Parts that move together, and the contacts they stand on, front to rear.</summary>
    private sealed class Group
    {
        internal string[] Axles;
        internal LandingGear[] Contacts;
        internal Transform[] Legs;
        internal Transform Root;
        internal Transform[] Parts;
        internal bool Nose;
        internal readonly bool[] Off = new bool[3];
        internal readonly float[] Spin = new float[3];
        internal readonly Quaternion[] Rest = new Quaternion[16];
        internal float Shown = -1f, Front, Middle, Rear;
        internal bool Gone, Hidden;

        /// <summary>The parts that go with the gear when it breaks off or folds away; the rest stays with the hull.</summary>
        internal IEnumerable<int> Moving => Enumerable.Range(0, Nose ? 8 : 14).Where(i => Nose || i != 3);

        /// <summary>False for a part that broke off, or went with a destroyed section.</summary>
        internal bool Holds(int part) => Parts[part] != null && Parts[part].parent == Root;

        internal int FirstWheel => Nose ? 2 : 4;
        internal int Wheels => Nose ? 4 : 6;

        /// <summary>Which contact a wheel follows. The model lists the rear pair first.</summary>
        internal int AxleOf(int wheel) => Nose ? 0 : 2 - wheel / 2;
    }

    private sealed class Leaves
    {
        internal Transform[] Parts;
        internal bool Outer;
        internal Transform Root;
    }

    private readonly List<Group> groups = new List<Group>();
    private readonly List<Leaves> doors = new List<Leaves>();
    private readonly List<(MeshRenderer renderer, Vector4 place)> painted = new List<(MeshRenderer, Vector4)>();
    private readonly List<Frame> frames = new List<Frame>(16);
    private readonly Dictionary<LandingGear, (Group group, int axle)> byContact = new Dictionary<LandingGear, (Group, int)>();
    private PartModel model;
    private GearPose pose;
    private Material skin;
    private float shown = -1f;

    protected override string Bind()
    {
        Transform[] all = AllParts();
        var legs = new Dictionary<string, (Transform leg, LandingGear contact)>();
        Component visuals = Owner.GetComponent(NewGear.Visuals);
        if (visuals != null)
        {
            foreach (object axle in (IEnumerable)NewGear.Axles.GetValue(visuals))
                legs[(string)NewGear.Key.GetValue(axle)] = ((Transform)NewGear.Leg.GetValue(axle), (LandingGear)NewGear.Contact.GetValue(axle));
        }
        else
        {
            // An aircraft that is only shown has the legs, but nothing that moves or breaks them.
            foreach (Transform leg in all)
                if (LegName(leg.name) is string key) legs[key] = (leg, null);
        }
        if (legs.Count != 13 || legs.Values.Any(leg => leg.leg == null || visuals != null && leg.contact == null)) throw new InvalidOperationException($"found {legs.Count} of 13 legs");

        Transform[] old = all.Where(t => t.name.StartsWith("SHGT_GearDoor_", StringComparison.Ordinal) && t.name.EndsWith("_Motion", StringComparison.Ordinal)
            || t.name.StartsWith("SHGT_GearActuator", StringComparison.Ordinal)).Concat(legs.Values.Select(leg => leg.leg)).ToArray();
        Transform door = old.FirstOrDefault(t => t.name == "SHGT_GearDoor_38_Motion");
        MeshRenderer doorSkin = old.Where(t => t.name.StartsWith("SHGT_GearDoor_", StringComparison.Ordinal)).SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true))
            .FirstOrDefault(r => r.name.StartsWith("SHGT_GearDoor_", StringComparison.Ordinal) && r.sharedMaterial != null);
        if (door == null || doorSkin == null) throw new InvalidOperationException("the mod's gear doors were not found");
        skin = doorSkin.sharedMaterial;
        model = PartModel.Get("gear.bin");
        pose = new GearPose(model.Layout);

        Transform nose = Hull("nose", legs["Nose"].leg.parent);
        AddGroup(nose, new[] { "Nose" }, legs, GearPose.NoseParts, true);
        var unders = new List<Transform>();
        foreach (int side in new[] { 1, -1 })
        {
            string name = side > 0 ? "Starboard_0" : "Port_0";
            Transform hull = Hull(name, legs[name + "1"].leg.parent);
            Transform under = Part(hull, "Underside", side);
            Place(under, new Frame { X = System.Numerics.Vector3.UnitX * side, Y = System.Numerics.Vector3.UnitY, Z = System.Numerics.Vector3.UnitZ });
            unders.Add(under);
            for (int bogie = 0; bogie < 2; bogie++)
            {
                float along = model.Layout[bogie == 0 ? "bogieFront" : "bogieRear"];
                Transform stand = Child(hull, "bogie", new Vector3(side * model.Layout["bogieX"], 0f, along));
                AddGroup(stand, Enumerable.Range(bogie * 3, 3).Select(i => name + i).ToArray(), legs, GearPose.BogieParts, false);
                Transform bay = Child(hull, "bay", new Vector3(0f, 0f, along));
                bay.localScale = new Vector3(side, 1f, 1f);
                foreach (bool outer in new[] { true, false })
                    doors.Add(new Leaves { Root = bay, Outer = outer, Parts = GearPose.DoorParts.Select(part => Part(bay, part, side, outer ? -1 : 1, along)).ToArray() });
            }
        }
        Follow(0f);
        foreach (Group group in groups) SetVersions(group.Root, group.Parts);
        foreach (Leaves leaves in doors) SetVersions(leaves.Root, leaves.Parts);
        foreach (Transform under in unders) SetVersions(under, new[] { under });

        Hide(old.SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).Distinct());
        foreach (LandingGear contact in byContact.Keys) contact.onGearBreak += OnBreak;
        Repaint();
        return $"two six-wheel bogies a side, {Made.Count} parts, {Hidden.Count} old ones hidden";
    }

    /// <summary>"Nose" for "SHGT_GearLeg_Nose_Motion", and null for anything but a leg.</summary>
    internal static string LegName(string part)
    {
        const string start = "SHGT_GearLeg_", end = "_Motion";
        return part.Length > start.Length + end.Length && part.StartsWith(start, StringComparison.Ordinal) && part.EndsWith(end, StringComparison.Ordinal)
            ? part.Substring(start.Length, part.Length - start.Length - end.Length) : null;
    }

    /// <summary>A holder on the hull section that carries the gear, so that it comes off with that section.</summary>
    private Transform Hull(string name, Transform section) => Holder("gear " + name, Owner.transform.position, section);

    private Transform Child(Transform parent, string name, Vector3 at)
    {
        Transform child = new GameObject("Courier Fixes " + name).transform;
        child.SetParent(parent, false);
        child.localPosition = at;
        return child;
    }

    private void AddGroup(Transform root, string[] axles, Dictionary<string, (Transform leg, LandingGear contact)> legs, string[] parts, bool nose)
    {
        var group = new Group
        {
            Root = root, Nose = nose, Axles = axles, Legs = axles.Select(a => legs[a].leg).ToArray(), Contacts = axles.Select(a => legs[a].contact).ToArray(),
            Parts = parts.Select((part, i) => Part(root, part, nose && i % 2 == 1 ? -1 : 1)).ToArray(),
        };
        for (int i = 0; i < axles.Length; i++)
            if (group.Contacts[i] != null) byContact[group.Contacts[i]] = (group, i);
        groups.Add(group);
    }

    /// <summary>One part with its versions for near and far as children.</summary>
    private Transform Part(Transform parent, string name, int side, int reach = 0, float along = 0f)
    {
        Transform part = Child(parent, name, Vector3.zero);
        for (int version = 0; model.Meshes.TryGetValue(name + "." + version, out Mesh mesh); version++)
        {
            MeshRenderer renderer = Shape(part, model, name + "." + version, skin);
            if (name.StartsWith("Ram", StringComparison.Ordinal) || name.StartsWith("Trim", StringComparison.Ordinal)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (mesh.subMeshCount == 2) painted.Add((renderer, SkinPlace.Of(name, side, reach, along, model.Layout)));
        }
        return part;
    }

    /// <summary>Near, middle and far versions for a group, by its height on the screen. What covers a hole in the hull never disappears.</summary>
    private static void SetVersions(Transform root, Transform[] parts)
    {
        bool cover = parts.Any(Covers);
        var versions = new List<Renderer>[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        foreach (Transform part in parts)
        {
            int count = part.childCount;
            for (int i = 0; i < 3; i++)
                if (i < count || Covers(part)) versions[i].Add(part.GetChild(Mathf.Min(i, count - 1)).GetComponent<Renderer>());
        }
        var holder = new GameObject("Courier Fixes versions");
        holder.transform.SetParent(root, false);
        LODGroup group = holder.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(.12f, versions[0].ToArray()), new LOD(.035f, versions[1].ToArray()), new LOD(cover ? 0f : .004f, versions[2].ToArray()) });
        group.RecalculateBounds();
    }

    private static bool Covers(Transform part) =>
        part.name.EndsWith("Underside", StringComparison.Ordinal) || part.name.IndexOf("Door", StringComparison.Ordinal) >= 0;

    private void LateUpdate()
    {
        if (Owner != null) Follow(Time.deltaTime);
    }

    private void Follow(float seconds)
    {
        float p = 1f - NewGear.Extension(Owner);
        foreach (Group group in groups)
        {
            if (group.Gone || group.Root == null) continue;
            bool away = p >= 1f;
            if (away != group.Hidden)
            {
                group.Hidden = away;
                foreach (int i in group.Moving)
                    if (group.Holds(i)) group.Parts[i].gameObject.SetActive(!away);
            }
            if (away && !group.Nose) continue;
            float front = 0f, middle = 0f, rear = 0f, steer = 0f;
            for (int i = 0; i < group.Axles.Length; i++)
            {
                if (group.Off[i] || !NewGear.Read(Owner, group.Axles[i], out float press, out float spin, out float turn)) continue;
                group.Spin[i] = Mathf.Repeat(group.Spin[i] + spin * Mathf.Rad2Deg * seconds, 360f);
                if (i == 0) { front = press; steer = turn; }
                else if (i == 1) middle = press;
                else rear = press;
            }
            if (group.Nose) middle = steer;
            if (p != group.Shown || front != group.Front || middle != group.Middle || rear != group.Rear)
            {
                group.Shown = p; group.Front = front; group.Middle = middle; group.Rear = rear;
                if (group.Nose) pose.Nose(p, front, steer, frames);
                else pose.Bogie(p, front, middle, rear, frames);
                for (int i = 0; i < group.Parts.Length; i++)
                {
                    if (!group.Holds(i)) continue;
                    Place(group.Parts[i], frames[i]);
                    group.Rest[i] = group.Parts[i].localRotation;
                }
            }
            for (int w = 0; w < group.Wheels; w++)
            {
                int axle = group.AxleOf(w), i = group.FirstWheel + w;
                if (group.Holds(i)) group.Parts[i].localRotation = group.Rest[i] * Quaternion.AngleAxis(w % 2 == 0 ? group.Spin[axle] : -group.Spin[axle], Vector3.right);
            }
        }
        if (p == shown) return;
        shown = p;
        foreach (Leaves leaves in doors)
        {
            if (leaves.Root == null) continue;
            pose.Doors(p, leaves.Outer, frames);
            for (int i = 0; i < leaves.Parts.Length; i++) Place(leaves.Parts[i], frames[i]);
        }
    }

    /// <summary>From the modelling program's axes (z up) to Unity's (y up). A mirrored frame gets a negative width.</summary>
    private static void Place(Transform part, in Frame frame)
    {
        Vector3 right = Turned(frame.X), up = Turned(frame.Z), forward = Turned(frame.Y);
        part.localPosition = Turned(frame.O);
        part.localRotation = Quaternion.LookRotation(forward, up);
        float mirror = Vector3.Dot(Vector3.Cross(up, forward), right) < 0f ? -1f : 1f;
        part.localScale = new Vector3(mirror * right.magnitude, up.magnitude, forward.magnitude);
    }

    private static Vector3 Turned(System.Numerics.Vector3 v) => new Vector3(v.X, v.Z, v.Y);

    /// <summary>The mod has just handed the broken leg to physics; its wheels go with it. A bogie that lost two axles, or its middle one, goes whole.</summary>
    private void OnBreak(LandingGear contact)
    {
        contact.onGearBreak -= OnBreak;
        if (!byContact.TryGetValue(contact, out (Group group, int axle) hit) || hit.group.Gone) return;
        Group group = hit.group;
        group.Off[hit.axle] = true;
        Transform leg = group.Legs[hit.axle];
        if (group.Hidden || leg == null || group.Root == null) return;
        if (group.Nose || hit.axle == 1 || group.Off.Count(off => off) > 1)
        {
            group.Gone = true;
            foreach (int i in group.Moving)
                if (group.Holds(i)) group.Parts[i].SetParent(leg, true);
            return;
        }
        for (int w = 0; w < group.Wheels; w++)
            if (group.AxleOf(w) == hit.axle && group.Holds(group.FirstWheel + w)) group.Parts[group.FirstWheel + w].SetParent(leg, true);
    }

    /// <summary>Puts the aircraft's livery on the skin of the pods and doors.</summary>
    internal void Repaint()
    {
        if (!(LiveryPaint.On(Owner, out bool plain) is LiveryPaint paint)) return;
        foreach ((MeshRenderer renderer, Vector4 place) in painted) paint.Put(renderer, plain ? SkinPlace.Plain : place, SkinPlace.Detail);
    }

    protected override void Undo()
    {
        OnDestroy();
        base.Undo();
    }

    private void OnDestroy()
    {
        foreach (LandingGear contact in byContact.Keys)
            if (contact != null) contact.onGearBreak -= OnBreak;
    }
}

/// <summary>
/// Where the new skin lies on the mod's livery sheets, as scale (x, y) and offset (z, w) for the packed places in the
/// model: metres along the aircraft as (y + 32) / 64, metres across as x / 16. The sheets unroll the hull from the side, port and starboard apart;
/// the numbers were measured on the mod's own meshes.
/// </summary>
internal static class SkinPlace
{
    internal static readonly Vector4 Plain = new Vector4(0f, 0f, .226f, .086f);
    /// <summary>The panels of SkinDetail at their true size, for the pods.</summary>
    internal static readonly Vector4 Detail = new Vector4(136f / SkinDetail.Tile, 136f * 1.5f / SkinDetail.Tile, 0f, 0f);
    private const float Along = -.00727f, AlongStart = .25f;

    internal static Vector4 Of(string part, int side, int reach, float along, IReadOnlyDictionary<string, float> layout)
    {
        bool nose = part.StartsWith("NoseDoor", StringComparison.Ordinal);
        float across = (nose ? .01217f : .0051f) * -side, start = nose ? (side > 0 ? .98169f : .64819f) : (side > 0 ? .9535f : .6764f);
        float turn = 1f;
        if (part.StartsWith("DoorUpper", StringComparison.Ordinal) || part.StartsWith("DoorLower", StringComparison.Ordinal))
        {
            // A leaf is modelled from its hinge inwards, so its zero is at the hinge, or at the fold for the lower one.
            bool outer = reach < 0;
            float zero = layout[outer ? "doorOuter" : "doorInner"] + (part == "DoorLower" ? layout["doorUpper"] : 0f) * reach;
            start += across * (zero + 1.196f * (layout["doorZ"] - 3.17f));
            across *= reach;
            turn = reach;
        }
        return new Vector4(64f * Along * turn, 16f * across, AlongStart + Along * (along - 32f * turn), start);
    }
}
