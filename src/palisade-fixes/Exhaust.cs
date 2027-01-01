using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// Exhausts of dull, heat-stained metal. The mod has chrome-like slats, and behind each engine eight dark plates of uneven length. The plates go,
/// and a stain that fades backwards is painted over the tiles below them.
/// </summary>
internal static class Exhaust
{
    private const int PlatesPerNozzle = 8, PlateTriangles = 14;
    private const int Map = 2048, Wide = 768, High = 512, FromBottom = 1280, Mips = 7; // the painted area; smaller mips don't divide into whole blocks
    private static readonly FieldInfo name = Mod.Field("Assets+Shape", "name"), materials = Mod.Field("Assets+Shape", "materials"),
        regular = Mod.Field("Assets+Shape", "regular"), torn = Mod.Field("Assets+Shape", "torn"), paint = Mod.Field("Assets", "Paint");
    private static readonly Dictionary<Material, Material> dull = new();

    /// <summary>The stain is made from the mod's own paint, so it isn't in this repository.</summary>
    private static string PaintFile => Path.Combine(Path.GetDirectoryName(typeof(Exhaust).Assembly.Location), "Exhaust.paint");

    internal static void Install(Harmony harmony)
    {
        if (!File.Exists(PaintFile)) throw new FileNotFoundException("Exhaust.paint belongs beside the plugin.");
        harmony.Patch(Mod.Method("Assets", "ReadShape"), postfix: new HarmonyMethod(typeof(Exhaust), nameof(AfterShape)));
        harmony.Patch(Mod.Method("Assets", "Load"), postfix: new HarmonyMethod(typeof(Exhaust), nameof(AfterLoad)));
    }

    // ---------- the metal ----------

    private static void AfterShape(object __result)
    {
        var called = (string)name.GetValue(__result);
        bool nozzle = called.EndsWith("nozzle");
        if (!nozzle && !called.EndsWith("Exhaust ducts")) return;
        try
        {
            var all = (Material[])materials.GetValue(__result);
            if (nozzle) RemovePlates(called, (Mesh)regular.GetValue(__result), (Mesh)torn.GetValue(__result), all);
            for (int i = 0; i < all.Length; i++) all[i] = Dull(all[i]);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"The AC-91's {called} keeps its author's look: {e}");
        }
    }

    private static Material Dull(Material shiny)
    {
        if (shiny == null || !(shiny.name.EndsWith("Titanium") || shiny.name.EndsWith("Cermet"))) return shiny;
        if (dull.TryGetValue(shiny, out Material known)) return known;
        Color color = shiny.GetColor("_BaseColor") * 0.8f; // the color is gamma, so this is 0.6 of the light
        color.a = 1f;
        var made = new Material(shiny) { name = shiny.name + ", heat-stained" };
        made.SetColor("_BaseColor", color);
        made.SetFloat("_Metallic", 0.35f);
        made.SetFloat("_Smoothness", 0.32f);
        return dull[shiny] = made;
    }

    private static void RemovePlates(string called, Mesh whole, Mesh broken, Material[] all)
    {
        Vector3[] at = whole.vertices;
        var kept = new Dictionary<int, int[]>();
        int plates = 0;
        for (int i = 0; i < whole.subMeshCount; i++)
        {
            if (!(all[i].name.EndsWith("Seals") || all[i].name.EndsWith("Cermet"))) continue;
            kept[i] = WithoutPlates(at, whole.GetTriangles(i), ref plates);
        }
        if (plates != PlatesPerNozzle) throw new InvalidDataException($"{plates} plates instead of {PlatesPerNozzle}");
        foreach (KeyValuePair<int, int[]> one in kept)
        {
            whole.SetTriangles(one.Value, one.Key, calculateBounds: false);
            if (broken != null) broken.SetTriangles(one.Value, one.Key, calculateBounds: false);
        }
    }

    /// <summary>A plate is a piece of its own with 14 triangles. Corners at the same place belong together.</summary>
    internal static int[] WithoutPlates(Vector3[] at, int[] triangles, ref int plates)
    {
        var first = new Dictionary<(int, int, int), int>();
        var parent = new Dictionary<int, int>();
        int Corner(int i)
        {
            var place = ((int)Math.Round(at[i].x * 1000f), (int)Math.Round(at[i].y * 1000f), (int)Math.Round(at[i].z * 1000f));
            if (!first.TryGetValue(place, out int same)) { first[place] = same = i; parent[i] = i; }
            return same;
        }
        int Root(int i)
        {
            while (parent[i] != i) i = parent[i] = parent[parent[i]];
            return i;
        }
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = Root(Corner(triangles[i]));
            parent[Root(Corner(triangles[i + 1]))] = a;
            parent[Root(Corner(triangles[i + 2]))] = a;
        }
        var pieces = Enumerable.Range(0, triangles.Length / 3).GroupBy(t => Root(Corner(triangles[t * 3]))).ToList();
        plates += pieces.Count(p => p.Count() == PlateTriangles);
        return pieces.Where(p => p.Count() != PlateTriangles).SelectMany(p => p).SelectMany(t => new[] { triangles[t * 3], triangles[t * 3 + 1], triangles[t * 3 + 2] }).ToArray();
    }

    // ---------- the stain ----------

    private static void AfterLoad()
    {
        try
        {
            var maps = (IDictionary)paint.GetValue(null);
            using var file = new BinaryReader(new DeflateStream(File.OpenRead(PaintFile), CompressionMode.Decompress));
            foreach (string side in new[] { "S", "P" })
                foreach (string kind in new[] { "b", "m" })
                    Stain(maps[$"Shoulder_{side}_{kind}"] as Texture2D, file.ReadBytes(Size), linear: kind == "m");
            Plugin.Log.LogInfo("AC-91 Palisade: its exhausts are heat-stained.");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"The AC-91's exhausts get no stain: {e}");
        }
    }

    internal static int Size => Enumerable.Range(0, Mips).Sum(i => (Wide >> i) * (High >> i)); // BC7 takes a byte per point

    private static void Stain(Texture2D map, byte[] data, bool linear)
    {
        if (map == null) return; // a game without graphics
        if (data.Length != Size) throw new EndOfStreamException("Exhaust.paint is too short");
        if (map.width > Map) throw new InvalidDataException("the mod's MaximumTextureSize is above 2048");
        // A mod's setting can also halve the map: then our larger mips have no place in it.
        int skip = 0;
        while (Map >> skip > map.width) skip++;
        var ours = new Texture2D(Wide, High, TextureFormat.BC7, Mips, linear);
        ours.LoadRawTextureData(data);
        ours.Apply(updateMipmaps: false, makeNoLongerReadable: true);
        for (int mip = skip; mip < Mips; mip++)
            Graphics.CopyTexture(ours, 0, mip, 0, 0, Wide >> mip, High >> mip, map, 0, mip - skip, 0, FromBottom >> mip);
        UnityEngine.Object.Destroy(ours);
    }
}
