using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UndertowModels;

/// <summary>
/// New hulls for the SH-52 and the MR-7. Undertow reads an aircraft's shape from models/&lt;name&gt;.utrefit when it registers the
/// aircraft, checks it part by part, and later cuts it where the hull breaks. It gets our file in the same form instead, with
/// our paint for it.
/// </summary>
internal static class Airframes
{
    private static readonly Dictionary<string, ModelFile> paint = new Dictionary<string, ModelFile>();
    private static MethodInfo parse;
    private static string folder;

    internal static void Install(Harmony harmony, Assembly undertow, string pluginFolder)
    {
        folder = Path.Combine(pluginFolder, "aircraft");
        Type refit = Patching.Type(undertow, "Undertow.Content.RuntimeMeshRefit");
        parse = Patching.Method(refit, "Parse");
        MethodInfo load = Patching.Method(refit, "Load"), map = Patching.Method(refit, "LiveryMap"), apply = Patching.Method(refit, "ApplyAircraft");
        harmony.Patch(load, prefix: Patching.Own(typeof(Airframes), nameof(OurShape)));
        harmony.Patch(map, prefix: Patching.Own(typeof(Airframes), nameof(OurPaint)));
        harmony.Patch(apply, postfix: Patching.Own(typeof(Airframes), nameof(Finish)));
    }

    private static bool OurShape(string path, ref object __result)
    {
        string name = Path.GetFileName(path), ours = Path.Combine(folder, name), sheets = Path.ChangeExtension(ours, ".bin");
        if (!File.Exists(ours) || !File.Exists(sheets)) return true;            // submarines, and aircraft we have no model for
        string key = "UT_" + Path.GetFileNameWithoutExtension(name);
        try
        {
            using FileStream paintFile = File.OpenRead(sheets), file = File.OpenRead(ours);
            ModelFile read = ModelFile.Read(paintFile);
            __result = parse.Invoke(null, new object[] { file });
            paint[key] = read;                                                  // only with the shape it belongs to
            return false;
        }
        catch (Exception e)
        {
            paint.Remove(key);
            Plugin.Once($"{key} keeps Undertow's model: {e}");
            return true;
        }
    }

    /// <summary>Undertow checks the size and drops all three sheets if one is missing. Ours are named like its own, since it
    /// tells its paint from a livery by the name.</summary>
    private static bool OurPaint(string key, string map, List<Object> allocated, ref Texture2D __result)
    {
        if (!paint.TryGetValue(key, out ModelFile file)) return true;
        __result = file.Texture(map == "albedo" ? "colour" : map == "mask" ? "mask" : "relief");
        __result.name = "UT_LiveryAtlas_" + key + "_" + map;
        __result.anisoLevel = 8;
        allocated.Add(__result);
        return false;
    }

    /// <summary>The windscreen isn't part of Undertow's file, so it is changed afterwards.</summary>
    private static void Finish(GameObject prefab, string unitKey, bool __result)
    {
        if (!paint.TryGetValue(unitKey, out ModelFile file)) return;
        paint.Remove(unitKey);
        if (!__result) return;
        try
        {
            int parts = 0;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("UT_", StringComparison.Ordinal) || !file.Shapes.ContainsKey(filter.name)) continue;
                filter.sharedMesh = file.Mesh(filter.name);
                parts++;
            }
            if (unitKey == "UT_Skua") LowerNoseWheels(prefab);
            Plugin.Log.LogInfo($"{unitKey}: new hull, {parts} window parts");
        }
        catch (Exception e)
        {
            Plugin.Once($"{unitKey} keeps Undertow's windows: {e}");
        }
    }

    /// <summary>
    /// The MR-7 rolls on the hidden landing gear of the aircraft it was made from. Undertow moves its own wheels as far as those
    /// have moved from their "UT_AxleRest" markers. The hidden nose wheel hangs 20 cm lower than the visible ones are drawn, so
    /// they floated above the runway. A marker that is 20 cm higher puts them on it, and the way the aircraft rolls is unchanged.
    /// </summary>
    private static void LowerNoseWheels(GameObject prefab)
    {
        const float gap = .2f;
        int found = 0;
        foreach (Transform part in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (!part.name.StartsWith("UT_AxleRest_Nose_", StringComparison.Ordinal)) continue;
            part.position += prefab.transform.up * gap;
            found++;
        }
        if (found != 2) Plugin.Once($"UT_Skua has {found} nose wheel markers instead of 2, so its nose wheels may not touch the ground.");
    }
}
