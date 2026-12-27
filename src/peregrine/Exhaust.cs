using System;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// One exhaust. Its flaps fold down from the hood and narrow it to a slot, the gaps between its tiles glow, and the scramjet's flame
/// comes out. Scramjet tells it how far each of these is.
/// </summary>
public sealed class Exhaust : MonoBehaviour
{
    private const float TileGlow = 3.2f, RimGlow = 2.4f, FlapShade = .42f, FlameLight = 1f, MomentsPerSecond = 20f;
    private static readonly Color Heat = new Color(1f, .45f, .16f), RimMetal = new Color(.30f, .17f, .075f);
    private static readonly int EmissionColour = Shader.PropertyToID("_EmissionColor"), BaseColour = Shader.PropertyToID("_BaseColor");

    /// <summary>The numbers behind all of them. They don't change, so aircraft don't have their own copies.</summary>
    internal static Shapes Shapes;

    [SerializeField] private UnitPart part;
    [SerializeField] private bool mirrored;
    [SerializeField] private Renderer flaps, rim, flame;
    [SerializeField] private Renderer[] tiled, ordinary;
    [SerializeField] private int[] tiledAt;

    private MaterialPropertyBlock block;
    private Mesh flapMesh, rimMesh, flameMesh;
    private Vector3[] flapPlaces, flapNormals, rimPlaces, rimNormals, flamePlaces;
    private Color[] flameColours;
    private Vector2[][] moments;
    private float[] places, weights;
    private FlameSheets sheets;
    private float shownFlaps = -1f, shownGlow = -1f, shownFlame = -1f;
    private int moment = -1;

    internal void Set(UnitPart on, bool left, Renderer flapRenderer, Renderer rimRenderer, Renderer flameRenderer, Renderer[] tiles, int[] materials, Renderer[] hidden)
    {
        part = on;
        mirrored = left;
        flaps = flapRenderer;
        rim = rimRenderer;
        flame = flameRenderer;
        tiled = tiles;
        tiledAt = materials;
        ordinary = hidden;
    }

    /// <param name="closed">How far the flaps are closed, 0 to 1.</param>
    /// <param name="light">How strongly the flame burns, 0 to 1.</param>
    /// <param name="glow">How brightly the gaps between the tiles glow.</param>
    internal void Show(float closed, float light, float glow)
    {
        if (part == null || part.IsDetached()) light = 0f;
        if (block == null) Prepare();
        if (closed != shownFlaps) Fold(closed);
        if (Mathf.Abs(glow - shownGlow) > .004f || (glow < .004f && shownGlow != 0f)) Glow(glow < .004f ? 0f : glow);
        if (light > 0f || shownFlame != 0f) Burn(light);
    }

    private void Prepare()
    {
        block = new MaterialPropertyBlock();
        flapMesh = Moving("FR-88 flaps", Shapes.Flaps, flaps, out flapPlaces, out flapNormals);
        rimMesh = Moving("FR-88 rim", Shapes.FlapEdges, rim, out rimPlaces, out rimNormals);
    }

