using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ShipDamage;

/// <summary>
/// The hull's paint shows damage by the section's hit points, but the naval mod adds back 87% of what its compartments
/// passed on, so a section at zero still looked almost new. This removes that addition.
/// </summary>
internal static class VisibleDamage
{
    private const float HiddenByAuthor = 0.87f;

    internal static void Install(Harmony harmony, Assembly naval)
    {
        Type surface = naval.GetType("Teton.Runtime.DamageSurface", throwOnError: true);
        harmony.Patch(
            AccessTools.DeclaredMethod(surface, "ApplySurface") ?? throw new MissingMethodException("DamageSurface.ApplySurface"),
            transpiler: new HarmonyMethod(typeof(VisibleDamage), nameof(ReplaceHiddenShare)));
    }

    internal static float HiddenShare() => Settings.ShowDamage ? 0f : HiddenByAuthor;

    private static IEnumerable<CodeInstruction> ReplaceHiddenShare(IEnumerable<CodeInstruction> instructions)
    {
        int found = 0;
        var code = new List<CodeInstruction>(instructions);
        foreach (CodeInstruction instruction in code)
        {
            if (instruction.opcode != OpCodes.Ldc_R4 || (float)instruction.operand != HiddenByAuthor) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = AccessTools.DeclaredMethod(typeof(VisibleDamage), nameof(HiddenShare));
            found++;
        }
        if (found != 1) throw new InvalidOperationException($"Expected the hidden share once, found it {found} times.");
        return code;
    }
}
