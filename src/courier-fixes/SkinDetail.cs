using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// Lays panels, seams, rivets and wear over the painted skin of the Courier and Bastion. The mod's paint is one livery
/// sheet without relief, at 4 to 8 cm per pixel, so the hull looks smooth and flat. The detail is a tile of 8 x 8 m that
/// the game's own shader repeats on top of the livery, so it works with every livery and stays sharp up close.
/// </summary>
internal static class SkinDetail
{
    /// <summary>The side of the tile in metres, as in model/skin.py.</summary>
    internal const float Tile = 8f;

    private static readonly HashSet<string> PaintNames = new HashSet<string>
    {
        "Owned livery paint two sided", "Paint_0", "Paint_1", "SHGT_LiveryPaint", "SHGT_LiveryPaint.001", "SHGT_LiveryPaintTwoSided", "SHGT_Fuselage_Skin_PanelledPaint",
    };

    private static readonly HashSet<Material> done = new HashSet<Material>();
    private static readonly Dictionary<(Mesh, int), Vector4?> scales = new Dictionary<(Mesh, int), Vector4?>();
    private static ManualLogSource log;
    private static Task<byte[]> unpacking;
    private static Texture2D shade, relief;
    private static bool failed;

    /// <summary>Returns what went wrong, or null. Without the Courier mod there is nothing to do.</summary>
    internal static string Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Type paint = AccessTools.TypeByName("Japensou.NuclearOption.CurrentDamage.OwnedAirframePaint");
        if (paint == null) return null;
        MethodInfo refresh = AccessTools.DeclaredMethod(paint, "Refresh");
        if (refresh == null) return "the Courier mod paints its aircraft differently";
        harmony.Patch(refresh, postfix: new HarmonyMethod(typeof(SkinDetail), nameof(AfterPaint)));
        unpacking = Task.Run(() => PartModel.Unpack("skin.bin"));
        return null;
    }

    internal static bool IsPaint(Material material) => material != null && PaintNames.Contains(material.name);

    private static void AfterPaint(MonoBehaviour __instance)
    {
        if (failed) return;
        try
        {
            Aircraft aircraft = __instance.GetComponent<Aircraft>();
            if (aircraft == null) return;
            bool first = shade == null;
            if (first) Load();
            int parts = Cover(aircraft);
            if (first) log?.LogInfo($"Courier and Bastion skin detail: on {parts} painted surfaces, {done.Count} paints");
        }
        catch (Exception problem)
        {
            failed = true;
            log?.LogWarning("Courier and Bastion skin detail stopped: " + problem);
        }
    }

    private static void Load()
    {
        using var reader = new BinaryReader(new MemoryStream(unpacking.GetAwaiter().GetResult()));
        unpacking = null;
        Texture2D colour = PartModel.ReadTexture(reader, "skin shade", linear: false);
        relief = PartModel.ReadTexture(reader, "skin relief", linear: true);
        colour.anisoLevel = relief.anisoLevel = 8;
        shade = colour;
    }

    /// <summary>Tells every painted surface how large the tile is on it. The mod changes meshes with the livery, so this runs after each repaint.</summary>
    private static int Cover(Aircraft aircraft)
    {
        var block = new MaterialPropertyBlock();
        int parts = 0;
        foreach (MeshRenderer renderer in aircraft.GetComponentsInChildren<MeshRenderer>(true)
                     .Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<MeshRenderer>(true))).Distinct())
        {
            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                if (!IsPaint(materials[slot])) continue;
                if (done.Add(materials[slot])) Prepare(materials[slot]);
                if (renderer.name.StartsWith("Courier Fixes", StringComparison.Ordinal)) continue; // the new gear knows its own scale
                Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                Vector4? scale = Scale(mesh, slot, renderer.transform);
                if (scale == null) continue;
                // A slot with a block of its own ignores the renderer's, so the scale goes where the livery is.
                renderer.GetPropertyBlock(block, slot);
                bool own = !block.isEmpty;
                if (!own) renderer.GetPropertyBlock(block);
                block.SetVector("_DetailAlbedoMap_ST", scale.Value);
                if (own) renderer.SetPropertyBlock(block, slot);
                else renderer.SetPropertyBlock(block);
                parts++;
            }
        }
        return parts;
    }

    private static void Prepare(Material paint)
    {
        paint.SetTexture("_DetailAlbedoMap", shade);
        paint.SetTexture("_DetailNormalMap", relief);
        paint.SetFloat("_DetailNormalMapScale", 1f);
        paint.SetVector("_DetailAlbedoMap_ST", new Vector4(136f / Tile, 136f / 1.5f / Tile, 0f, 0f)); // the fuselage, for pieces that break off
        paint.EnableKeyword("_NORMALMAP");
        paint.EnableKeyword("_DETAIL_MULX2"); // the game's own "sling" material uses this pair, so the shader has it
    }

    /// <summary>How many tiles fit on the livery sheet along both its sides, at the size this mesh has; null if it can't be read.</summary>
    private static Vector4? Scale(Mesh mesh, int slot, Transform place)
    {
        if (mesh == null || !mesh.isReadable || slot >= mesh.subMeshCount || mesh.GetTopology(slot) != MeshTopology.Triangles) return null;
        if (scales.TryGetValue((mesh, slot), out Vector4? known)) return known;
        Vector4? found = null;
        using (Mesh.MeshDataArray all = Mesh.AcquireReadOnlyMeshData(mesh))
        {
            Mesh.MeshData data = all[0];
            int count = data.GetSubMesh(slot).indexCount;
            if (count >= 3 && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
            {
                using var points = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                using var sheet = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
                using var indices = new NativeArray<int>(count, Allocator.Temp);
                data.GetVertices(points);
                data.GetUVs(0, sheet);
                data.GetIndices(indices, slot);
                var measure = new SheetMeasure();
                int step = Math.Max(1, count / 3 / 300) * 3;
                for (int i = 0; i + 2 < count; i += step)
                    measure.Add(place.TransformVector(points[indices[i + 1]] - points[indices[i]]), place.TransformVector(points[indices[i + 2]] - points[indices[i]]),
                        sheet[indices[i + 1]] - sheet[indices[i]], sheet[indices[i + 2]] - sheet[indices[i]]);
                if (measure.Result(out float along, out float across)) found = new Vector4(along / Tile, across / Tile, 0f, 0f);
            }
        }
        return scales[(mesh, slot)] = found;
    }
}

