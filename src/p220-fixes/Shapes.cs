using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace P220Fixes;

/// <summary>
/// Swaps the shapes of the mod's coarsest parts for finer ones of the same size: wheels, engines, landing gear legs, tail tips
/// and the radar. The belly gets round wheel wells with a rubber seal, and each main leg a panel that closes its slot. The parts themselves, and how they turn, retract and break off, stay the mod's.
/// The hubs are painted on a free corner of our livery sheets, so without the new paint they are plain.
/// </summary>
internal static class Shapes
{
    private const string Key = "P220Primrose";

    /// <summary>The files to use, unpacked in the background from the start.</summary>
    private static readonly List<Task<byte[]>> unpacking = new List<Task<byte[]>>();
    private static Dictionary<string, Mesh> meshes;
    private static bool stopped, reported;

    internal static void Use(string file) => unpacking.Add(Task.Run(() => Data.Unpack(file)));

    /// <summary>Everything that belongs to the aircraft, in the hangar and in flight alike.</summary>
    [HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    [HarmonyPostfix]
    private static void AfterAwake(Aircraft __instance)
    {
        if (stopped || !Ours(__instance)) return;
        try
        {
            MeshFilter[] parts = __instance.GetComponentsInChildren<MeshFilter>(true);
            int changed = Change(parts);
            AddSeals(parts);
            if (!reported) Plugin.Log.LogInfo($"P220 shapes: {changed} parts changed");
            reported = true;
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    /// <summary>The radar is a load like a weapon. The game comes here whenever it has hung loads on an aircraft.</summary>
    [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.UpdateColorables))]
    [HarmonyPostfix]
    private static void AfterLoads(Aircraft ___aircraft, List<Renderer> ___skinnables)
    {
        if (stopped || ___skinnables == null || ___aircraft == null || !Ours(___aircraft)) return;
        try
        {
            Change(Filters(___skinnables));
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    private static bool Ours(Aircraft aircraft) => aircraft.name.StartsWith(Key, StringComparison.Ordinal);

    private static IEnumerable<MeshFilter> Filters(List<Renderer> renderers)
    {
        foreach (Renderer renderer in renderers)
            if (renderer != null && renderer.TryGetComponent(out MeshFilter filter))
                yield return filter;
    }

    internal static int Change(IEnumerable<MeshFilter> filters)
    {
        meshes ??= Build();
        int changed = 0;
        foreach (MeshFilter filter in filters)
        {
            if (!meshes.TryGetValue(filter.name, out Mesh mesh)) continue;
            Mesh old = filter.sharedMesh;
            // Another version of the mod may have other materials on a part, or the same ones in another order.
            if (old == null || old == mesh || old.subMeshCount != mesh.subMeshCount) continue;
            filter.sharedMesh = mesh;
            changed++;
        }
        return changed;
    }

    /// <summary>
    /// Hangs the seal of each wheel well under the belly, so that it stays with it when the aircraft breaks up.
    /// The belly has no dark material, so the seal wears the one of the leg on its side.
    /// </summary>
    internal static void AddSeals(MeshFilter[] parts)
    {
        foreach (string side in new[] { "L", "R" })
        {
            string name = "wheel_seal_" + side;
            if (!meshes.TryGetValue(name, out Mesh seal)) continue;
            MeshFilter belly = Array.Find(parts, p => p.name == "belly_A" + side), leg = Array.Find(parts, p => p.name == "gear_" + side);
            // Only around our own round well: the mod's is larger.
            if (belly == null || leg == null || !meshes.TryGetValue(belly.name, out Mesh ours) || belly.sharedMesh != ours || !leg.TryGetComponent(out Renderer worn)) continue;
            Material[] materials = worn.sharedMaterials;
            var added = new GameObject(name) { layer = belly.gameObject.layer };
            added.transform.SetParent(belly.transform, false);
            added.AddComponent<MeshFilter>().sharedMesh = seal;
            added.AddComponent<MeshRenderer>().sharedMaterial = materials[materials.Length - 1];
        }
    }

    private static void Stop(Exception problem)
    {
        stopped = true;
        Plugin.Report("shapes", problem);
    }

    private static Dictionary<string, Mesh> Build()
    {
        var built = new Dictionary<string, Mesh>();
        foreach (Task<byte[]> file in unpacking)
            foreach (Data.Model model in Data.ReadModels(file.GetAwaiter().GetResult()))
            {
                var mesh = new Mesh { name = "P220 Fixes " + model.Name, subMeshCount = model.Parts.Length };
                mesh.SetVertices(model.Points);
                mesh.SetNormals(model.Normals);
                mesh.SetUVs(0, model.Places);
                for (int part = 0; part < model.Parts.Length; part++) mesh.SetTriangles(model.Parts[part], part, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                built.Add(model.Name, mesh);
            }
        unpacking.Clear();
        return built;
    }
}