    private Mesh Moving(string name, float[][] stages, Renderer renderer, out Vector3[] at, out Vector3[] facing)
    {
        Mesh mesh = Meshes.Make(name, stages[0], mirrored);
        mesh.MarkDynamic();
        renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
        at = new Vector3[mesh.vertexCount];
        facing = new Vector3[mesh.vertexCount];
        return mesh;
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in new[] { flapMesh, rimMesh, flameMesh })
            if (mesh != null) Destroy(mesh);
    }

    private void Fold(float closed)
    {
        shownFlaps = closed;
        flaps.enabled = rim.enabled = closed > 0f;
        if (closed <= 0f) return;
        Between(Shapes.Flaps, closed, flapMesh, flapPlaces, flapNormals);
        Between(Shapes.FlapEdges, closed, rimMesh, rimPlaces, rimNormals);
    }

    /// <summary>On its way from the first to the last stage every corner follows the curve through the one between them.</summary>
    private void Between(float[][] stages, float t, Mesh mesh, Vector3[] at, Vector3[] facing)
    {
        float first = (1f - t) * (1f - 2f * t), middle = 4f * t * (1f - t), last = t * (2f * t - 1f), side = mirrored ? -1f : 1f;
        float[] a = stages[0], b = stages[1], c = stages[2];
        float Mix(int k) => first * a[k] + middle * b[k] + last * c[k];
        for (int i = 0, k = 0; i < at.Length; i++, k += Shapes.Numbers)
        {
            at[i] = new Vector3(Mix(k) * side, Mix(k + 1), Mix(k + 2));
            facing[i] = new Vector3(Mix(k + 3) * side, Mix(k + 4), Mix(k + 5)).normalized;
        }
        mesh.SetVertices(at);
        mesh.SetNormals(facing);
        mesh.RecalculateBounds();
    }

    private void Glow(float glow)
    {
        shownGlow = glow;
        for (int i = 0; i < tiled.Length; i++)
            if (tiled[i] != null) Light(tiled[i], tiledAt[i], Color.white * (TileGlow * glow));
        Light(flaps, 0, Color.white * glow, new Color(FlapShade, FlapShade, FlapShade).gamma);
        Light(rim, 0, Heat * (RimGlow * glow), Color.Lerp(RimMetal, Heat, Mathf.Clamp01(glow)).gamma);
    }

    private void Light(Renderer renderer, int material, Color emission, Color? shade = null)
    {
        block.Clear();
        block.SetColor(EmissionColour, emission);
        if (shade.HasValue) block.SetColor(BaseColour, shade.Value);
        renderer.SetPropertyBlock(block, material);
    }

    private void Burn(float light)
    {
        shownFlame = light;
        // The Huntsman switches its own flame on and off itself, so this only keeps it from being drawn.
        foreach (Renderer renderer in ordinary)
            if (renderer != null) renderer.forceRenderingOff = light > 0f;
        Camera eye = Camera.main;
        flame.enabled = light > 0f && eye != null;
        if (!flame.enabled) return;
        if (flameMesh == null) MakeFlame();

        int now = (int)(Time.time * MomentsPerSecond) % moments.Length;
        if (now != moment) flameMesh.SetUVs(0, moments[moment = now]);
        float length = Mathf.Lerp(.35f, 1f, light);
        Transform slot = flame.transform;
        slot.localScale = new Vector3(mirrored ? -1f : 1f, 1f, length);
        Vector3 seen = slot.InverseTransformPoint(eye.transform.position);
        sheets.Weigh(places, seen.x, seen.y, seen.z * length, length, weights);
        float brightness = Shapes.Flame.Most * FlameLight * light;
        for (int i = 0; i < weights.Length; i++)
        {
            float weight = weights[i] * brightness;
            flameColours[i] = new Color(weight, weight, weight, 1f);
        }
        flameMesh.SetColors(flameColours);
    }

    private void MakeFlame()
    {
        sheets = new FlameSheets(Shapes.Flame);
        int corners = sheets.Corners;
        places = new float[corners * 3];
        weights = new float[corners];
        var picture = new float[corners * 2];
        sheets.Build(places, picture);
        flamePlaces = new Vector3[corners];
        flameColours = new Color[corners];
        moments = new Vector2[Shapes.Flame.Frames][];
        for (int frame = 0; frame < moments.Length; frame++) moments[frame] = new Vector2[corners];
        for (int i = 0; i < corners; i++)
        {
            flamePlaces[i] = new Vector3(places[3 * i], places[3 * i + 1], places[3 * i + 2]);
            for (int frame = 0; frame < moments.Length; frame++) moments[frame][i] = new Vector2(picture[2 * i] + (float)frame / moments.Length, picture[2 * i + 1]);
        }
        var order = new int[corners / 4 * 6];
        for (int quad = 0; quad < corners / 4; quad++)
            for (int k = 0; k < 6; k++) order[quad * 6 + k] = quad * 4 + (k < 3 ? k : k == 3 ? 0 : k - 2);
        flameMesh = new Mesh { name = "FR-88 flame" };
        flameMesh.MarkDynamic();
        flameMesh.SetVertices(flamePlaces);
        flameMesh.SetTriangles(order, 0);
        flameMesh.RecalculateBounds();
        flame.GetComponent<MeshFilter>().sharedMesh = flameMesh;
    }
}
