using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace StartupNotices;

/// <summary>
/// The C-31F transport packs its meshes into a smaller vertex layout while they still hold their old vertices.
/// Unity tries to convert those, cannot, and logs two errors per mesh, 282 in all. The mod then writes the packed
/// vertices itself, so nothing is wrong with the result. Here the old vertices are removed before the layout changes.
/// </summary>
internal static class TransportMeshes
{
    internal const string ModGuid = "local.c31f.heavytransport";

    internal static void Install(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(ModGuid, out var mod) || mod.Instance == null) return;
        var seal = mod.Instance.GetType().Assembly.GetType("C31Mod.RigidStream")?.GetMethod("Seal", AccessTools.all);
        if (seal == null)
        {
            Plugin.Log.LogInfo("This C-31F version packs its meshes differently. Left alone.");
            return;
        }
        harmony.Patch(seal, transpiler: new HarmonyMethod(typeof(TransportMeshes), nameof(UseSetLayout)));
    }

    internal static IEnumerable<CodeInstruction> UseSetLayout(IEnumerable<CodeInstruction> code)
    {
        var unity = AccessTools.Method(typeof(Mesh), nameof(Mesh.SetVertexBufferParams),
            new[] { typeof(int), typeof(VertexAttributeDescriptor[]) });
        return code.MethodReplacer(unity, AccessTools.Method(typeof(TransportMeshes), nameof(SetLayout)));
    }

    /// <summary>Same outcome as <see cref="Mesh.SetVertexBufferParams(int, VertexAttributeDescriptor[])"/> when every vertex is written afterwards.</summary>
    private static void SetLayout(Mesh mesh, int vertexCount, VertexAttributeDescriptor[] layout)
    {
        var format = mesh.indexFormat;
        var parts = Enumerable.Range(0, mesh.subMeshCount)
            .Select(i => (Shape: mesh.GetSubMesh(i), Indices: mesh.GetIndices(i))).ToArray();

        mesh.Clear(keepVertexLayout: false);
        mesh.indexFormat = format;
        mesh.SetVertexBufferParams(vertexCount, layout);
        mesh.subMeshCount = parts.Length;
        for (var i = 0; i < parts.Length; i++)
        {
            var (old, indices) = parts[i];
            mesh.SetIndices(indices, old.topology, i, calculateBounds: false);
            // The new vertices are not in yet, so keep the bounds Unity worked out from the old ones.
            var shape = mesh.GetSubMesh(i);
            shape.bounds = old.bounds;
            shape.firstVertex = old.firstVertex;
            shape.vertexCount = old.vertexCount;
            mesh.SetSubMesh(i, shape, MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
