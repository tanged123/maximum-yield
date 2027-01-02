using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The Su-57M and the B-1R, which our plugin Plane Variants makes from two of Macmillan's aircraft: flat nozzles in place of the round ones, for
/// the B-1R also new engine housings, a flat tail with two canted fins and a sharp edge along the body, and a dark paint for both. His mods paint
/// their aircraft themselves, so ours goes on right after his, on the same surfaces.
/// </summary>
internal sealed class FlatNozzleLook : Look
{
    internal const string FelonId = "local.su57.felon";
    private const string Paint = "dark.bin", Picture = "sheet.bin", Bumps = "bumps.bin", Moving = "moving.bin", HitPoints = "_HitPoints";

    /// <summary>A joint that we add for shapes that turn. The place and the axes are the aircraft's, in metres.</summary>
    private readonly struct Joint
    {
        internal readonly string Name, Carrier, Follows;
        internal readonly Vector3 Place, Up, Axis;
        internal readonly bool Pitch;

        /// <param name="carrier">The mod's shape that it hangs on.</param>
        /// <param name="follows">It turns like the joint that carries this shape of the mod.</param>
        /// <param name="up">Where its own up points.</param>
        /// <param name="axis">What the mod turns its joint around.</param>
        /// <param name="pitch">Ours turns around its right instead of its up.</param>
        internal Joint(string name, string carrier, string follows, Vector3 place, Vector3 up, Vector3 axis, bool pitch) => (Name, Carrier, Follows, Place, Up, Axis, Pitch) = (name, carrier, follows, place, up, axis, pitch);
    }

    /// <summary>By the aircraft's key.</summary>
    private static readonly Dictionary<string, FlatNozzleLook> all = new Dictionary<string, FlatNozzleLook>();

    private readonly string key, shop;
    private readonly Part paint, body;

    /// <summary>The start of the names of the mod's shapes that ours replace, and the one whose material ours are like.</summary>
    private string[] replaced;
    private string like;
    private Joint[] joints;
    private Dictionary<string, (Color Colour, float Smooth)> metals;

    /// <summary>The sheets that go with the paint, if they aren't the ones that the mod has on.</summary>
    private string relief, gloss;

    /// <summary>The file with the hull's new shape, if it has one, and how far the tailplane moves with it: outwards, up and ahead.</summary>
    private string hull;
    private Vector3 tailplane;

    private FieldInfo owner, surfaces;
    private Extras still, moving;
    private ReshapedHull reshaped;
    private Material coat;
    private bool said;

    private FlatNozzleLook(string name, string folder, string mod, string key, string shop, string about)
    {
        Name = name;
        Folder = folder;
        Mod = mod;
        this.key = key;
        this.shop = shop;
        Switches = new[] { new Switch(Switch.Aircraft, name, about) };
        paint = new Part(this, "paint");
        body = new Part(this, "shape");
    }

    internal static FlatNozzleLook Felon() => new FlatNozzleLook("Su-57M Felon", "su57m", FelonId, "MY_Su57M", "Su57.Su57Liveries", "Flat nozzles whose flaps turn up and down with the thrust, and a dark grey paint.")
    {
        replaced = new[] { "nozzle_" },
        like = "engine_L",
        joints = new[] { Flap('L', -1f, 1f), Flap('L', -1f, -1f), Flap('R', 1f, 1f), Flap('R', 1f, -1f) },
        metals = new Dictionary<string, (Color, float)> { ["hot"] = (new Color(.20f, .19f, .18f), .35f), ["inside"] = (new Color(.07f, .065f, .06f), .2f) },
    };

    /// <summary>A flap of a nozzle, as in model/su57m.py.</summary>
    private static Joint Flap(char letter, float side, float up) =>
        new Joint($"Nozzle flap {letter} {(up > 0f ? "upper" : "lower")}", "engine_" + letter, "nozzle_" + letter, new Vector3(side * 1.415f, -.11f + up * .305f, -6.62f), Vector3.up, Vector3.right, pitch: true);

    internal static FlatNozzleLook Lancer() => new FlatNozzleLook("B-1R Lancer", "b1r", Jets.JetLook.LancerId, "MY_B1R", "B1B.B1BLiveries", "A stealthier body: a sharp edge from nose to tail, angular engines with flat nozzles, two canted fins, and a dark grey paint.")
    {
        replaced = new[] { "nozzle_", "engines_", "intake_", "tail", "rudder_", "Slime_tail", "Slime_rudder_" },
        like = "tail",
        joints = new[] { Rudder('L', -1f), Rudder('R', 1f) },
        metals = new Dictionary<string, (Color, float)>
        {
            ["hot"] = (new Color(.27f, .255f, .24f), .35f), ["inside"] = (new Color(.06f, .055f, .05f), .2f), ["seal"] = (new Color(.13f, .125f, .12f), .3f),
        },
        relief = "relief.bin",
        gloss = "../b1b/b1b_gloss.bin",
        hull = "hull.bin",
        tailplane = new Vector3(1.25f, -2.56f, 0f),
    };

