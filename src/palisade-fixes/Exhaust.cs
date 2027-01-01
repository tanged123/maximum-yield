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
/// Plain exhausts. The mod has rows of chrome-like slats, with dark plates of uneven length behind them. Here each engine has one wide, flat mouth
/// of dull metal under a pointed lip, and a stain that fades backwards is painted over the tiles behind it.
/// </summary>
internal static class Exhaust
{
    private const int Shapes = 10; // eight engines and the splitters of both sides
    private static readonly string[] metals = { "Titanium", "Cermet", "Ducts" }; // the mod's materials, in the order of our file
    private const int Map = 2048, Wide = 768, High = 512, FromBottom = 1280, Mips = 7; // the painted area; smaller mips don't divide into whole blocks
    private static readonly FieldInfo name = Mod.Field("Assets+Shape", "name"), materials = Mod.Field("Assets+Shape", "materials"),
        regular = Mod.Field("Assets+Shape", "regular"), center = Mod.Field("Assets+Shape", "center"), paint = Mod.Field("Assets", "Paint");
    private static readonly Dictionary<Material, Material> dull = new();
    private static Dictionary<string, Shape> shapes;

    private sealed class Shape
    {
        internal Vector3[] at, normals;
        internal Vector2[] map;
        internal int[][] triangles; // one list for each of the metals
    }

    /// <summary>Both files are fitted to the mod's hull and paint, so they aren't in this repository.</summary>
    private static BinaryReader Open(string file) =>
        new(new DeflateStream(File.OpenRead(Path.Combine(Path.GetDirectoryName(typeof(Exhaust).Assembly.Location), file)), CompressionMode.Decompress));

    internal static void Install(Harmony harmony)
    {
        using (Open("Exhaust.paint")) { }
        shapes = ReadShapes();
        harmony.Patch(Mod.Method("Assets", "ReadShape"), postfix: new HarmonyMethod(typeof(Exhaust), nameof(AfterShape)));
        harmony.Patch(Mod.Method("Assets", "Load"), postfix: new HarmonyMethod(typeof(Exhaust), nameof(AfterLoad)));
    }

    // ---------- the metal ----------

    private static Dictionary<string, Shape> ReadShapes()
    {
        var read = new Dictionary<string, Shape>();
        using BinaryReader file = Open("Exhaust.shapes");
        for (int left = file.ReadInt32(); left > 0; left--)
        {
            string called = System.Text.Encoding.UTF8.GetString(file.ReadBytes(file.ReadInt32()));
            int corners = file.ReadInt32();
            var shape = new Shape { at = new Vector3[corners], normals = new Vector3[corners], map = new Vector2[corners] };
            for (int i = 0; i < corners; i++)
            {
                shape.at[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                shape.normals[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                shape.map[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            }
            shape.triangles = metals.Select(_ => Enumerable.Range(0, file.ReadInt32()).Select(__ => file.ReadInt32()).ToArray()).ToArray();
            read[called] = shape;
        }
        if (read.Count != Shapes) throw new InvalidDataException($"Exhaust.shapes has {read.Count} shapes instead of {Shapes}");
        return read;
    }

    private static void AfterShape(object __result)
    {
        var called = (string)name.GetValue(__result);
        if (!shapes.TryGetValue(called, out Shape ours)) return;
        try
        {
            Material[] theirs = (Material[])materials.GetValue(__result), made = metals.Select(m => Dull(theirs.First(t => t.name.EndsWith(m)))).ToArray();
            var mesh = (Mesh)regular.GetValue(__result);
            var middle = (Vector3)center.GetValue(__result); // the mod's corners count from there
            mesh.Clear();
            mesh.vertices = ours.at.Select(v => v - middle).ToArray();
            mesh.normals = ours.normals;
            mesh.uv = ours.map;
            mesh.subMeshCount = metals.Length;
            for (int i = 0; i < metals.Length; i++) mesh.SetTriangles(ours.triangles[i], i, calculateBounds: false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            materials.SetValue(__result, made);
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

    // ---------- the stain ----------

    private static void AfterLoad()
    {
        try
        {
            var maps = (IDictionary)paint.GetValue(null);
            using var file = Open("Exhaust.paint");
            foreach (string side in new[] { "S", "P" })
                foreach (string kind in new[] { "b", "m" })
                    Stain(maps[$"Shoulder_{side}_{kind}"] as Texture2D, file.ReadBytes(Size), linear: kind == "m");
            Plugin.Log.LogInfo("AC-91 Palisade: new exhausts and their heat stain are on.");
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
