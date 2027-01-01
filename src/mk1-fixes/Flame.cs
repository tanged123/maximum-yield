using System;
using System.IO;
using System.Text;
using Peregrine;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mk1Fixes;

/// <summary>
/// One Cordium flame: thin sheets of light that add up to a solid flame from every side, as <see cref="FlameSheets"/> explains. It
/// burns from its own origin towards its own back. <c>model/flame.py</c> made the picture.
/// </summary>
internal sealed class Flame
{
    private const float MomentsPerSecond = 20f;

    /// <summary>What all flames share. They don't change.</summary>
    internal static Shapes.FlameData Data;
    internal static Material Light;

    private readonly float size;
    private readonly GameObject made;
    private readonly MeshRenderer shown;
    private readonly FlameSheets sheets;
    private readonly Mesh mesh;
    private readonly float[] places, weights;
    private readonly Color[] colours;
    private readonly Vector2[][] moments;
    private int moment = -1;

    /// <param name="size">How wide it is next to the flame of model/flame.py.</param>
    internal Flame(Transform parent, Vector3 place, Quaternion turn, float size)
    {
        this.size = size;
        sheets = new FlameSheets(Data);
        int corners = sheets.Corners;
        places = new float[corners * 3];
        weights = new float[corners];
        colours = new Color[corners];
        var picture = new float[corners * 2];
        sheets.Build(places, picture);
        moments = new Vector2[Data.Frames][];
        for (int frame = 0; frame < moments.Length; frame++)
        {
            moments[frame] = new Vector2[corners];
            for (int i = 0; i < corners; i++) moments[frame][i] = new Vector2(picture[2 * i] + (float)frame / moments.Length, picture[2 * i + 1]);
        }
        var points = new Vector3[corners];
        for (int i = 0; i < corners; i++) points[i] = new Vector3(places[3 * i], places[3 * i + 1], places[3 * i + 2]);
        var order = new int[corners / 4 * 6];
        for (int quad = 0; quad < corners / 4; quad++)
            for (int k = 0; k < 6; k++) order[quad * 6 + k] = quad * 4 + (k < 3 ? k : k == 3 ? 0 : k - 2);
        mesh = new Mesh { name = Model.Ours + "flame" };
        mesh.MarkDynamic();
        mesh.SetVertices(points);
        mesh.SetTriangles(order, 0);
        mesh.RecalculateBounds();
        made = new GameObject(Model.Ours + "flame") { layer = parent.gameObject.layer };
        made.transform.SetPositionAndRotation(place, turn);
        made.transform.SetParent(parent, true);
        made.AddComponent<MeshFilter>().sharedMesh = mesh;
        shown = made.AddComponent<MeshRenderer>();
        shown.sharedMaterial = Light;
        shown.shadowCastingMode = ShadowCastingMode.Off;
        shown.receiveShadows = false;
        shown.enabled = false;
    }

    /// <summary>Shows it for one picture.</summary>
    /// <param name="light">How bright, 0 to 1. At 0 it isn't drawn.</param>
    /// <param name="length">How long next to the flame of model/flame.py.</param>
    internal void Show(float light, float length, Camera eye)
    {
        if (shown == null) return; // the part it sat on is gone
        bool visible = light > 0.005f && eye != null;
        if (shown.enabled != visible) shown.enabled = visible;
        if (!visible) return;
        int now = (int)(Time.time * MomentsPerSecond) % moments.Length;
        if (now != moment) mesh.SetUVs(0, moments[moment = now]);
        Transform place = made.transform;
        place.localScale = new Vector3(size, size, length);
        // FlameSheets wants metres that are as long in each direction. Here one is as long as the flame's own size.
        Vector3 seen = place.InverseTransformPoint(eye.transform.position);
        float stretch = length / size;
        sheets.Weigh(places, seen.x, seen.y, seen.z * stretch, stretch, weights);
        float brightness = Data.Most * light * size;
        for (int i = 0; i < weights.Length; i++)
        {
            float weight = weights[i] * brightness;
            colours[i] = new Color(weight, weight, weight, 1f);
        }
        mesh.SetColors(colours);
    }

    internal void Destroy()
    {
        if (mesh != null) UnityEngine.Object.Destroy(mesh);
    }

    internal static Shapes.FlameData Read(byte[] file)
    {
        using var from = new BinaryReader(new MemoryStream(file, false));
        if (Encoding.ASCII.GetString(from.ReadBytes(4)) != "MK1F") throw new InvalidDataException("flame-sheets.bin is not ours, or from another version");
        float[] Three() => new[] { from.ReadSingle(), from.ReadSingle(), from.ReadSingle() };
        var flame = new Shapes.FlameData
        {
            Centre = Three(), Low = Three(), High = Three(), Counts = new[] { from.ReadInt32(), from.ReadInt32(), from.ReadInt32() },
            Side = from.ReadInt32(), Frames = from.ReadInt32(), Most = from.ReadSingle()
        };
        int count = from.ReadInt32();
        if (count < 1 || count > 1000) throw new InvalidDataException("flame-sheets.bin is broken");
        flame.Sheets = new Shapes.FlameSheet[count];
        for (int i = 0; i < count; i++)
            flame.Sheets[i] = new Shapes.FlameSheet
            {
                Axis = from.ReadInt32(), Place = from.ReadSingle(), Column = from.ReadInt32(), Row = from.ReadInt32(), Width = from.ReadInt32(), Height = from.ReadInt32()
            };
        return flame;
    }

    /// <summary>Light that is only added to what is behind it.</summary>
    internal static Material Lit(Texture picture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? throw new InvalidOperationException("the game has no shader for the flame");
        var flame = new Material(shader) { name = Model.Ours + "flame" };
        flame.SetTexture("_BaseMap", picture);
        // The transparent version that ships with the game.
        flame.SetFloat("_Surface", 1f);
        flame.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        flame.SetFloat("_DstBlend", (float)BlendMode.One);
        flame.SetFloat("_ZWrite", 0f);
        flame.SetFloat("_Cull", (float)CullMode.Off);
        flame.SetOverrideTag("RenderType", "Transparent");
        flame.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        foreach (string pass in new[] { "DepthOnly", "DepthNormals", "ShadowCaster" }) flame.SetShaderPassEnabled(pass, false);
        flame.renderQueue = (int)RenderQueue.Transparent;
        return flame;
    }
}
