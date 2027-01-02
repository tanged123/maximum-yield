using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.F4j;

/// <summary>
/// What sets the F-4J apart from the F-4E, which our plugin Plane Variants makes it from: another <see cref="Nose"/> and the navy's paint. The
/// F-4E's mod builds its model in code, swaps its pieces when they are hit and paints it itself, so this steps in at those places.
/// </summary>
internal sealed class NavyPhantomLook : Look
{
    internal const string Key = "MY_F4J";
    private const string ModId = F4e.HotAirLook.ModId, Paint = "navy.bin", VisualRoot = "F4E_Phantom_VisualRoot", Gimbal = "F4E_APQ120_Dish_Gimbal";

    private static readonly string[] zones = { "F4E_Zone_NoseRadome", "F4E_Zone_VulcanChinPod", "F4E_Zone_CockpitFwd" };

    /// <summary>The mod's own meshes, and ours made from them. Null: no part of it is in the nose.</summary>
    private static readonly Dictionary<Mesh, Mesh> bent = new Dictionary<Mesh, Mesh>();
    private static readonly HashSet<Mesh> ours = new HashSet<Mesh>();
    private static readonly Dictionary<object, object> sets = new Dictionary<object, object>();
    private static Dictionary<Vector3Int, Vector3> normals;

    private static Look look;
    private static Part nose, paint;
    private static FieldInfo variants, flown;
    private static FieldInfo[] stages;
    private static MethodInfo apply, copy;

    /// <summary>The F-4J that the mod is painting right now.</summary>
    private static Aircraft painted;

    internal NavyPhantomLook()
    {
        look = this;
        nose = new Part(this, "nose");
        paint = new Part(this, "paint");
    }

