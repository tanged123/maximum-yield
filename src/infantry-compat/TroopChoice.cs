using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace InfantryCompat;

/// <summary>
/// Takes the game's own load of troops ("Infantry Squad", "Infantry x40") off the list of a bay that also takes cargo: real
/// squads ride there, picked from the cargo list. A bay without the cargo list keeps it, as its only way to carry soldiers.
/// Only the list changes. The load stays valid for missions that name it, in the mission editor, and for aircraft that the
/// computer arms, which can't pick cargo and would fly with an empty bay.
/// </summary>
internal static class TroopChoice
{
    private static readonly HashSet<string> told = new();
    private static bool computerPicks;

    internal static void Hide(Harmony harmony)
    {
        harmony.Patch(Patching.Method(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons)),
            Patching.Own(typeof(TroopChoice), nameof(ComputerStarts)), finalizer: Patching.Own(typeof(TroopChoice), nameof(ComputerIsDone)));
        harmony.Patch(Patching.Method(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc)),
            postfix: Patching.Own(typeof(TroopChoice), nameof(LeaveOut)));
    }

    private static void ComputerStarts() => computerPicks = true;

    private static void ComputerIsDone() => computerPicks = false;

    private static void LeaveOut(List<WeaponMount> outAvailable)
    {
        if (computerPicks || GameManager.gameState == GameState.Editor) return;
        foreach (WeaponMount load in TakeOut(outAvailable))
            if (told.Add(load.name)) Plugin.Log.LogInfo($"\"{load.mountName}\" ({load.name}) is off the weapon list, squads are in the cargo list");
    }

    /// <summary>Takes the troops out of the list if cargo is on it too. Returns what it took out.</summary>
    internal static List<WeaponMount> TakeOut(List<WeaponMount> offered)
    {
        var troops = new List<WeaponMount>();
        if (!offered.Exists(mount => mount != null && mount.Cargo)) return troops;
        troops.AddRange(offered.FindAll(mount => mount != null && mount.Troops));
        offered.RemoveAll(troops.Contains);
        return troops;
    }
}
