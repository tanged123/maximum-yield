using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;

namespace PalisadeFixes;

/// <summary>Two full hangars of drones are 48 aircraft, which costs too many frames.</summary>
internal static class Launches
{
    internal static ConfigEntry<int> Most;

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay));
        harmony.Patch(Mod.Method("Bay", "Reserve"), prefix: new HarmonyMethod(typeof(Launches), nameof(BeforeReserve)));
    }

    /// <summary>How many aircraft of this carrier fly without a player.</summary>
    internal static int Out(object ship) => Ship.Bays(ship).Where(bay => bay != null).SelectMany(bay => Bay.Wing(bay).Cast<Aircraft>())
        .Count(aircraft => aircraft != null && !aircraft.disabled && aircraft.Player == null);

    /// <summary>A launch without a player. The mod shows the answer on the instruments and stops launching.</summary>
    private static bool BeforeReserve(object __instance, Player crew, ref string __result)
    {
        if (crew != null || Out(Bay.ShipOf(__instance)) < Most.Value) return true;
        __result = $"{Most.Value} aircraft are out";
        return false;
    }
}
