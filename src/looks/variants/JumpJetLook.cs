using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The F-35B, which our plugin Plane Variants makes from the F-35A: a raised back, grey paint, and the fan, doors and nozzle that it hovers on. Those
/// hang on the joints that Plane Variants turns. The back is open where the doors are, and the doors, which always show, are the skin that was there. The F-35A's mod makes a new copy of its model for every aircraft, and ours is changed right then.
/// </summary>
internal sealed class JumpJetLook : Look
{
    internal const string ModId = "vector2080.fs12";
    private const string Key = "MY_F35B", Paint = "dark.bin", Shapes = "f35b.bin", Picture = "sheet.bin", Coat = "Looks F-35B skin";

    /// <summary>The openings in the back from above, x and z, in metres: over the fan, and over the engine's second intake. The same as in model/f35b.py.</summary>
    private static readonly Opening[] openings =
    {
        new Opening((0f, 3.80f), (.57f, 3.60f), (.57f, 2.26f), (.47f, 2.13f), (-.47f, 2.13f), (-.57f, 2.26f), (-.57f, 3.60f)),
        new Opening((0f, 1.96f), (.45f, 1.85f), (.45f, 1.03f), (0f, .92f), (-.45f, 1.03f), (-.45f, 1.85f)),
    };

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["grey"] = (new Color(.345f, .36f, .375f), .29f), ["white"] = (new Color(.62f, .64f, .62f), .3f), ["hot"] = (new Color(.30f, .27f, .24f), .35f), ["inside"] = (new Color(.06f, .055f, .05f), .2f),
        ["hole"] = (new Color(.03f, .032f, .035f), .1f), ["blade"] = (new Color(.33f, .34f, .35f), .4f), ["hub"] = (new Color(.22f, .225f, .23f), .35f),
    };

    private static JumpJetLook look;
    private readonly Part paint, back, lift;

    /// <summary>The mod's meshes, and ours made from them, which all aircraft share.</summary>
    private readonly Dictionary<(Mesh Theirs, bool Open), Mesh> changed = new Dictionary<(Mesh, bool), Mesh>();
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
    internal override IEnumerable<string> Files => new[] { Paint, Shapes, Picture };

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
        shapes = new Extras(At(Shapes), Name, paints, Extras.On.Joints, new ShapeSheet(Name, At(Picture), null, .1f, .29f, lift.Stop));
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
        List<Renderer> shown = null;
        look.lift.Do(() => shown = look.Attach(aircraft, __result));
        look.back.Do(() => look.Bend(__result, shown != null));
        if (shown != null) look.lift.Do(() => look.Watch(aircraft, __result, shown));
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

    /// <param name="open">The doors are there, so the back can be opened under them.</param>
    private void Bend(GameObject model, bool open)
    {
        foreach (MeshFilter one in model.GetComponentsInChildren<MeshFilter>(true)) one.sharedMesh = Changed(one.sharedMesh, open);
        foreach (SkinnedMeshRenderer one in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) one.sharedMesh = Changed(one.sharedMesh, open);
        foreach (Component one in model.GetComponentsInChildren(levels, true))
            foreach (FieldInfo level in new[] { full, mid, far }) level.SetValue(one, Changed((Mesh)level.GetValue(one), open));
    }

    /// <summary>Raises the back over the fan and opens it there. The faces of the round nozzle become a second piece of their mesh, so that they can be left out.</summary>
    private Mesh Changed(Mesh mesh, bool open)
    {
        if (mesh == null) return null;
        if (changed.TryGetValue((mesh, open), out Mesh ours) && ours != null) return ours;
        Vector3[] points = mesh.vertices;
        bool raised = false;
        for (int i = 0; i < points.Length; i++)
        {
            float by = Raise(points[i]);
            if (by <= 0f) continue;
            points[i].y += by;
            raised = true;
        }
        int[] faces = mesh.triangles;
        var cut = new CutMesh(mesh, points);
        bool opened = open && cut.Open(ref faces, openings);
        int[] nozzle = Faces(faces, cut.Points, true);
        if (!raised && !opened && nozzle.Length == 0) return changed[(mesh, open)] = mesh;
        ours = UnityEngine.Object.Instantiate(mesh);
        ours.name = mesh.name;
        if (opened) cut.Fill(ours);
        else if (raised) ours.vertices = points;
        if (opened || nozzle.Length > 0)
        {
            ours.subMeshCount = nozzle.Length > 0 ? 2 : 1;
            ours.SetTriangles(nozzle.Length > 0 ? Faces(faces, cut.Points, false) : faces, 0);
            if (nozzle.Length > 0) ours.SetTriangles(nozzle, 1);
        }
        ours.RecalculateBounds();
        return changed[(mesh, open)] = ours;
    }

    internal static float Raise(Vector3 at) => .15f * Smooth(at.z, .2f, 2.2f) * (1f - Smooth(at.z, 3.75f, 4.35f)) * Smooth(at.y, .45f, .8f) * (1f - Smooth(Mathf.Abs(at.x), .45f, 1.05f));

    private static float Smooth(float value, float from, float to)
    {
        float t = Mathf.Clamp01((value - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// The faces of the round nozzle, or all the others. The nozzle is made of loose pieces that lie wholly in the tail's opening. The body reaches
    /// in there too, so a face counts only if all that it hangs together with lies there: otherwise the opening would be left with a torn edge.
    /// </summary>
    private static int[] Faces(int[] faces, IReadOnlyList<Vector3> points, bool ofNozzle)
    {
        bool InTail(int i)
        {
            Vector3 middle = (points[faces[i]] + points[faces[i + 1]] + points[faces[i + 2]]) / 3f;
            return middle.z < -4.24f && middle.x * middle.x + (middle.y + .1f) * (middle.y + .1f) < .55f;
        }
        var inTail = new bool[faces.Length / 3];
        for (int i = 0; i < inTail.Length; i++) inTail[i] = InTail(3 * i);
        if (!inTail.Contains(true)) return ofNozzle ? new int[0] : faces;

        // Each piece is known by one of its points. Points on the same spot are the same one.
        var spots = new Dictionary<(int, int, int), int>();
        var leads = new int[points.Count];
        for (int i = 0; i < leads.Length; i++)
        {
            var spot = (Mathf.RoundToInt(points[i].x * 10000f), Mathf.RoundToInt(points[i].y * 10000f), Mathf.RoundToInt(points[i].z * 10000f));
            leads[i] = spots.TryGetValue(spot, out int first) ? first : spots[spot] = i;
        }
        int Piece(int point)
        {
            while (leads[point] != point) point = leads[point] = leads[leads[point]];
            return point;
        }
        for (int i = 0; i < faces.Length; i++) leads[Piece(faces[i])] = Piece(faces[i - i % 3]);
        var body = new HashSet<int>();
        for (int i = 0; i < inTail.Length; i++) if (!inTail[i]) body.Add(Piece(faces[3 * i]));
        return Enumerable.Range(0, faces.Length).Where(i => body.Contains(Piece(faces[i])) != ofNozzle).Select(i => faces[i]).ToArray();
    }

    /// <returns>The shapes, or null if they can't be there.</returns>
    private List<Renderer> Attach(Aircraft aircraft, GameObject model)
    {
        var shown = new List<Renderer>();
        Material his = ((Material[])skins.GetValue(null))[0];
        Renderer hull = model.GetComponentsInChildren<Renderer>(true).FirstOrDefault(one => one.sharedMaterial != null && (one.sharedMaterial == coat || one.sharedMaterial == his));
        string missing = hull == null ? "the hull" : shapes.Attach(aircraft, hull, shown);
        if (!said) Say(missing != null ? $"fan and nozzle: {missing} is missing, so they can't be seen" : $"fan and nozzle: {shown.Count} shapes");
        said = true;
        return missing == null ? shown : null;
    }

    private void Watch(Aircraft aircraft, GameObject model, List<Renderer> shown)
    {
        // Those with a second piece, twice in the same paint. With one paint only, Unity leaves that piece out.
        Renderer[] round = model.GetComponentsInChildren<Renderer>(true).Where(one => MeshOf(one) is Mesh mesh && mesh != null && mesh.subMeshCount == 2).ToArray();
        foreach (Renderer one in round) one.sharedMaterials = new[] { one.sharedMaterial, one.sharedMaterial };
        aircraft.gameObject.AddComponent<LiftShow>().Watch(shown, round);
    }

    private static Mesh MeshOf(Renderer one) => one is SkinnedMeshRenderer skin ? skin.sharedMesh : one.GetComponent<MeshFilter>()?.sharedMesh;
}

/// <summary>
/// Shows the fan and what is in the openings only while a door is open, and the turned nozzle only while it is turned. Otherwise the aircraft has
/// the F-35A's nozzle. The doors and the vanes in the belly always show, because they are part of the skin.
/// </summary>
internal sealed class LiftShow : MonoBehaviour
{
    private GameObject[] inside, nozzle;
    private Renderer[] round;
    private Transform[] doors;
    private Transform joint;
    private bool open, down;

    internal void Watch(IEnumerable<Renderer> shapes, Renderer[] roundNozzle)
    {
        GameObject[] all = shapes.Select(one => one.gameObject).ToArray();
        nozzle = Of(all, name => name.StartsWith("Lift nozzle", StringComparison.Ordinal));
        inside = Of(all, name => name == "Lift fan" || name == "Lift frame");
        doors = Of(all, name => name.Contains("door")).Select(one => one.transform.parent).Distinct().ToArray();
        round = roundNozzle;
        joint = nozzle.Select(one => one.transform.parent).First(one => one.name == "Lift nozzle 1");
        Set(inside, false);
        Set(nozzle, false);
    }

    /// <summary>The shapes on the joints with such names.</summary>
    private static GameObject[] Of(GameObject[] shapes, Func<string, bool> joints) => shapes.Where(one => joints(one.transform.parent.name)).ToArray();

    private void LateUpdate()
    {
        bool opened = false;
        foreach (Transform door in doors) opened |= door != null && Turned(door);
        if (opened != open) Set(inside, open = opened);
        if (joint == null || Turned(joint) == down) return;
        Set(nozzle, down = !down);
        foreach (Renderer one in round)
            if (one != null) one.sharedMaterials = down ? new[] { one.sharedMaterial } : new[] { one.sharedMaterial, one.sharedMaterial };
    }

    /// <summary>By half a degree or more.</summary>
    private static bool Turned(Transform one) => Mathf.Abs(one.localRotation.w) < .99999f;

    private static void Set(GameObject[] shapes, bool shown)
    {
        foreach (GameObject one in shapes)
            if (one != null) one.SetActive(shown);
    }
}
