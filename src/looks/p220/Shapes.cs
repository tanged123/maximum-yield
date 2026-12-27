using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Looks.P220;

/// <summary>
/// Swaps the shapes of the mod's coarsest parts for finer ones of the same size: wheels, engines, landing gear legs, tail tips
/// and the radar. The belly gets round wheel wells with a rubber seal, and each main leg a panel that closes its slot. The parts
/// themselves, and how they turn, retract and break off, stay the mod's.
/// </summary>
internal static class Shapes
{
    /// <summary>As model/export.py writes them.</summary>
    internal static readonly string[] Files = { "wheels.bin", "shapes.bin" };

    /// <summary>By the name of the part that gets it.</summary>
    private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

    /// <summary>What isn't a mesh yet, read in the background from the start.</summary>
    private static Task<Queue<(string part, Shape shape)>> reading;
    private static Part shapes;
    private static Look look;
    private static bool reported;

    internal static void Install(Harmony harmony, Look owner)
    {
        look = owner;
        shapes = new Part(owner, "shapes");
        string[] paths = Array.ConvertAll(Files, owner.At);
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(Shapes), nameof(AfterAwake)));
        harmony.Patch(Find.Method(typeof(WeaponManager), nameof(WeaponManager.UpdateColorables)), postfix: Find.Own(typeof(Shapes), nameof(AfterLoads)));
        reading = Task.Run(() => new Queue<(string, Shape)>(paths.SelectMany(path => Read(Reader.Open(path)))));
    }

    /// <summary>Makes one mesh a step, so that the first P220 doesn't hold up the game.</summary>
    internal static IEnumerable<bool> Steps()
    {
        while (!reading.IsCompleted) yield return false;
        while (MakeNext()) yield return true;
    }

    /// <summary>Everything that belongs to the aircraft, in the hangar and in flight alike.</summary>
    private static void AfterAwake(Aircraft __instance)
    {
        if (Ours(__instance)) shapes.Do(() =>
        {
            MeshFilter[] parts = __instance.GetComponentsInChildren<MeshFilter>(true);
            int changed = Change(parts);
            AddSeals(parts);
            if (!reported) look.Say($"shapes: {changed} parts changed");
            reported = true;
        });
    }

    /// <summary>The radar is a load like a weapon. The game comes here whenever it has hung loads on an aircraft.</summary>
    private static void AfterLoads(Aircraft ___aircraft, List<Renderer> ___skinnables)
    {
        if (___skinnables != null && ___aircraft != null && Ours(___aircraft)) shapes.Do(() => Change(Filters(___skinnables)));
    }

    private static bool Ours(Aircraft aircraft) => aircraft.name.StartsWith(PrimroseLook.Key, StringComparison.Ordinal);

    private static IEnumerable<MeshFilter> Filters(List<Renderer> renderers)
    {
        foreach (Renderer renderer in renderers)
            if (renderer != null && renderer.TryGetComponent(out MeshFilter filter))
                yield return filter;
    }

    private static int Change(IEnumerable<MeshFilter> filters)
    {
        while (MakeNext()) { }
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
    private static void AddSeals(MeshFilter[] parts)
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

    /// <summary>Makes one mesh. Returns false when all are there.</summary>
    private static bool MakeNext()
    {
        Queue<(string part, Shape shape)> left = reading.GetAwaiter().GetResult();
        if (left.Count == 0) return false;
        (string part, Shape shape) = left.Dequeue();
        meshes.Add(part, shape.Fill(new Mesh { name = "Looks P220 " + part }));
        return true;
    }

    /// <summary>Each shape has the name of its part, and the faces for each of the part's materials.</summary>
    private static List<(string part, Shape shape)> Read(Reader file)
    {
        var all = new List<(string, Shape)>();
        for (int left = file.Byte(); left > 0; left--)
        {
            string part = file.Text();
            Shape shape = Shape.ReadMixed(file, file.Short());
            shape.Corners = new ushort[file.Byte()][];
            for (int material = 0; material < shape.Corners.Length; material++) shape.Corners[material] = file.Corners();
            all.Add((part, shape));
        }
        file.End();
        return all;
    }
}
