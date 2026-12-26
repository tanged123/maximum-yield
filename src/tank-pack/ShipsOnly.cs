using HarmonyLib;
using UnityEngine;

namespace TankPack;

/// <summary>Marks a turret that may only fire at ships.</summary>
internal sealed class ShipsOnly : MonoBehaviour
{
    internal static void Hook(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Turret), "AssessTargetPriority"), prefix: new HarmonyMethod(typeof(ShipsOnly), nameof(Allows)));

    private static bool Allows(Turret __instance, Unit targetCandidate) => targetCandidate is Ship || !__instance.TryGetComponent(out ShipsOnly _);
}
