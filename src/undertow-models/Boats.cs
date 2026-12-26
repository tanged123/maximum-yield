using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UndertowModels;

/// <summary>
/// New hulls for the Murmur, Scylla, Warden and Maelstrom. Undertow gets our shapes in the form of its own file, as with the
/// aircraft. The paint is one set of sheets on the material "&lt;boat&gt;_Skin", which the pieces of a broken boat share.
/// </summary>
internal static class Boats
{
    /// <summary>The shape in a boat's paint file that isn't drawn: its points are the new places of these parts.</summary>
    internal const string BadgePlaces = "Badge Places";
    internal static readonly string[] BadgeParts = { "Badge_Port", "Badge_Port_Right", "Badge_Port_Up", "Badge_Stbd", "Badge_Stbd_Right", "Badge_Stbd_Up" };

    /// <summary>Before the name of a torpedo tube's lid: three offsets that say how it opens. See lids() in model/submarines.py.</summary>
    internal const string Lid = "Lid ";

    private const string TheirPieces = "_BattleDamage_v057.glb", OurPieces = "_BattleDamage_v058.glb";
    private static readonly Dictionary<string, ModelFile> read = new Dictionary<string, ModelFile>();
    private static readonly Dictionary<string, Paint> painted = new Dictionary<string, Paint>();
    private static MethodInfo parse;
    private static FieldInfo panels, parts, inset, slide, aperture;
    private static string folder;

    private sealed class Paint
    {
        internal Texture2D Colour, Mask, Relief;
        internal readonly Dictionary<string, Vector3[]> Lids = new Dictionary<string, Vector3[]>();
    }

    internal static void Install(Harmony harmony, Assembly undertow, string pluginFolder)
    {
        folder = Path.Combine(pluginFolder, "boats");
        Type refit = Patching.Type(undertow, "Undertow.Content.RuntimeMeshRefit"), pieces = Patching.Type(undertow, "Undertow.Boss.K99BGlbLoader+DamagePack");
        parse = Patching.Method(refit, "Parse");
        MethodInfo load = Patching.Method(refit, "Load"), apply = Patching.Method(refit, "Apply");
        MethodInfo open = Patching.Method(pieces, "Open"), place = Patching.Method(pieces, "Place");
        Type fittings = Patching.Type(undertow, "Undertow.Content.BoatFittings"), panel = Patching.Type(undertow, "Undertow.Content.BoatFittings+Panel");
        MethodInfo bind = Patching.Method(fittings, "Bind");
        panels = Patching.Field(fittings, "panels");
        parts = Patching.Field(panel, "parts");
        inset = Patching.Field(panel, "inset");
        slide = Patching.Field(panel, "slide");
        aperture = Patching.Field(panel, "aperture");
        harmony.Patch(load, prefix: Patching.Own(typeof(Boats), nameof(OurShape)));
        harmony.Patch(apply, postfix: Patching.Own(typeof(Boats), nameof(Finish)));
        harmony.Patch(bind, postfix: Patching.Own(typeof(Boats), nameof(OpenLids)));
        harmony.Patch(open, prefix: Patching.Own(typeof(Boats), nameof(OurBrokenBoat)));
        harmony.Patch(place, postfix: Patching.Own(typeof(Boats), nameof(PaintPiece)));
    }

    private static bool OurShape(string path, ref object __result) => !ShapeFile.Swap(parse, folder, path, read, ref __result);

    private static void Finish(GameObject prefab, string key, bool __result)
    {
        if (!read.TryGetValue(key, out ModelFile file)) return;
        read.Remove(key);
        if (!__result) return;
        try
        {
            string boat = key.Substring(3);
            Transform model = prefab.transform.Find("UT_Model");
            Material skin = Skin(model, boat);
            var paint = new Paint { Colour = file.Texture("colour"), Mask = file.Texture("mask"), Relief = file.Texture("relief") };
            skin.SetTexture("_BaseColor", paint.Colour);                        // the game's hull shader has pictures under these names
            skin.SetTexture("_Metallic", paint.Mask);
            skin.SetTexture("_Normal", paint.Relief);
            foreach (KeyValuePair<string, ModelFile.Shape> shape in file.Shapes)
                if (shape.Key.StartsWith(Lid, StringComparison.Ordinal)) paint.Lids.Add(shape.Key.Substring(Lid.Length), shape.Value.Points);
            painted[boat] = paint;
            Vector3[] places = file.Shapes[BadgePlaces].Points;
            for (int i = 0; i < BadgeParts.Length; i++)
                (model.Find(BadgeParts[i]) ?? throw new MissingMemberException(key, BadgeParts[i])).localPosition = places[i];
            Plugin.Log.LogInfo($"{key}: new hull and paint");
        }
        catch (Exception e)
        {
            Plugin.Once($"{key} has our new hull, but not all of its paint: {e}");
        }
    }

    private static Material Skin(Transform model, string boat)
    {
        foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            foreach (Material material in renderer.sharedMaterials)
                if (material != null && material.name == boat + "_Skin")
                    foreach (string map in new[] { "_BaseColor", "_Metallic", "_Normal" })
                        if (!material.HasProperty(map)) throw new MissingFieldException(material.shader.name, map);
                        else if (map == "_Normal") return material;
        throw new MissingMemberException(boat, "the painted material");
    }

    /// <summary>The lids of the torpedo tubes slide under our round bow, and the torpedo leaves through the opening where it is now.</summary>
    private static void OpenLids(string key, object __result)
    {
        if (__result == null || !key.StartsWith("UT_", StringComparison.Ordinal) || !painted.TryGetValue(key.Substring(3), out Paint paint)) return;
        foreach (object panel in (IEnumerable)panels.GetValue(__result))
        {
            var leaf = (List<Transform>)parts.GetValue(panel);
            if (leaf.Count == 0 || !paint.Lids.TryGetValue(leaf[0].name.Replace("_LOD1", "").Replace("_LOD2", ""), out Vector3[] way)) continue;
            inset.SetValue(panel, way[0]);
            slide.SetValue(panel, way[1]);
            aperture.SetValue(panel, (Vector3)aperture.GetValue(panel) + way[2]);
        }
    }

    /// <summary>A boat with our hull breaks into pieces of our hull.</summary>
    private static void OurBrokenBoat(ref string file)
    {
        string name = Path.GetFileName(file);
        if (!name.EndsWith(TheirPieces, StringComparison.Ordinal)) return;
        string boat = name.Substring(0, name.Length - TheirPieces.Length), ours = Path.Combine(folder, boat + OurPieces);
        if (painted.ContainsKey(boat) && File.Exists(ours)) file = ours;
    }

    /// <summary>The pieces use the game's standard shader, and the sheets that the whole boat has already loaded.</summary>
    private static void PaintPiece(string key, GameObject __result)
    {
        int end = key.IndexOf('_');
        if (end < 0 || !painted.TryGetValue(key.Substring(0, end), out Paint paint)) return;
        foreach (Material material in __result.GetComponent<MeshRenderer>().sharedMaterials)
        {
            if (material.name != key.Substring(0, end) + "_Skin" || material.GetTexture("_BaseMap") == paint.Colour) continue;
            material.SetTexture("_BaseMap", paint.Colour);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_MetallicGlossMap", paint.Mask);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            ModelFile.AddRelief(material, paint.Relief);
        }
    }
}
