using System.IO;
using System.Text;
using MaximumYield.Shared;
using Peregrine;
using UnityEngine;

namespace Nightjar;

/// <summary>
/// The scramjet's flame behind one exhaust slot, drawn the way the FR-88's is: thin sheets of light that add up to a solid flame
/// from every side (see FlameSheets in src/peregrine). While it burns, the KR-67's own flame isn't drawn.
/// </summary>
public sealed class ScramFlame : MonoBehaviour
{
    private const float MomentsPerSecond = 20f, Shortest = .35f;

    /// <summary>The numbers behind all of them. They don't change, so aircraft don't have their own copies.</summary>
    private static Shapes.FlameData data;

    [SerializeField] private HighSpeed speed;
    [SerializeField] private UnitPart part;
    [SerializeField] private Renderer shown, ordinary;

    private FlameSheets sheets;
    private Mesh mesh;
    private float[] places, weights;
    private Color[] colours;
    private Vector2[][] moments;
    private int moment = -1;
    private bool lit;

    internal void Set(HighSpeed of, UnitPart on, Renderer flame, Renderer usual)
    {
        speed = of;
        part = on;
        shown = flame;
        ordinary = usual;
    }

    internal static void Prepare(string folder) => data = Read(PackedFile.Take(Path.Combine(folder, "flame-sheets.bin")));

    private static Shapes.FlameData Read(byte[] file)
    {
        using var from = new BinaryReader(new MemoryStream(file, false));
        if (Encoding.ASCII.GetString(from.ReadBytes(4)) != "NF72") throw new InvalidDataException("flame-sheets.bin is not ours, or from another version");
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

    private void LateUpdate()
    {
        float light = speed == null || part == null || part.IsDetached() ? 0f : speed.Flame;
        if (light <= 0f && !lit) return;
        lit = light > 0f;
        // The game switches its own flame on and off itself, so this only keeps it from being drawn.
        if (ordinary != null) ordinary.forceRenderingOff = lit;
        Camera eye = Camera.main;
        shown.enabled = lit && eye != null;
        if (!shown.enabled) return;
        if (mesh == null) Make();

        int now = (int)(Time.time * MomentsPerSecond) % moments.Length;
        if (now != moment) mesh.SetUVs(0, moments[moment = now]);
        float length = Mathf.Lerp(Shortest, 1f, light);
        Transform slot = shown.transform;
        slot.localScale = new Vector3(1f, 1f, length);
        Vector3 seen = slot.InverseTransformPoint(eye.transform.position);
        sheets.Weigh(places, seen.x, seen.y, seen.z * length, length, weights);
        float brightness = data.Most * light;
        for (int i = 0; i < weights.Length; i++)
        {
            float weight = weights[i] * brightness;
            colours[i] = new Color(weight, weight, weight, 1f);
        }
        mesh.SetColors(colours);
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void Make()
    {
        sheets = new FlameSheets(data);
        int corners = sheets.Corners;
        places = new float[corners * 3];
        weights = new float[corners];
        colours = new Color[corners];
        var picture = new float[corners * 2];
        sheets.Build(places, picture);
        moments = new Vector2[data.Frames][];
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
        mesh = new Mesh { name = "XF-72 scramjet flame" };
        mesh.MarkDynamic();
        mesh.SetVertices(points);
        mesh.SetTriangles(order, 0);
        mesh.RecalculateBounds();
        shown.GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}
