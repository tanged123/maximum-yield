using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DroneReloads;

/// <summary>
/// A weapon station launches its racks in order and remembers the next one in weaponIndex. The game moves that index
/// back when missiles are rearmed, but not for drones (MountedUnit): they reappear and are counted, and the station
/// still thinks it has launched them all. It also refills every empty drone rack at once, whatever number was asked for.
/// </summary>
internal static class DroneRack
{
    private static AccessTools.FieldRef<WeaponStation, int> nextRack;
    private static AccessTools.FieldRef<MountedUnit, bool> destroyed;
    private static AccessTools.FieldRef<MountedUnit, float> hitPoints;
    private static Action<MountedUnit> removeLoad;
    private static Type deck;

    internal static void FindMembers()
    {
        deck = AccessTools.TypeByName("MercatorStealthPods.Deck");
        nextRack = AccessTools.FieldRefAccess<WeaponStation, int>("weaponIndex");
        destroyed = AccessTools.FieldRefAccess<MountedUnit, bool>("detached");
        hitPoints = AccessTools.FieldRefAccess<MountedUnit, float>("hitPoints");
        removeLoad = AccessTools.MethodDelegate<Action<MountedUnit>>(
            AccessTools.DeclaredMethod(typeof(MountedUnit), "RemoveFromHardpoint"));
    }

    /// <summary>Replaces the game's rearm for stations that hold drones.</summary>
    internal static bool BeforeRearm(WeaponStation __instance, int ammoToRearm)
    {
        if (!HoldsDrones(__instance) || HasOwnReloads(__instance)) return true;

        int added = 0;
        foreach (Weapon weapon in __instance.Weapons)
        {
            if (added >= ammoToRearm) break;
            if (weapon is not MountedUnit drone || drone == null) continue;
            if (drone.GetAmmoLoaded() > 0 || !drone.IsAttached() || IsLeaving(drone)) continue;
            if (destroyed(drone)) Replace(drone);
            drone.Rearm(1, __instance);
            added++;
        }

        PointAtNextLoaded(__instance);
        __instance.AccountAmmo();
        __instance.Reloading = false;
        __instance.Updated();
        if (added > 0)
            Plugin.Log?.LogInfo($"{__instance.WeaponInfo?.weaponName}: {added} back on the rack, {__instance.Ammo} of {__instance.FullAmmo} ready.");
        return false;
    }

    /// <summary>
    /// Finds the next loaded rack before each launch, because reloaded racks can lie before or between empty ones.
    /// Runs before other mods' patches, which read the index.
    /// </summary>
    [HarmonyPriority(Priority.First)]
    internal static void BeforeLaunch(WeaponStation __instance)
    {
        if (HoldsDrones(__instance) && !HasOwnReloads(__instance)) PointAtNextLoaded(__instance);
    }

    internal static bool HoldsDrones(WeaponStation station) =>
        station.Weapons != null && station.Weapons.Count > 0 && station.Weapons[0] is MountedUnit;

    /// <summary>
    /// The C-75 Mothership takes its drones back aboard and rearms them itself, so it gets no spares from nowhere. The mod
    /// marks such an aircraft with its component Deck.
    /// </summary>
    internal static bool HasOwnReloads(WeaponStation station)
    {
        if (deck == null) return false;
        Unit carrier = station.Weapons[0].attachedUnit;
        return carrier != null && carrier.GetComponent(deck) != null;
    }

    private static void PointAtNextLoaded(WeaponStation station)
    {
        List<Weapon> racks = station.Weapons;
        int next = racks.FindIndex(rack => rack != null && rack.GetAmmoLoaded() > 0 && rack.IsAttached());
        nextRack(station) = next < 0 ? racks.Count : next;
    }

    /// <summary>
    /// A launched drone slides off its rack for a moment before it becomes an aircraft, and its rack is hidden then.
    /// Refilling the rack earlier would hide the new drone together with the old one.
    /// </summary>
    internal static bool IsLeaving(MountedUnit drone) => drone.gameObject.activeSelf && !destroyed(drone);

    /// <summary>
    /// A drone shot to pieces on its rack is hidden for good and its launch does nothing. The game's rearm would only
    /// count it as loaded again. Mods' own kinds of drone rack restore themselves.
    /// </summary>
    private static void Replace(MountedUnit drone)
    {
        if (drone.GetType() != typeof(MountedUnit)) return;
        // The wreck still weighs on the pylon if it never left; Rearm adds the new drone's weight.
        if (drone.gameObject.activeSelf) removeLoad(drone);
        destroyed(drone) = false;
        hitPoints(drone) = 100f;
        Show(drone);
    }

    private static void Show(MountedUnit drone)
    {
        foreach (MeshRenderer renderer in drone.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = true;
        foreach (Collider collider in drone.GetComponentsInChildren<Collider>(true)) collider.enabled = true;
    }
}
