using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace B52Looks;

/// <summary>
/// Swaps the mod's meshes for rounder ones of the same size. The parts themselves, and how they move and break off, stay the mod's.
///
/// The mod works out where each part's weight and lift are from the average of its mesh's points. Ours have more points where the
/// aircraft is round, so that average would move and the aircraft would fly differently. While the mod measures a part, the part
/// therefore gets its old mesh back (<see cref="Measured"/>). If the mod no longer measures in these places, no shape is changed.
/// </summary>
internal static class Shapes
{
    private const string Key = "B52", File = "shapes.bin";
    private const float Near = 0.2f;

    /// <summary>The methods of the mod that read a part's mesh.</summary>
    internal static readonly (string type, string method)[] Measuring = { ("B52Systems.AeroCentres", "Compute"), ("B52Systems.Structure", "Verts") };

    /// <summary>The mod's mesh that each of ours stands for.</summary>
    private static readonly Dictionary<Mesh, Mesh> originals = new Dictionary<Mesh, Mesh>();

    /// <summary>Ours, by the name of the mesh each replaces.</summary>
    private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

    /// <summary>What the meshes are made from. Null once all are made.</summary>
    private static Task<Data.Model[]> reading;
    private static bool stopped, reported;

    internal static void Start(Harmony harmony)
    {
        try
        {
            foreach ((string type, string method) in Measuring)
            {
                MethodInfo measuring = AccessTools.Method(AccessTools.TypeByName(type), method, new[] { typeof(AeroPart) })
                    ?? throw new MissingMethodException(type, method);
                harmony.Patch(measuring, new HarmonyMethod(typeof(Measured), nameof(Measured.Before)), finalizer: new HarmonyMethod(typeof(Measured), nameof(Measured.After)));
            }
            reading = Task.Run(() => Data.ReadModels(Data.Unpack(File)));
            harmony.PatchAll(typeof(Shapes));
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    /// <summary>Everything that belongs to the aircraft, in the hangar and in flight alike.</summary>
    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    [HarmonyPostfix]
    private static void AfterAwake(Aircraft __instance)
    {
        if (stopped || !__instance.name.StartsWith(Key, StringComparison.Ordinal)) return;
        try
        {
            int changed = Change(__instance.GetComponentsInChildren<MeshFilter>(true));
            if (!reported) Plugin.Log.LogInfo($"B-52J shapes: {changed} parts changed");
            reported = true;
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    internal static int Change(IEnumerable<MeshFilter> filters)
    {
        Finish();
        int changed = 0;
        foreach (MeshFilter filter in filters)
        {
            Mesh old = filter.sharedMesh;
            if (old == null || !meshes.TryGetValue(old.name, out Mesh mesh)) continue;
            // Another version of the mod may have other materials on a part, or turn or place its mesh in another way.
            if (old == mesh || old.subMeshCount != mesh.subMeshCount || !Alike(old.bounds, mesh.bounds)) continue;
            originals[mesh] = old;
            filter.sharedMesh = mesh;
            changed++;
        }
        return changed;
    }

    /// <summary>Whether two meshes fill the same box, give or take what the rounding adds.</summary>
    internal static bool Alike(Bounds a, Bounds b) => (a.min - b.min).magnitude < Near && (a.max - b.max).magnitude < Near;

    /// <summary>Gives a part its old meshes while the mod measures it.</summary>
    internal static class Measured
    {
        internal static void Before(AeroPart part, out List<(MeshFilter filter, Mesh ours)> __state)
        {
            __state = new List<(MeshFilter, Mesh)>();
            if (part == null) return;
            foreach (MeshFilter filter in Below(part))
            {
                Mesh ours = filter.sharedMesh;
                if (ours == null || !originals.TryGetValue(ours, out Mesh old)) continue;
                __state.Add((filter, ours));
                filter.sharedMesh = old;
            }
        }

        internal static void After(List<(MeshFilter filter, Mesh ours)> __state)
        {
            if (__state == null) return;
            foreach ((MeshFilter filter, Mesh ours) in __state) filter.sharedMesh = ours;
        }

        private static MeshFilter[] Below(AeroPart part) => part.GetComponentsInChildren<MeshFilter>(true);
    }

    private static void Stop(Exception problem)
    {
        stopped = true;
        Plugin.Report("shapes", problem);
    }

    /// <summary>Makes the meshes while a mission loads, one a step, so that the first aircraft doesn't hold up the game.</summary>
    internal static IEnumerable<bool> Steps()
    {
        while (reading != null && !reading.IsCompleted) yield return false;
        if (reading == null) yield break;
        foreach (Data.Model model in reading.GetAwaiter().GetResult())
        {
            Make(model);
            yield return true;
        }
        reading = null;
    }

    /// <summary>Makes the meshes that are still missing, if an aircraft appears earlier than that.</summary>
    private static void Finish()
    {
        if (reading == null) return;
        foreach (Data.Model model in reading.GetAwaiter().GetResult()) Make(model);
        reading = null;
    }

    private static void Make(Data.Model model)
    {
        if (meshes.ContainsKey(model.Name)) return;
        var mesh = new Mesh { name = "B52 Looks " + model.Name, subMeshCount = model.Parts.Length };
        mesh.SetVertices(model.Points);
        mesh.SetNormals(model.Normals);
        mesh.SetUVs(0, model.Places);
        for (int part = 0; part < model.Parts.Length; part++) mesh.SetTriangles(model.Parts[part], part, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        // Only the graphics card needs it: the mod measures its own.
        mesh.UploadMeshData(true);
        meshes.Add(model.Name, mesh);
    }
}
