using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The F-35B, which our plugin Plane Variants makes from the F-35A: a raised back, grey paint, and the fan, doors and nozzle that it hovers on. Those
/// hang on the joints that Plane Variants turns. The F-35A's mod makes a new copy of its model for every aircraft, and ours is changed right then.
/// </summary>
internal sealed class JumpJetLook : Look
{
    internal const string ModId = "vector2080.fs12";
    private const string Key = "MY_F35B", Paint = "dark.bin", Shapes = "f35b.bin", Coat = "Looks F-35B skin";

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["grey"] = (new Color(.345f, .36f, .375f), .29f), ["white"] = (new Color(.62f, .64f, .62f), .3f), ["hot"] = (new Color(.30f, .27f, .24f), .35f), ["inside"] = (new Color(.06f, .055f, .05f), .2f),
        ["hole"] = (new Color(.03f, .032f, .035f), .1f), ["blade"] = (new Color(.33f, .34f, .35f), .4f), ["hub"] = (new Color(.22f, .225f, .23f), .35f),
    };

    private static JumpJetLook look;
    private readonly Part paint, back, lift;

    /// <summary>The mod's meshes, and ours made from them, which all aircraft share.</summary>
    private readonly Dictionary<Mesh, Mesh> changed = new Dictionary<Mesh, Mesh>();
    private FieldInfo skins, full, mid, far;
    private Type levels;
    private Extras shapes;
    private Material coat;
    private bool said;

    internal JumpJetLook()
    {
        paint = new Part(this, "paint");
        back = new Part(this, "back");
        lift = new Part(this, "fan and nozzle");
    }

    internal override string Name => "F-35B";
    internal override string Folder => "f35b";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Paint, Shapes };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "F-35B Lightning II", "A raised back, grey paint, and a lift fan and nozzle that you can see working."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        skins = Find.Field(Find.Type(mod, "Vector2080.AggressorLivery"), "Originals");
        levels = Find.Type(mod, "Vector2080.Lod");
        full = Find.Field(levels, "full");
        mid = Find.Field(levels, "mid");
        far = Find.Field(levels, "far");
        shapes = new Extras(At(Shapes), Name, paints, Extras.On.Joints);
        harmony.Patch(Find.Method(Find.Type(mod, "Vector2080.Plugin"), "Visual"), postfix: Find.Own(typeof(JumpJetLook), nameof(AfterVisual)));
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : shapes.Steps();

    /// <param name="t">The aircraft that the model is for.</param>
    /// <param name="__result">The model, still in one place and in the aircraft's own axes.</param>
    private static void AfterVisual(Transform t, GameObject __result)
    {
        Aircraft aircraft = t.GetComponent<Aircraft>();
        if (aircraft == null || aircraft.definition == null || aircraft.definition.jsonKey != Key) return;
        look.paint.Do(() => look.Repaint(__result));
        look.back.Do(() => look.Bend(__result));
        look.lift.Do(() => look.Attach(aircraft, __result));
    }

    private void Repaint(GameObject model)
    {
        Material his = ((Material[])skins.GetValue(null))[0];
        if (coat == null)
        {
            coat = new Material(his) { name = Coat };
            Pictures.Want(this, new[] { new Pictures.Source(At(Paint), linear: false) }, () =>
            {
                coat.SetTexture("_BaseMap", Pictures.Get(At(Paint)));
                Say("paint: on");
            }, paint.Stop);
        }
        foreach (Renderer one in model.GetComponentsInChildren<Renderer>(true))
            if (one.sharedMaterial == his) one.sharedMaterial = coat;
    }

    private void Bend(GameObject model)
    {
        foreach (MeshFilter one in model.GetComponentsInChildren<MeshFilter>(true)) one.sharedMesh = Changed(one.sharedMesh);
        foreach (SkinnedMeshRenderer one in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) one.sharedMesh = Changed(one.sharedMesh);
        foreach (Component one in model.GetComponentsInChildren(levels, true))
            foreach (FieldInfo level in new[] { full, mid, far }) level.SetValue(one, Changed((Mesh)level.GetValue(one)));
    }

    /// <summary>Raises the back over the fan. The faces of the round nozzle become a second piece of their mesh, so that they can be left out.</summary>
    private Mesh Changed(Mesh mesh)
    {
        if (mesh == null) return null;
        if (changed.TryGetValue(mesh, out Mesh ours) && ours != null) return ours;
        Vector3[] points = mesh.vertices;
        bool raised = false;
        for (int i = 0; i < points.Length; i++)
        {
            float by = Raise(points[i]);
            if (by <= 0f) continue;
            points[i].y += by;
            raised = true;
        }
        int[] faces = mesh.triangles, nozzle = Faces(faces, points, true);
        if (!raised && nozzle.Length == 0) return changed[mesh] = mesh;
        ours = UnityEngine.Object.Instantiate(mesh);
        ours.name = mesh.name;
        if (raised) ours.vertices = points;
        if (nozzle.Length > 0)
        {
            ours.subMeshCount = 2;
            ours.SetTriangles(Faces(faces, points, false), 0);
            ours.SetTriangles(nozzle, 1);
        }
        ours.RecalculateBounds();
        return changed[mesh] = ours;
    }

    internal static float Raise(Vector3 at) => .15f * Smooth(at.z, .2f, 2.2f) * (1f - Smooth(at.z, 3.75f, 4.35f)) * Smooth(at.y, .45f, .8f) * (1f - Smooth(Mathf.Abs(at.x), .45f, 1.05f));

    private static float Smooth(float value, float from, float to)
    {
        float t = Mathf.Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    private static int[] Faces(int[] faces, Vector3[] points, bool ofNozzle)
    {
        var found = new List<int>();
        for (int i = 0; i + 2 < faces.Length; i += 3)
        {
            Vector3 middle = (points[faces[i]] + points[faces[i + 1]] + points[faces[i + 2]]) / 3f;
            if ((middle.z < -4.24f && middle.x * middle.x + (middle.y + .1f) * (middle.y + .1f) < .55f) != ofNozzle) continue;
            for (int k = 0; k < 3; k++) found.Add(faces[i + k]);
        }
        return found.ToArray();
    }

    private void Attach(Aircraft aircraft, GameObject model)
    {
        var shown = new List<Renderer>();
        Renderer hull = model.GetComponentsInChildren<Renderer>(true).FirstOrDefault();
        string missing = hull == null ? "the hull" : shapes.Attach(aircraft, hull, shown);
        if (missing == null)
        {
            // Those with a second piece, twice in the same paint. With one paint only, Unity leaves that piece out.
            Renderer[] round = model.GetComponentsInChildren<Renderer>(true).Where(one => MeshOf(one) is Mesh mesh && mesh != null && mesh.subMeshCount == 2).ToArray();
            foreach (Renderer one in round) one.sharedMaterials = new[] { one.sharedMaterial, one.sharedMaterial };
            aircraft.gameObject.AddComponent<LiftShow>().Watch(aircraft, shown, round);
        }
        if (!said) Say(missing != null ? $"fan and nozzle: {missing} is missing, so they can't be seen" : $"fan and nozzle: {shown.Count} shapes");
        said = true;
    }

    private static Mesh MeshOf(Renderer one) => one is SkinnedMeshRenderer skin ? skin.sharedMesh : one.GetComponent<MeshFilter>()?.sharedMesh;
}