/// <summary>Works out from triangles how many metres one livery sheet spans along its u and v.</summary>
internal sealed class SheetMeasure
{
    private readonly List<(float metres, float area)> along = new List<(float, float)>(), across = new List<(float, float)>();

    /// <summary>One triangle: two sides in metres and the same two on the sheet.</summary>
    internal void Add(Vector3 a, Vector3 b, Vector2 p, Vector2 q)
    {
        float turn = p.x * q.y - p.y * q.x;
        if (Math.Abs(turn) < 1e-12f) return;
        float area = Vector3.Cross(a, b).magnitude;
        along.Add((((a * q.y - b * p.y) / turn).magnitude, area));
        across.Add((((b * p.x - a * q.x) / turn).magnitude, area));
    }

    /// <summary>The middle values by area, in coarse steps, so that seams run on from one hull section to the next although the
    /// curved ones measure a little differently. Parts stretched beyond sense, such as rims, are refused.</summary>
    internal bool Result(out float u, out float v)
    {
        u = Rounded(Middle(along));
        v = Rounded(Middle(across));
        return u > 4f && v > 4f && u < 1200f && v < 1200f;
    }

    /// <summary>To the nearest of 136 m times a power of 1.5: at most 22% off its true size.</summary>
    internal static float Rounded(float metres) => metres <= 0f ? 0f : 136f * (float)Math.Pow(1.5, Math.Round(Math.Log(metres / 136.0, 1.5)));

    private static float Middle(List<(float metres, float area)> list)
    {
        list.Sort((x, y) => x.metres.CompareTo(y.metres));
        float half = list.Sum(x => x.area) / 2f;
        foreach ((float metres, float area) in list)
            if ((half -= area) <= 0f) return metres;
        return 0f;
    }
}
