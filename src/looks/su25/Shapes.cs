using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Looks.Su25;

/// <summary>Swaps the hull's shapes for rounder ones in the same places, and closes the ladder's open holes with the mod's own covers.</summary>
internal static class Shapes
{
    /// <summary>What the mod wears on its outside. Its cockpit is left alone.</summary>
    internal const string Outside = "Su25Exterior";

    /// <summary>What model/cut.py wrote: whole shapes that go into the mod's own parts, and the pieces for <see cref="Breakup"/>.</summary>
    internal static readonly string[] Files = { "hull.bin" };

    private static readonly string[] covers = { "Ladder", "LadderExtract", "Step" };

    private static ModelFile hull;

    internal static List<Model> All => hull.All;

    internal static void Install(Look look) => hull = new ModelFile(look.At(Files[0]), "Su-25");

    internal static IEnumerable<bool> Steps() => hull.Steps();

    internal static string Change(Aircraft aircraft)
    {
        Dictionary<string, Mesh> meshes = All.Where(model => model.Part == Breakup.Whole).ToDictionary(model => model.Name, model => model.Mesh);
        Transform outside = aircraft.transform.Find(Outside);
        if (outside == null) return "the mod's outside is missing, nothing changed";
        int changed = 0, closed = 0;
        foreach (MeshFilter filter in outside.GetComponentsInChildren<MeshFilter>(true))
        {
            if (covers.Contains(filter.name))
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
