using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace NewMaps;

/// <summary>
/// Lets the mod Nuke Aftermath find the trees a nuclear blast cleared on our maps. It compares the forest on the graphics card with the
/// map's own list of trees, which it reads as plain positions. Ours are stored compressed, so it stopped there with an error and the blast
/// left no fires, smoke or fallen trunks. Here it gets the unpacked positions; the mod's own file stays as it is.
/// </summary>
internal static class BurntForests
{
    internal const string Guid = "talamander.no.nukeaftermath";

    private static readonly MethodInfo Read = AccessTools.Method(typeof(TextAsset), nameof(TextAsset.GetData)).MakeGenericMethod(typeof(Vector3));
    private static readonly Dictionary<TextAsset, Vector3[]> forests = new Dictionary<TextAsset, Vector3[]>();

    /// <summary>Whether the mod is installed and reads its trees through us. Without it nothing is kept in memory.</summary>
    internal static bool Wanted { get; private set; }

    /// <param name="mod">The mod's main type, or null when it isn't installed.</param>
    internal static void Connect(Harmony harmony, Type mod)
    {
        if (mod == null) return;
        // The reading is in a coroutine, whose code the compiler puts into a class of its own.
        foreach (Type part in mod.GetNestedTypes(AccessTools.all).Where(t => t.Name.Contains("AfterTreeClear")))
        {
            MethodInfo body = AccessTools.Method(part, "MoveNext");
            if (body != null) harmony.Patch(body, transpiler: new HarmonyMethod(typeof(BurntForests), nameof(ReadOurs)));
        }
        if (Wanted) Plugin.Logger?.LogInfo("Nuclear blasts burn the forests of the new maps too.");
        else Plugin.Logger?.LogWarning("This version of Nuke Aftermath reads the trees in another way: its blasts may leave no fires on the new maps.");
    }

    private static IEnumerable<CodeInstruction> ReadOurs(IEnumerable<CodeInstruction> code)
    {
        foreach (CodeInstruction step in code)
        {
            if (step.Calls(Read))
            {
                step.opcode = OpCodes.Call;
                step.operand = AccessTools.Method(typeof(BurntForests), nameof(Positions));
                Wanted = true;
            }
            yield return step;
        }
    }

    /// <summary>Remembers a forest as it went to the graphics card, before any blast: 12 bytes a tree.</summary>
    internal static void Keep(TextAsset forest, Vector3[] positions)
    {
        if (Wanted) forests[forest] = positions;
    }

    internal static void Forget(TextAsset forest) => forests.Remove(forest);

    /// <summary>The positions of a forest's trees, whether its file is compressed or not. Good until the end of the frame.</summary>
    internal static NativeArray<Vector3> Positions(TextAsset forest) =>
        forests.TryGetValue(forest, out Vector3[] ours) ? new NativeArray<Vector3>(ours, Allocator.Temp) : forest.GetData<Vector3>();
}
