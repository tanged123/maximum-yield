using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks;

/// <summary>
/// Shapes of ours in a cockpit. The game keeps two lists for each aircraft and shows only one of them: what is seen by who sits in it,
/// and what is seen by everybody else.
/// </summary>
internal static class Inside
{
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> insides = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");

    /// <summary>Hangs a shape on a part of the cockpit, drawn in the same way as one of the mod's.</summary>
    internal static Renderer Show(Mesh mesh, Material material, Transform under, Renderer like)
    {
        var shape = new GameObject(mesh.name) { layer = like.gameObject.layer };
        shape.transform.SetParent(under, false);
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shape.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = like.shadowCastingMode;
        renderer.enabled = like.enabled;
        return renderer;
    }

    /// <summary>Takes some shapes off the list of what is seen from inside, and puts others on it.</summary>
    internal static void Exchange(Aircraft aircraft, IEnumerable<Renderer> old, IEnumerable<Renderer> made) =>
        insides(aircraft) = insides(aircraft).Where(renderer => renderer != null).Except(old).Concat(made).ToArray();
}