    /// <summary>A rudder on its hinge line, which model/b1r.py prints. The B-1B's only rudder turns around a line that leans back.</summary>
    private static Joint Rudder(char letter, float side)
    {
        Vector3 foot = new Vector3(side * 1.296f, 1.506f, -17.51f), tip = new Vector3(side * 2.843f, 3.888f, -18.606f);
        return new Joint("Rudder " + letter, "tail", "rudder_R", foot, tip - foot, new Vector3(0f, .848f, -.53f), pitch: false);
    }

    internal override string Name { get; }
    internal override string Folder { get; }
    internal override string Mod { get; }
    internal override IReadOnlyList<Switch> Switches { get; }

    private string Shapes => Folder + ".bin";

    internal override IEnumerable<string> Files => new[] { Paint, Picture, Bumps, Shapes, Moving, hull, relief, gloss }.Where(file => file != null);

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Type liveries = Find.Type(mod, shop);
        owner = Find.Field(liveries, "aircraft");
        surfaces = Find.Field(liveries, "paintedSurfaces");
        var sheet = new ShapeSheet(Name, At(Picture), At(Bumps), .25f, .36f, body.Stop);
        still = new Extras(At(Shapes), Name, metals, Extras.On.Shapes, sheet);
        moving = new Extras(At(Moving), Name, metals, Extras.On.Joints, sheet);
        if (hull != null) reshaped = new ReshapedHull(At(hull));
        harmony.Patch(Find.Method(liveries, "Apply", new[] { typeof(int) }), postfix: Find.Own(typeof(FlatNozzleLook), nameof(AfterApply)));
        if (all.Count == 0) Plugin.Shared.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(FlatNozzleLook), nameof(AfterAwake)));
        all.Add(key, this);
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(key) == null ? base.Steps() : still.Steps().Concat(moving.Steps()).Concat(reshaped?.Steps() ?? Enumerable.Empty<bool>());

    private static FlatNozzleLook Of(Aircraft aircraft) => aircraft != null && aircraft.definition != null && all.TryGetValue(aircraft.definition.jsonKey, out FlatNozzleLook look) ? look : null;

    private static void AfterAwake(Aircraft __instance)
    {
        FlatNozzleLook look = Of(__instance);
        look?.body.Do(() => look.Attach(__instance));
    }

    /// <summary>All of it or nothing, because the new shapes only fit each other.</summary>
    private void Attach(Aircraft aircraft)
    {
        still.Finish();
        moving.Finish();
        Renderer[] his = aircraft.GetComponentsInChildren<Renderer>(true), old = his.Where(one => replaced.Any(start => one.name.StartsWith(start, StringComparison.Ordinal))).ToArray();
        ILookup<string, Renderer> named = his.ToLookup(one => one.name);
        string missing = replaced.FirstOrDefault(start => !old.Any(one => one.name.StartsWith(start, StringComparison.Ordinal))) ??
            joints.SelectMany(joint => new[] { joint.Carrier, joint.Follows }).Append(like).FirstOrDefault(name => !named.Contains(name));
        (MeshFilter Filter, Mesh Ours)[] bent = null;
        if (missing == null && reshaped != null) bent = reshaped.Find(aircraft, out missing);
        missing ??= still.Attach(aircraft, named[like].First(), new List<Renderer>());
        if (missing == null)
        {
            foreach (Joint joint in joints) Add(joint, aircraft.transform, named);
            missing = moving.Attach(aircraft, named[like].First(), new List<Renderer>());
        }
        if (missing == null)
        {
            foreach (Renderer one in old) one.forceRenderingOff = true; // the game switches them on and off itself
            if (bent != null)
                foreach ((MeshFilter filter, Mesh ours) in bent) filter.sharedMesh = ours;
            if (tailplane != Vector3.zero)
                foreach (Renderer one in named["elevator_L"].Concat(named["elevator_R"])) Move(one.transform.parent, aircraft.transform, one.name == "elevator_L" ? -1f : 1f);
        }
        if (!said) Say(missing != null ? $"shape: the mod lacks {missing}, so it looks like the one it was made from" : $"shape: {old.Length} pieces replaced, {bent?.Length ?? 0} bent");
        said = true;
    }

    private static void Add(Joint joint, Transform root, ILookup<string, Renderer> named)
    {
        Transform ours = new GameObject(joint.Name).transform;
        ours.SetParent(root, false);
        ours.localPosition = joint.Place;
        ours.localRotation = Quaternion.LookRotation(Vector3.forward - Vector3.Dot(Vector3.forward, joint.Up.normalized) * joint.Up.normalized, joint.Up);
        ours.SetParent(named[joint.Carrier].First().transform, true);
        Transform his = named[joint.Follows].First().transform.parent;
        // The axis as his joint has it, before anything turned.
        Vector3 axis = (Quaternion.Inverse(his.rotation) * (root.rotation * joint.Axis)).normalized;
        ours.gameObject.AddComponent<TurnsLike>().Follow(his, axis, joint.Pitch ? Vector3.right : Vector3.up);
    }

    /// <summary>The joint of half the tailplane, with all that hangs on it.</summary>
    private void Move(Transform joint, Transform root, float side) =>
        joint.position = root.TransformPoint(root.InverseTransformPoint(joint.position) + new Vector3(side * tailplane.x, tailplane.y, tailplane.z));

    /// <summary>His paint is on. It is the same component on his own aircraft, which keep theirs.</summary>
    private static void AfterApply(Component __instance)
    {
        foreach (FlatNozzleLook look in all.Values)
        {
            if (look.owner.DeclaringType != __instance.GetType() || Of((Aircraft)look.owner.GetValue(__instance)) != look) continue;
            look.paint.Do(() => look.Repaint(__instance));
            return;
        }
    }

    private void Repaint(Component wearer)
    {
        var needed = new List<Pictures.Source> { new Pictures.Source(At(Paint), linear: false) };
        if (relief != null) needed.Add(new Pictures.Source(At(relief), linear: true));
        if (gloss != null) needed.Add(new Pictures.Source(At(gloss), linear: true));
        Pictures.Want(wearer, needed.ToArray(), () =>
        {
            if (wearer == null || surfaces.GetValue(wearer) is not Renderer[] painted) return;
            foreach (Renderer surface in painted)
                if (surface != null && surface.sharedMaterial != null) Wear(surface);
        }, paint.Stop);
    }

    private void Wear(Renderer surface)
    {
        Material his = surface.sharedMaterial;
        if (coat == null)
        {
            coat = new Material(his) { name = "Looks " + Name };
            Set(At(Paint), "_Basecolor", "_Livery", "_BaseMap");
            if (relief != null) Set(At(relief), "_Normal", "_BumpMap");
            if (gloss != null) Set(At(gloss), "_Metallic", "_MetallicGlossMap");
            if (coat.HasProperty(HitPoints)) coat.SetFloat(HitPoints, 100f);
            Say("paint: on");
        }
        // A part that was hit shows it by a number in a material of its own.
        float left = his.HasProperty(HitPoints) ? his.GetFloat(HitPoints) : 100f;
        surface.sharedMaterial = coat;
        if (left < 99.9f && coat.HasProperty(HitPoints)) surface.material.SetFloat(HitPoints, left);
    }

    private void Set(string file, params string[] names)
    {
        Texture2D picture = Pictures.Get(file);
        foreach (string name in names)
            if (coat.HasTexture(name)) coat.SetTexture(name, picture);
    }
}

/// <summary>Turns a joint of ours by the angle that one of the mod's has.</summary>
internal sealed class TurnsLike : MonoBehaviour
{
    private Transform his;
    private Quaternion hisRest, rest;
    private Vector3 hisAxis, axis;
    private float angle;

    /// <param name="hisAxis">What the mod turns its joint around, as the joint sees it.</param>
    /// <param name="axis">What ours turns around, as ours sees it.</param>
    internal void Follow(Transform his, Vector3 hisAxis, Vector3 axis)
    {
        (this.his, this.hisAxis, this.axis) = (his, hisAxis, axis);
        hisRest = his.localRotation;
        rest = transform.localRotation;
    }

    private void LateUpdate()
    {
        if (his == null) return;
        Quaternion turned = Quaternion.Inverse(hisRest) * his.localRotation;
        float now = Mathf.DeltaAngle(0f, 2f * Mathf.Rad2Deg * Mathf.Atan2(turned.x * hisAxis.x + turned.y * hisAxis.y + turned.z * hisAxis.z, turned.w));
        if (Mathf.Abs(now - angle) < .02f) return;
        angle = now;
        transform.localRotation = rest * Quaternion.AngleAxis(angle, axis);
    }
}
