using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace BomberLooks;

/// <summary>
/// The B-1B Lancer. Its mod builds the aircraft in code, with meshes and liveries of its own instead of the game's, so it has
/// its own way in: the finished meshes are exchanged right after the mod has read them, and the pictures when it first mixes a livery.
/// </summary>
internal static class Lancer
{
    internal const string Mod = "local.b1b.lancer";
    internal const string Shapes = "b1b_shapes.bin", Relief = "b1b_relief.bin", Gloss = "b1b_gloss.bin";

    /// <summary>In the order of the mod's own list.</summary>
    internal static readonly string[] Liveries = { "b1b_dyess.bin", "b1b_dark.bin", "b1b_euro.bin", "b1b_white.bin" };

    internal static void Install(Harmony harmony, bool shapes)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Mod, out PluginInfo mod) || mod.Instance == null) return;
        try
        {
            Patch(harmony, mod.Instance.GetType().Assembly, shapes);
        }
        catch (Exception problem)
        {
            Plugin.Report("The B-1B's look", problem);
        }
    }

    internal static void Patch(Harmony harmony, Assembly mod, bool shapes)
    {
        harmony.Patch(Method(mod, "B1B.B1BLiveries", "CreatePalette"), postfix: new HarmonyMethod(typeof(Lancer), nameof(AfterPalette)));
        if (shapes) harmony.Patch(Method(mod, "B1B.B1BModel", "Load"), postfix: new HarmonyMethod(typeof(Lancer), nameof(AfterLoad)));
        if (shapes) harmony.Patch(Method(mod, "FleetBalance.FleetSeams+Builder", "Skin"), prefix: new HarmonyMethod(typeof(Lancer), nameof(BeforeSkin)));
    }

    private static MethodInfo Method(Assembly mod, string type, string name) =>
        AccessTools.Method(mod.GetType(type, true), name) ?? throw new MissingMethodException(type, name);

    /// <summary>The mod has made the material that every B-1B in this livery shares.</summary>
    internal static void AfterPalette(int index, Material __result)
    {
        try
        {
            // Without its own pictures the mod falls back to the first livery's material, which must keep the first livery.
            if (__result == null || index < 0 || index >= Liveries.Length || !__result.name.StartsWith($"B1B Airframe {index:00}", StringComparison.Ordinal)) return;
            if (Pictures.Ready(Liveries[index], linear: false) & Pictures.Ready(Relief, linear: true) & Pictures.Ready(Gloss, linear: true)) Paint(__result, index);
            else Pictures.Then(__result, () => Paint(__result, index));
        }
        catch (Exception problem)
        {
            Plugin.Report("The B-1B's paint", problem);
        }
    }

    private static void Paint(Material skin, int index)
    {
        if (skin == null) return;
        Texture2D paint = Pictures.Get(Liveries[index]);
        // The game's aircraft shader, and the names of the plain one that the mod falls back to.
        Set(skin, paint, "_Basecolor", "_Livery", "_BaseMap");
        Set(skin, Pictures.Get(Relief), "_Normal", "_BumpMap");
        Set(skin, Pictures.Get(Gloss), "_Metallic", "_MetallicGlossMap");
        Plugin.Log.LogInfo($"b1b paint: livery {index + 1} of {Liveries.Length}");
    }

    private static void Set(Material skin, Texture2D picture, params string[] names)
    {
        foreach (string name in names)
            if (skin.HasTexture(name)) skin.SetTexture(name, picture);
    }

    /// <summary>The mod has read its model, and no aircraft has been built from it yet.</summary>
    private static void AfterLoad(object __result)
    {
        try
        {
            Data.Replacement[] all = Data.ReadReplacements(Data.Unpack(Shapes));
            Dictionary<(string, string), Mesh> meshes = Meshes(__result);
            int changed = all.Count(one => meshes.TryGetValue((one.Group, one.Name), out Mesh mesh) && Change(mesh, one));
            Plugin.Log.LogInfo($"b1b shapes: {changed} of {all.Length} parts changed");
        }
        catch (Exception problem)
        {
            Plugin.Report("The B-1B's shapes", problem);
        }
    }

    /// <summary>The points that the mod's own meshes had, by mesh, for the faces it closes a break with.</summary>
    private static readonly Dictionary<Mesh, Vector3[]> originals = new();

    /// <summary>
    /// The mod closes the gap where a part breaks off with a flat face, whose corners it picks from the part by their number.
    /// Our parts number their points differently, but the original corners are all still there, so the mod gets its own list.
    /// </summary>
    private static bool BeforeSkin(int id, string key, string name, int expected, Renderer[] ___meshes, Dictionary<string, AeroPart> ___parts, Dictionary<int, Vector3[]> ___positions)
    {
        if (!___parts.TryGetValue(key, out AeroPart owner)) return true;
        foreach (Renderer renderer in ___meshes)
        {
            if (renderer.name != name || renderer.GetComponentInParent<AeroPart>(true) != owner) continue;
            Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || !originals.TryGetValue(mesh, out Vector3[] points) || points.Length != expected) continue;
            Matrix4x4 place = owner.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            ___positions.Add(id, Array.ConvertAll(points, point => place.MultiplyPoint3x4(point)));
            return false;
        }
        return true;
    }

    /// <summary>The mod's meshes, by the group they belong to and their name. Its colliders use the same names in a group of their own.</summary>
    internal static Dictionary<(string, string), Mesh> Meshes(object model)
    {
        var found = new Dictionary<(string, string), Mesh>();
        foreach (DictionaryEntry group in (IDictionary)AccessTools.Field(model.GetType(), "Actors").GetValue(model))
            foreach (KeyValuePair<string, Mesh> part in (Dictionary<string, Mesh>)AccessTools.Method(group.Value.GetType(), "MeshesByName").Invoke(group.Value, null))
                found[((string)group.Key, part.Key)] = part.Value;
        return found;
    }

    private static bool Change(Mesh mesh, Data.Replacement ours)
    {
        // Another version of the mod may have changed the part.
        if (mesh == null || !mesh.isReadable || mesh.vertexCount != ours.Before || mesh.blendShapeCount != ours.Bends.Length) return false;
        originals[mesh] = mesh.vertices;
        mesh.ClearBlendShapes();
        mesh.Clear();
        mesh.SetVertices(ours.Points);
        mesh.SetNormals(ours.Normals);
        mesh.SetUVs(0, ours.Places);
        mesh.SetTriangles(ours.Faces, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (ours.Bends.Length == 0) return true;
        // The nozzles open and close as one bone with a shape that bends, as the mod sets them up.
        mesh.bindposes = new[] { Matrix4x4.identity };
        mesh.boneWeights = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, ours.Points.Length).ToArray();
        foreach ((string name, Vector3[] moves) in ours.Bends) mesh.AddBlendShapeFrame(name, 100f, moves, null, null);
        return true;
    }
}
