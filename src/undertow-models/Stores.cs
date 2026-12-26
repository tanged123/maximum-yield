using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UndertowModels;

/// <summary>
/// Torpedoes, depth charges, missiles and decoys: Undertow's own shapes with round shading, and finer paint with relief from
/// stores/. If a file is missing or doesn't read, that weapon keeps the mod's paint.
/// </summary>
internal static class Stores
{
    private const string Builder = "Undertow.Content.StrategicRuntimeMeshBuilder", Art = "Undertow.StoreArt.";

    private static FieldInfo points, triangles, normals;
    private static string folder, openId;
    private static ModelFile open;

    internal static void Install(Harmony harmony, Assembly undertow, string pluginFolder)
    {
        folder = Path.Combine(pluginFolder, "stores");
        Type builder = Patching.Type(undertow, Builder), part = Patching.Type(undertow, "Undertow.Content.StrategicMeshPart");
        points = Patching.Field(part, "Verts");
        triangles = Patching.Field(part, "Tris");
        normals = Patching.Field(part, "CornerNormals");
        MethodInfo mesh = Patching.Method(builder, "MakeMesh"), texture = Patching.Method(builder, "LoadTexture"), material = Patching.Method(builder, "MakeMaterial");
        harmony.Patch(mesh, prefix: Patching.Own(typeof(Stores), nameof(RoundShading)), postfix: Patching.Own(typeof(Stores), nameof(Tangents)));
        harmony.Patch(texture, prefix: Patching.Own(typeof(Stores), nameof(FinerPaint)));
        harmony.Patch(material, postfix: Patching.Own(typeof(Stores), nameof(Relief)));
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
            Plugin.Once("A weapon keeps Undertow's flat shading: " + e);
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
            Plugin.Once($"No finer paint for {id}: {path} is missing");
            return null;
        }
        using FileStream file = File.OpenRead(path);
        return open = ModelFile.Read(file);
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
            Plugin.Once($"No finer paint for {id}: {e}");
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
            Plugin.Once($"No relief for {id}: {e}");
        }
        finally
        {
            open = null;                                     // the sheets are with Unity now
            openId = null;
        }
    }
}
