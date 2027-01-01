using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>Two full hangars of drones are 48 aircraft, which costs too many frames.</summary>
internal static class Launches
{
    internal static ConfigEntry<int> Most;

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay));
        harmony.Patch(Mod.Method("Bay", "Reserve"), prefix: new HarmonyMethod(typeof(Launches), nameof(BeforeReserve)));
        harmony.Patch(Mod.Method("Bay", "Launch"), prefix: new HarmonyMethod(typeof(Launches), nameof(BeforeLaunch)), finalizer: new HarmonyMethod(typeof(Launches), nameof(AfterLaunch)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)), prefix: new HarmonyMethod(typeof(Launches), nameof(BeforeSpawn)));
    }

    /// <summary>How many aircraft of this carrier fly without a player.</summary>
    internal static int Out(object ship) => Ship.Bays(ship).Where(bay => bay != null).SelectMany(Bay.Wing).Count(aircraft => aircraft.Player == null);

    /// <summary>A launch without a player. The mod shows the answer on the instruments and stops launching.</summary>
    private static bool BeforeReserve(object __instance, Player crew, ref string __result)
    {
        if (crew != null || Out(Bay.ShipOf(__instance)) < Most.Value) return true;
        __result = $"{Most.Value} aircraft are out";
        return false;
    }

    private static bool launching;
    private static void BeforeLaunch() => launching = true;
    private static void AfterLaunch() => launching = false;

    /// <summary>The mod launches everything in the first paint of its list. Each gets one of its own side.</summary>
    private static void BeforeSpawn(Player player, GameObject prefab, FactionHQ HQ, ref LiveryKey livery)
    {
        if (!launching || player != null || HQ == null || prefab == null || !(prefab.GetComponent<Aircraft>()?.definition is AircraftDefinition craft)) return;
        livery = new LiveryKey(craft.aircraftParameters.GetRandomLiveryForFaction(HQ.faction));
    }
}
