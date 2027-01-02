using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// Orders that come from no player: a commander of the computer, the game or a depot. NO Infantry lets only some kinds of
/// squad follow them, so an anti-tank squad would stand in the depot's door for good.
/// </summary>
internal static class Orders
{
    /// <summary>The depot pushes a vehicle this far out on rails, which doesn't move soldiers.</summary>
    private const float DoorMeters = 30f;

    private static Type squadType;
    private static MethodInfo snap, reset;

    internal static void Follow(Harmony harmony, Assembly infantry)
    {
        squadType = Patching.Type(infantry, "Squad");
        snap = Patching.Method(Patching.Type(infantry, "GroundMovement"), "Snap");
        reset = AccessTools.DeclaredMethod(Patching.Type(infantry, "MemberNavigation"), "Reset", new[] { squadType })
            ?? throw new MissingMethodException("no MemberNavigation.Reset");
        harmony.Patch(Patching.Method(Patching.Type(infantry, "NavigationPolicy"), "InitiallyAutonomous"),
            postfix: Patching.Own(typeof(Orders), nameof(EveryKind)));
        harmony.Patch(Patching.Method(typeof(GroundVehicle), nameof(GroundVehicle.MoveFromDepot)),
            Patching.Own(typeof(Orders), nameof(OutOfTheDoor)));
    }

    /// <summary>Not one that the mission tells to hold its place.</summary>
    private static void EveryKind(object __0, ref bool __result) =>
        __result = __result || !(bool)AccessTools.Field(squadType, "EditorHold").GetValue(__0);

    private static void OutOfTheDoor(GroundVehicle __instance)
    {
        Component squad = __instance.GetComponent(squadType);
        if (squad == null || !__instance.IsServer) return;
        __instance.transform.position += __instance.transform.forward * DoorMeters;
        PutOnGround(__instance);
    }

    /// <summary>Stands a squad on the ground below it, with every soldier at his place.</summary>
    internal static void PutOnGround(GroundVehicle unit)
    {
        Component squad = unit.GetComponent(squadType);
        if (squad == null) return;
        snap.Invoke(null, new object[] { squad });
        reset.Invoke(null, new object[] { squad });
    }
}
