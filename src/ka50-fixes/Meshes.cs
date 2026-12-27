using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ka50Fixes;

/// <summary>
/// Makes the Ka-50's models smaller while the mod builds them. The mod gives each of them tangents, which only relief maps use
/// and it has none, and 4-byte triangle corners, which only models of more than 65,535 points need. Nothing visible changes.
/// </summary>
internal static class Meshes
{
    /// <summary>The most points that 2-byte triangle corners can tell apart.</summary>
    private const int ShortLimit = 65535;

    private static readonly MethodInfo Tangents = AccessTools.DeclaredMethod(typeof(Mesh), nameof(Mesh.RecalculateTangents), Type.EmptyTypes);

    private static bool replaced;

    /// <summary>Returns what is missing in the mod, or null when its models will be made smaller.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        Type plugin = mod.GetType("BlackShark.Plugin");
        MethodInfo load = plugin == null ? null : AccessTools.DeclaredMethod(plugin, "LoadGeometry", Type.EmptyTypes);
        if (load == null) return "no LoadGeometry";
        replaced = false;
        harmony.Patch(load, transpiler: new HarmonyMethod(typeof(Meshes), nameof(WithoutTangents)));
        return replaced ? null : "models are built differently";
    }

    /// <summary>Leaves the method as it is when it isn't the known one. An exception here would block every later patch of it.</summary>
    private static IEnumerable<CodeInstruction> WithoutTangents(IEnumerable<CodeInstruction> instructions)
    {
        var codes = new List<CodeInstruction>(instructions);
        List<CodeInstruction> calls = codes.FindAll(code => code.Calls(Tangents));
        if (calls.Count != 1) return codes;
        calls[0].opcode = OpCodes.Call;
        calls[0].operand = AccessTools.DeclaredMethod(typeof(Meshes), nameof(Compact));
        replaced = true;
        return codes;
    }

    /// <summary>Runs in place of the tangents, on a model with one set of triangles that has not been sent to the graphics card.</summary>
    private static void Compact(Mesh mesh)
    {
        if (!FitsShort(mesh.vertexCount)) return;
        int[] triangles = mesh.triangles;
        mesh.indexFormat = IndexFormat.UInt16;
        mesh.triangles = triangles;
    }

    internal static bool FitsShort(int points) => points <= ShortLimit;
}
