using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// Squads ride in the game's own cargo bays, chosen in the ordinary cargo panel like a vehicle. NO Infantry gives soldiers a
/// parachute each when they come into the world in the air. What is missing is that the game believes it, that soldiers walk
/// off a ramp instead of rolling, and that nobody sees them slide out of the bay as a block.
/// </summary>
internal static class Cargo
{
    /// <summary>How far behind the ramp a squad that nobody orders elsewhere gathers.</summary>
    private const float ClearMeters = 12f;

    private static Type squadType;
    private static Func<object, GlobalPosition, bool> walk;
    private static MethodInfo protect;

    internal static void Allow(Harmony harmony, Assembly infantry)
    {
        squadType = Patching.Type(infantry, "Squad");
        protect = Patching.Method(squadType, "ProtectFrom");
        MethodInfo setDestination = Patching.Method(Patching.Type(infantry, "GroundMovement"), "SetDestination");
        ParameterInfo[] parameters = setDestination.GetParameters();
        if (parameters.Length < 2 || parameters[0].ParameterType != squadType || parameters[1].ParameterType != typeof(GlobalPosition))
            throw new MissingMethodException("SetDestination takes something else");
        walk = (squad, place) =>
        {
            var values = new object[parameters.Length];
            for (int i = 2; i < values.Length; i++) values[i] = false;
            values[0] = squad;
            values[1] = place;
            return (bool)setDestination.Invoke(null, values);
        };

        harmony.Patch(AccessTools.PropertyGetter(typeof(UnitDefinition), nameof(UnitDefinition.IsAirdroppable))
                ?? throw new MissingMethodException("no IsAirdroppable"),
            postfix: Patching.Own(typeof(Cargo), nameof(HasParachutes)));
        harmony.Patch(Patching.Method(typeof(GroundVehicle), nameof(GroundVehicle.DeployFromRamp)),
            Patching.Own(typeof(Cargo), nameof(WalkOff)));
        harmony.Patch(Patching.Method(typeof(CarriedUnit), nameof(CarriedUnit.Initialize)),
            postfix: Patching.Own(typeof(Cargo), nameof(StayInside)));
    }

    private static void HasParachutes(UnitDefinition __instance, ref bool __result) => __result = __result || Roster.IsSquad(__instance);

    /// <summary>The game would switch its own driving on again once the aircraft is gone, and a squad has no wheels.</summary>
    private static bool WalkOff(GroundVehicle __instance, Unit ownerUnit)
    {
        Component squad = __instance.GetComponent(squadType);
        if (squad == null) return true;
        if (ownerUnit == null) return false;
        protect.Invoke(squad, new object[] { ownerUnit });
        if (__instance.IsServer)
            walk(squad, (__instance.transform.position - ownerUnit.transform.forward * ClearMeters).ToGlobalPosition());
        return false;
    }

    private static void StayInside(CarriedUnit __instance, UnitDefinition definition)
    {
        if (!Roster.IsSquad(definition)) return;
        foreach (MeshRenderer renderer in __instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
    }
}
