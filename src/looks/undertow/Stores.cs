using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Undertow;

/// <summary>
/// Torpedoes, depth charges, missiles and decoys: Undertow's own shapes with round shading, and finer paint with relief from
/// stores/. If a file is missing or doesn't read, that weapon keeps the mod's paint.
/// </summary>
internal static class Stores
{
    private const string Builder = "Undertow.Content.StrategicRuntimeMeshBuilder", Art = "Undertow.StoreArt.";

    private static FieldInfo points, triangles, normals;
    private static UndertowLook look;
    private static string folder, openId;
    private static ModelFile open;

    internal static void Install(Harmony harmony, Assembly undertow, UndertowLook owner)
    {
        look = owner;
        folder = look.At("stores");
        Type builder = Find.Type(undertow, Builder), part = Find.Type(undertow, "Undertow.Content.StrategicMeshPart");
        points = Find.Field(part, "Verts");
        triangles = Find.Field(part, "Tris");
        normals = Find.Field(part, "CornerNormals");
        MethodInfo mesh = Find.Method(builder, "MakeMesh"), texture = Find.Method(builder, "LoadTexture"), material = Find.Method(builder, "MakeMaterial");
        harmony.Patch(mesh, prefix: Find.Own(typeof(Stores), nameof(RoundShading)), postfix: Find.Own(typeof(Stores), nameof(Tangents)));
        harmony.Patch(texture, prefix: Find.Own(typeof(Stores), nameof(FinerPaint)));
        harmony.Patch(material, postfix: Find.Own(typeof(Stores), nameof(Relief)));
    }

    /// <summary>The weapon and the kind of sheet in one of the mod's resource names, such as "Undertow.StoreArt.st_lt324_albedo.png".</summary>
    internal static bool Split(string resource, out string id, out string sheet)
    {
        id = sheet = null;
        if (!resource.StartsWith(Art, StringComparison.Ordinal)) return false;
        string name = resource.Substring(Art.Length);
        foreach ((string ending, string ours) in new[] { ("_albedo.png", "colour"), ("_mask.png", "mask") })
        {
            if (!name.EndsWith(ending, StringComparison.Ordinal)) continue;
            id = name.Substring(0, name.Length - ending.Length);
            sheet = ours;
            return true;
        }
        return false;
    }

    private static void RoundShading(object part)
    {
        try
        {
            normals.SetValue(part, SmoothNormals.Of((Vector3[])points.GetValue(part), (int[])triangles.GetValue(part), (Vector3[])normals.GetValue(part)));
        }
        catch (Exception e)
        {
            look.Once("A weapon keeps Undertow's flat shading: " + e);
        }
    }

    private static void Tangents(Mesh __result) => __result.RecalculateTangents();

    private static ModelFile Open(string id)
    {
        if (openId == id) return open;
        openId = id;
        open = null;
        string path = Path.Combine(folder, id + ".bin");
        if (!File.Exists(path))
        {
            look.Once($"No finer paint for {id}: {path} is missing");
            return null;
        }
        return open = ModelFile.Read(Reader.Open(path));
    }

    private static bool FinerPaint(string resource, ref Texture2D __result)
    {
        if (!Split(resource, out string id, out string sheet)) return true;
        try
        {
            ModelFile file = Open(id);
            if (file == null) return true;
            __result = file.Texture(sheet);
            return false;
        }
        catch (Exception e)
        {
            look.Once($"No finer paint for {id}: {e}");
            open = null;
            return true;
        }
    }

    private static void Relief(string id, Material __result)
    {
        try
        {
            ModelFile file = Open(id);
            if (file == null || __result == null) return;
            // The content pack's own shader may have no relief.
            if (!__result.HasProperty("_BumpMap")) __result.shader = ModelFile.Lit();
            ModelFile.AddRelief(__result, file.Texture("relief"));
        }
        catch (Exception e)
        {
            look.Once($"No relief for {id}: {e}");
        }
        finally
        {
            open = null;                                     // the sheets are with Unity now
            openId = null;
        }
    }
}
