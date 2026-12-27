using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace MacmillanLooks;

/// <summary>
/// The Macmillan mods build their aircraft in code, all in the same way: they read a model with meshes of its own, and mix one material
/// for each livery. The meshes are exchanged right after the mod has read them, and the pictures when it first mixes a livery.
/// Every mod carries its own copy of that code, so the patches find their aircraft by the assembly they are called from.
/// </summary>
internal static class Look
{
    private static readonly Dictionary<Assembly, Jet> jets = new Dictionary<Assembly, Jet>();

    internal static void Install(Harmony harmony, Jet jet)
    {
        if (!Chainloader.PluginInfos.TryGetValue(jet.Mod, out PluginInfo mod) || mod.Instance == null) return;
        try
        {
            Patch(harmony, mod.Instance.GetType().Assembly, jet);
        }
        catch (Exception problem)
        {
            Plugin.Report($"The {jet.Name}'s look", problem);
        }
    }

    internal static void Patch(Harmony harmony, Assembly mod, Jet jet)
    {
        MethodInfo paint = Method(mod, jet.Paint, "CreatePalette");
        jets[mod] = jet;
        if (jet.Model != null)
        {
            // Both are looked up first: with new shapes, but without the last step, a broken aircraft would show faces at random.
            MethodInfo load = Method(mod, jet.Model, "Load"), skin = Method(mod, "FleetBalance.FleetSeams+Builder", "Skin");
            harmony.Patch(skin, prefix: new HarmonyMethod(typeof(Look), nameof(BeforeSkin)));
            harmony.Patch(load, postfix: new HarmonyMethod(typeof(Look), nameof(AfterLoad)));
        }
        harmony.Patch(paint, postfix: new HarmonyMethod(typeof(Look), nameof(AfterPalette)));
    }

    private static MethodInfo Method(Assembly mod, string type, string name) =>
        AccessTools.Method(mod.GetType(type, true), name) ?? throw new MissingMethodException(type, name);

    /// <summary>The mod has made the material that every aircraft in this livery shares.</summary>
    internal static void AfterPalette(int index, Material __result, MethodBase __originalMethod)
    {
        Jet jet = jets[__originalMethod.DeclaringType.Assembly];
        try
        {
            // Without its own pictures the mod falls back to the first livery's material, which must keep the first livery.
            if (__result == null || index < 0 || index >= jet.Liveries.Length || !__result.name.StartsWith(jet.Liveries[index].material, StringComparison.Ordinal)) return;
            if (Pictures.Ready(jet.Liveries[index].picture, linear: false) & Pictures.Ready(jet.Relief, linear: true) & Pictures.Ready(jet.Gloss, linear: true)) Paint(jet, __result, index);
            else Pictures.Then(__result, () => Paint(jet, __result, index));
        }
        catch (Exception problem)
        {
            Plugin.Report($"The {jet.Name}'s paint", problem);
        }
    }

    private static void Paint(Jet jet, Material skin, int index)
    {
        if (skin == null) return;
        // The game's aircraft shader, and the names of the plain one that the mod falls back to.
        Set(skin, Pictures.Get(jet.Liveries[index].picture), "_Basecolor", "_Livery", "_BaseMap");
        Set(skin, Pictures.Get(jet.Relief), "_Normal", "_BumpMap");
        Set(skin, Pictures.Get(jet.Gloss), "_Metallic", "_MetallicGlossMap");
        Plugin.Log.LogInfo($"{jet.Name} paint: livery {index + 1} of {jet.Liveries.Length}");
    }

    private static void Set(Material skin, Texture2D picture, params string[] names)
    {
        foreach (string name in names)
            if (skin.HasTexture(name)) skin.SetTexture(name, picture);
    }

    /// <summary>The mod has read its model, and no aircraft has been built from it yet.</summary>
    private static void AfterLoad(object __result, MethodBase __originalMethod)
    {
        Jet jet = jets[__originalMethod.DeclaringType.Assembly];
        try
        {
            Data.Part[] all = Data.ReadParts(jet.Shapes);
            Dictionary<(string, string), Mesh> meshes = Meshes(__result);
            // Neighbouring parts meet in curved edges, so new and old ones don't go together: another version of the mod keeps all of its own.
            Data.Part other = all.FirstOrDefault(one => !meshes.TryGetValue((one.Group, one.Name), out Mesh mesh) || !Fits(mesh, one));
            if (other != null)
            {
                Plugin.Log.LogWarning($"{jet.Name} shapes: {other.Name} is not the one these were made for, so the mod's own shapes stay");
                return;
            }
            foreach (Data.Part one in all) Change(meshes[(one.Group, one.Name)], one);
            Plugin.Log.LogInfo($"{jet.Name} shapes: {all.Length} parts changed");
        }
        catch (Exception problem)
        {
            Plugin.Report($"The {jet.Name}'s shapes", problem);
        }
    }

    /// <summary>The points that the mod's own meshes had, by mesh, for the faces it closes a break with.</summary>
    private static readonly Dictionary<Mesh, Vector3[]> originals = new Dictionary<Mesh, Vector3[]>();

    /// <summary>
    /// The mod closes the gap where a part breaks off with a flat face, whose corners it picks from the part by their number.
    /// Our parts number their points differently, but the original corners are all still there, so the mod gets its own list.
    /// </summary>
    private static bool BeforeSkin(int id, string key, string name, int expected, Renderer[] ___meshes, Dictionary<string, AeroPart> ___parts, Dictionary<int, Vector3[]> ___positions)
    {
        try
        {
            if (!___parts.TryGetValue(key, out AeroPart owner)) return true;
            foreach (Renderer renderer in ___meshes)
            {
                if (renderer.name != name || renderer.GetComponentInParent<AeroPart>(true) != owner || !renderer.TryGetComponent(out MeshFilter filter)) continue;
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || !originals.TryGetValue(mesh, out Vector3[] points) || points.Length != expected) continue;
                Matrix4x4 place = owner.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                ___positions[id] = Array.ConvertAll(points, point => place.MultiplyPoint3x4(point));
                return false;
            }
        }
        catch (Exception problem)
        {
            // The mod then finds that the part isn't its own, and leaves the closing faces out.
            Plugin.Report("The faces that close a break", problem);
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

    private static bool Fits(Mesh mesh, Data.Part ours) => mesh != null && mesh.isReadable && mesh.vertexCount == ours.Before && mesh.blendShapeCount == 0;

    private static void Change(Mesh mesh, Data.Part ours)
    {
        originals[mesh] = mesh.vertices;
        mesh.Clear();
        mesh.SetVertices(ours.Points);
        mesh.SetNormals(ours.Normals);
        mesh.SetUVs(0, ours.Places);
        mesh.SetTriangles(ours.Faces, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }
}
