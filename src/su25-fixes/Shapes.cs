using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Su25Fixes;

/// <summary>Swaps the hull's shapes for rounder ones in the same places, and closes the ladder's open holes with the mod's own covers.</summary>
internal static class Shapes
{
    /// <summary>What the mod wears on its outside. Its cockpit is left alone.</summary>
    internal const string Outside = "Su25Exterior";

    private static readonly string[] Covers = { "Ladder", "LadderExtract", "Step" };

    private static Task<byte[]> unpacking;
    private static (Data.Model model, Mesh mesh)[] all;

    /// <summary>What model/cut.py wrote: whole shapes that go into the mod's own parts, and the pieces for Breakup.</summary>
    internal static (Data.Model model, Mesh mesh)[] All
    {
        get
        {
            all ??= Data.ReadModels(unpacking.GetAwaiter().GetResult()).Select(model => (model, model.Build())).ToArray();
            unpacking = null;
            return all;
        }
    }

    /// <summary>Unpacks in the background from the start, so the first Su-25 doesn't wait for it.</summary>
    internal static void Prepare() => unpacking = Task.Run(() => Data.Unpack("hull.bin"));

    internal static string Change(Aircraft aircraft)
    {
        Dictionary<string, Mesh> meshes = All.Where(shape => shape.model.Part == Breakup.Whole).ToDictionary(shape => shape.model.Name, shape => shape.mesh);
        Transform outside = aircraft.transform.Find(Outside);
        if (outside == null) return "the mod's outside is missing, nothing changed";
        int changed = 0, closed = 0;
        foreach (MeshFilter filter in outside.GetComponentsInChildren<MeshFilter>(true))
        {
            if (Covers.Contains(filter.name))
            {
                filter.gameObject.SetActive(true);
                closed++;
            }
            if (!meshes.TryGetValue(filter.name, out Mesh mesh) || filter.sharedMesh == null || filter.sharedMesh.subMeshCount != 1) continue;
            filter.sharedMesh = mesh;
            changed++;
        }
        return $"{changed} parts changed, {closed} covers closed";
    }
}
