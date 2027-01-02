using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The J-20S, which our plugin Plane Variants makes from the J-20A: a canopy long enough for two seats and a higher back, in the J-20A's paint.
/// The J-20A's mod compares its model with a list of names and numbers of faces, so ours have the same and only their points lie elsewhere.
/// </summary>
internal sealed class TwinSeatLook : Look
{
    internal const string ModId = "reasonix.j20.single-dll";
    private const string Key = "MY_J20S", Hull = "hull.bin", Arch = "arch.bin";

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)> { ["frame"] = (new Color(.50f, .51f, .52f), .3f) };

    private static TwinSeatLook look;
    private readonly Part shape;
    private readonly Dictionary<(string Name, int Points), Mesh> meshes = new Dictionary<(string, int), Mesh>();
    private Task<Queue<Stretched>> reading;
    private Extras arch;
    private bool said;

    internal TwinSeatLook() => shape = new Part(this, "shape");

    internal override string Name => "J-20S";
    internal override string Folder => "j20s";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Hull, Arch };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "J-20S Weilong", "A longer canopy for two seats and a higher back."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        string file = At(Hull);
        reading = Task.Run(() => Stretched.Read(Reader.Open(file)));
        arch = new Extras(At(Arch), Name, paints, Extras.On.Shapes);
        // Before the mod looks at the aircraft, because from then on it insists on the meshes that it found.
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), prefix: Find.Own(typeof(TwinSeatLook), nameof(BeforeAwake)));
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : All();

    private IEnumerable<bool> All()
    {
        while (!reading.IsCompleted) yield return false;
        while (MakeNext()) yield return true;
        foreach (bool worked in arch.Steps()) yield return worked;
    }

    private bool MakeNext()
    {
        Queue<Stretched> left = reading.GetAwaiter().GetResult();
        if (left.Count == 0) return false;
        Stretched next = left.Dequeue();
        meshes.Add((next.Name, next.Points), next.Build());
        return true;
    }

    private static void BeforeAwake(Aircraft __instance)
    {
        if (__instance.definition == null || __instance.definition.jsonKey != Key) return;
        look.shape.Do(() => look.Wear(__instance));
    }

    private void Wear(Aircraft aircraft)
    {
        while (MakeNext()) { }
        // All or nothing: half of a longer hull would have gaps.
        var found = aircraft.GetComponentsInChildren<MeshFilter>(true).Where(one => one.sharedMesh != null)
            .Select(one => (Filter: one, Ours: meshes.TryGetValue((one.sharedMesh.name, one.sharedMesh.vertexCount), out Mesh ours) ? ours : null)).Where(one => one.Ours != null).ToArray();
        int fitting = found.Select(one => one.Ours).Distinct().Count();
        string missing = fitting < meshes.Count ? $"{meshes.Count - fitting} of {meshes.Count} pieces" : arch.Attach(aircraft, found[0].Filter.GetComponent<Renderer>(), new List<Renderer>());
        if (missing == null)
            foreach ((MeshFilter filter, Mesh ours) in found) filter.sharedMesh = ours;
        if (!said) Say(missing != null ? $"shape: {missing} changed in a new version of the mod, so it looks like a J-20A" : $"shape: {found.Length} longer pieces");
        said = true;
    }
}

/// <summary>One of the J-20A's meshes with its points moved. The mod's own can't be read while the game runs, so the file has all of it.</summary>
internal sealed class Stretched
{
    private Vector3[] points, normals;
    private Vector4[] tangents;
    private Vector2[] places;
    private Color32[] colours;
    private ushort[][] corners;
    private bool open;

    internal string Name { get; private set; }
    internal int Points => points.Length;

    internal static Queue<Stretched> Read(Reader file)
    {
        var all = new Queue<Stretched>();
        for (int left = file.Short(); left > 0; left--)
        {
            var one = new Stretched { Name = file.Text() };
            int count = file.Short();
            one.open = file.Byte() != 0;
            bool coloured = file.Byte() != 0;
            one.points = file.Many<Vector3>(count);
            one.normals = file.Many<Vector3>(count);
            one.tangents = file.Many<Vector4>(count);
            one.places = file.Many<Vector2>(count);
            one.colours = coloured ? file.Many<Color32>(count) : null;
            one.corners = new ushort[file.Byte()][];
            for (int i = 0; i < one.corners.Length; i++) one.corners[i] = file.Corners();
            all.Enqueue(one);
        }
        file.End();
        return all;
    }

    internal Mesh Build()
    {
        var mesh = new Mesh { name = Name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, places);
        if (colours != null) mesh.SetColors(colours);
        mesh.subMeshCount = corners.Length;
        for (int i = 0; i < corners.Length; i++) mesh.SetTriangles(corners[i], i, false);
        mesh.RecalculateBounds();
        if (!open) mesh.UploadMeshData(true);
        return mesh;
    }
}