/// <summary>Shows the fan and the turned nozzle only while they are in use. Closed, the aircraft has the F-35A's nozzle and a smooth back.</summary>
internal sealed class LiftShow : MonoBehaviour
{
    private GameObject[] fan, nozzle;
    private Renderer[] round;
    private Transform door, joint;
    private bool open, down;

    internal void Watch(Aircraft aircraft, IEnumerable<Renderer> shapes, Renderer[] roundNozzle)
    {
        ILookup<bool, GameObject> all = shapes.Select(one => one.gameObject).ToLookup(one => one.transform.parent.name.StartsWith("Lift nozzle", StringComparison.Ordinal));
        nozzle = all[true].ToArray();
        fan = all[false].ToArray();
        round = roundNozzle;
        door = fan.Select(one => one.transform.parent).First(one => one.name == "Lift fan door");
        joint = nozzle.Select(one => one.transform.parent).First(one => one.name == "Lift nozzle 1");
        Set(fan, false);
        Set(nozzle, false);
    }

    private void LateUpdate()
    {
        if (door != null && Turned(door) != open) Set(fan, open = !open);
        if (joint == null || Turned(joint) == down) return;
        Set(nozzle, down = !down);
        foreach (Renderer one in round)
            if (one != null) one.sharedMaterials = down ? new[] { one.sharedMaterial } : new[] { one.sharedMaterial, one.sharedMaterial };
    }

    /// <summary>By half a degree or more.</summary>
    private static bool Turned(Transform one) => Mathf.Abs(one.localRotation.x) > .004f;

    private static void Set(GameObject[] shapes, bool shown)
    {
        foreach (GameObject one in shapes)
            if (one != null) one.SetActive(shown);
    }
}