    internal override string Name => "F-4J";
    internal override string Folder => "f4j";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Paint };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "F-4J Phantom II", "A shorter, rounder nose without the cannon, and the navy's grey and white."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Type node = Find.Type(mod, "F4PhantomMod.F4DamageNode"), set = Find.Type(mod, "F4PhantomMod.ZoneBreachVariantSet"), loader = Find.Type(mod, "F4PhantomMod.F4Loader"), flight = Find.Type(mod, "F4PhantomMod.F4PhantomFlightBehaviour");
        variants = Find.Field(node, "zoneVariants");
        flown = Find.Field(flight, "aircraft");
        stages = new[] { "IntactMesh", "Stage2Mesh", "Stage2EdgeMesh", "Stage3Mesh", "Stage3EdgeMesh" }.Select(name => Find.Field(set, name)).ToArray();
        apply = Find.Method(loader, "ApplyF4Livery");
        copy = AccessTools.Method(typeof(object), "MemberwiseClone");
        harmony.Patch(Find.Method(node, "BindBreachVisualReferences"), postfix: Find.Own(typeof(NavyPhantomLook), nameof(AfterBind)));
        harmony.Patch(Find.Method(flight, "ApplyNoseRadomePose"), prefix: Find.Own(typeof(NavyPhantomLook), nameof(BeforeRadome)));
        harmony.Patch(apply, prefix: Find.Own(typeof(NavyPhantomLook), nameof(BeforePaint)), finalizer: Find.Own(typeof(NavyPhantomLook), nameof(AfterPaint)));
        harmony.Patch(Find.Method(loader, "GetF4Texture"), prefix: Find.Own(typeof(NavyPhantomLook), nameof(BeforePicture)));
    }

    internal override IEnumerable<bool> Steps()
    {
        GameObject prefab = Find.Aircraft(Key);
        Transform root = prefab == null ? null : prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(one => one.name == VisualRoot);
        if (root == null) yield break;
        foreach (string zone in zones)
        {
            nose.Do(() => Change(Zone(root, zone), root));
            yield return true;
        }
    }

    private static bool IsOurs(Aircraft aircraft) => aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == Key;

    private static Transform Zone(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(one => one.name == name) ?? throw new InvalidOperationException("no " + name);

    /// <summary>A piece of an aircraft has looked up the meshes that it shows when it is hit.</summary>
    private static void AfterBind(Component __instance)
    {
        if (nose.Stopped || !zones.Contains(__instance.name)) return;
        nose.Do(() =>
        {
            if (!IsOurs(__instance.GetComponentInParent<Aircraft>(true))) return;
            Transform root = __instance.transform;
            while (root != null && root.name != VisualRoot) root = root.parent;
            if (root == null) return;
            Change(__instance.transform, root);
            object theirs = variants.GetValue(__instance);
            if (theirs == null) return;
            if (!sets.TryGetValue(theirs, out object mine))
            {
                mine = copy.Invoke(theirs, null);
                foreach (FieldInfo stage in stages) stage.SetValue(mine, Bent((Mesh)stage.GetValue(theirs), __instance.transform, root));
                sets.Add(theirs, mine);
                sets.Add(mine, mine);
            }
            variants.SetValue(__instance, mine);
        });
    }

    private static void Change(Transform zone, Transform root)
    {
        if (normals == null) normals = Nose.Normals(zones.Select(name => Outside(Zone(root, name), root)));
        foreach (MeshFilter filter in zone.GetComponentsInChildren<MeshFilter>(true))
        {
            // The dish turns on its own pivot, so that one moves instead. Its size tells whether it has.
            Transform gimbal = filter.transform;
            while (gimbal != null && gimbal != zone && gimbal.name != Gimbal) gimbal = gimbal.parent;
            if (gimbal != null && gimbal.name == Gimbal)
            {
                if (gimbal.localScale != Vector3.one) continue;
                gimbal.localPosition = Nose.Bend(gimbal.localPosition);
                gimbal.localScale = Vector3.one * .8f;
                continue;
            }
            filter.sharedMesh = Bent(filter.sharedMesh, filter.transform, root);
        }
    }

    private static (Vector3[], int[]) Outside(Transform zone, Transform root)
    {
        Mesh mesh = zone.GetComponent<MeshFilter>().sharedMesh;
        Matrix4x4 there = root.worldToLocalMatrix * zone.localToWorldMatrix;
        return (Array.ConvertAll(mesh.vertices, point => Nose.Bend(there.MultiplyPoint3x4(point))), mesh.triangles);
    }

    private static Mesh Bent(Mesh old, Transform at, Transform root)
    {
        if (old == null || ours.Contains(old)) return old;
        if (bent.TryGetValue(old, out Mesh known)) return known ?? old;
        Matrix4x4 there = root.worldToLocalMatrix * at.localToWorldMatrix, back = there.inverse;
        Vector3[] points = old.vertices, directions = old.normals;
        bool any = false;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 before = there.MultiplyPoint3x4(points[i]);
            if (!Nose.Has(before)) continue;
            any = true;
            Vector3 after = Nose.Bend(before);
            points[i] = back.MultiplyPoint3x4(after);
            if (directions.Length == points.Length && normals.TryGetValue(Nose.Place(after), out Vector3 normal)) directions[i] = back.MultiplyVector(normal).normalized;
        }
        if (!any)
        {
            bent.Add(old, null);
            return old;
        }
        Mesh mesh = UnityEngine.Object.Instantiate(old);
        mesh.name = "Looks F-4J " + old.name;
        mesh.vertices = points;
        mesh.normals = directions;
        mesh.RecalculateBounds();
        bent.Add(old, mesh);
        ours.Add(mesh);
        if (ours.Count == 1) look.Say("nose: bent from the F-4E's");
        return mesh;
    }

    /// <summary>On the ground the F-4E's radome swings open on a hinge that isn't there on this one, so it stays shut.</summary>
    private static void BeforeRadome(object __instance, ref float openDeg)
    {
        if (openDeg > 0f && IsOurs(flown.GetValue(__instance) as Aircraft)) openDeg = 0f;
    }

    private static void BeforePaint(Aircraft aircraft) => painted = !paint.Stopped && IsOurs(aircraft) ? aircraft : null;

    private static void AfterPaint() => painted = null;

    /// <summary>All of the mod's numbers stand for the one paint that this aircraft has. Until it is unpacked, the F-4E's shows.</summary>
    private static bool BeforePicture(ref Texture2D __result)
    {
        if (painted == null) return true;
        Aircraft wearer = painted;
        string file = look.At(Paint);
        Texture2D picture = Pictures.Get(file);
        if (picture == null)
        {
            Pictures.AreLiveries(new[] { file });
            Pictures.Want(wearer, new[] { new Pictures.Source(file, linear: false) }, () =>
            {
                // This may come at once, while the mod is still at it, or in a later frame, when the aircraft may be gone.
                if (painted != null || wearer == null) return;
                apply.Invoke(null, new object[] { wearer, wearer.NetworkLiveryKey });
            }, paint.Stop);
            picture = Pictures.Get(file);
        }
        if (picture == null) return true;
        __result = picture;
        return false;
    }
}
