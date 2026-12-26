using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Undertow.Acoustics;
using Undertow.Content;
using UnityEngine;

namespace UndertowCompat;

/// <summary>
/// Undertow only expects a full rearm at a base. Ace Combat Reloads puts weapons back in flight, one at a time, with the
/// same call and the aircraft itself as the one that rearms. Without this, one reloaded torpedo brought all the others back
/// too, and any reload, of a gun even, bought and loaded a new set of sonobuoys.
/// </summary>
internal static class Reloads
{
    private static AccessTools.FieldRef<AirStoreWeapon, Transform> stores;
    private static Action<AirStoreWeapon> count;
    private static bool inFlight;

    internal static void Install(Harmony harmony)
    {
        // Looks up all members first, so a changed mod leaves every method alone.
        stores = AccessTools.FieldRefAccess<AirStoreWeapon, Transform>("art");
        count = AccessTools.MethodDelegate<Action<AirStoreWeapon>>(Patching.Method(typeof(AirStoreWeapon), "Resync"));
        // The number at the end of the name changes with the game's version.
        var rearmed = AccessTools.GetDeclaredMethods(typeof(Unit)).SingleOrDefault(m => m.Name.StartsWith("UserCode_RpcRearm_"))
            ?? throw new MissingMethodException(nameof(Unit), "UserCode_RpcRearm");
        var buysBuoys = Patching.Method(typeof(BuoyIssue), "Current");

        harmony.Patch(Patching.Method(typeof(WeaponStation), nameof(WeaponStation.Rearm)), prefix: Patching.Own(typeof(Reloads), nameof(BeforeRearm)));
        harmony.Patch(rearmed, prefix: Patching.Own(typeof(Reloads), nameof(BeforeUnitRearmed)), finalizer: Patching.Own(typeof(Reloads), nameof(AfterUnitRearmed)));
        harmony.Patch(buysBuoys, postfix: Patching.Own(typeof(Reloads), nameof(AfterMayRestock)));
    }

    /// <summary>Puts back as many of Undertow's torpedoes or depth charges as the game asks for. Its own code fills every rack.</summary>
    internal static bool BeforeRearm(WeaponStation __instance, int ammoToRearm)
    {
        List<Weapon> racks = __instance.Weapons;
        if (racks == null || racks.Count == 0 || racks[0] is not AirStoreWeapon) return true;

        int left = ammoToRearm;
        foreach (AirStoreWeapon rack in racks.OfType<AirStoreWeapon>())
        {
            left -= Fill(stores(rack), left);
            count(rack);
        }
        __instance.AccountAmmo();
        __instance.Reloading = false;
        __instance.Updated();
        return false;
    }

    /// <summary>Undertow releases the last store first, so the first empty place is filled first.</summary>
    private static int Fill(Transform rack, int most)
    {
        int added = 0;
        if (rack == null) return added;
        foreach (Transform store in rack)
        {
            if (added >= most) break;
            if (store == null || store.gameObject.activeSelf) continue;
            store.gameObject.SetActive(true);
            added++;
        }
        return added;
    }

    internal static void BeforeUnitRearmed(Unit __instance, RearmEventArgs args) => inFlight = ReferenceEquals(args.Rearmer, __instance);

    internal static void AfterUnitRearmed() => inFlight = false;

    /// <summary>Undertow asks this first when an aircraft is rearmed. After "no" it leaves the sonobuoys as they are.</summary>
    internal static void AfterMayRestock(ref bool __result)
    {
        if (inFlight) __result = false;
    }
}
