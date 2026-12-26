using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;

namespace RapidDragon
{
    /// <summary>
    /// In the game every piece of cargo costs the same, what its rack says, because vehicles come from the base's stock. A pallet costs
    /// what its missiles cost. The hangar, the purchase, the refund after landing and the server's check all go through these three places.
    /// </summary>
    internal static class Costs
    {
        private static readonly AccessTools.FieldRef<WeaponManager, Aircraft> Plane = AccessTools.FieldRefAccess<WeaponManager, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<UnitCargo, List<CarriedUnit>> Carried = AccessTools.FieldRefAccess<UnitCargo, List<CarriedUnit>>("carriedUnits");

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.GetCurrentValue)), postfix: new HarmonyMethod(typeof(Costs), nameof(AfterCurrentValue)));
            harmony.Patch(AccessTools.Method(typeof(WeaponChecker), nameof(WeaponChecker.GetLoadoutFullValue)), postfix: new HarmonyMethod(typeof(Costs), nameof(AfterFullValue)));
            harmony.Patch(AccessTools.Method(typeof(WeaponChecker), nameof(WeaponChecker.VetCargo)), prefix: new HarmonyMethod(typeof(Costs), nameof(BeforeVet)));
        }

        /// <summary>Only pallets that are still aboard. The rack's own price for each is in the game's sum already.</summary>
        internal static void AfterCurrentValue(WeaponManager __instance, bool includeCargo, ref float __result)
        {
            if (!includeCargo) return;
            foreach (WeaponStation station in Plane(__instance).weaponStations)
            {
                if (!station.Cargo) continue;
                foreach (Weapon weapon in station.Weapons)
                    if (weapon is UnitCargo hold && Carried(hold) is List<CarriedUnit> units)
                        foreach (CarriedUnit unit in units) __result += Extra(unit.GetDefinition(), station.WeaponInfo.costPerRound);
            }
        }

        internal static void AfterFullValue(WeaponManager weaponManager, bool includeCargo, ref float __result)
        {
            if (!includeCargo) return;
            foreach (Loadout.Mount mount in weaponManager.GetCurrentLoadout().mounts)
            {
                if (mount.CargoLoad?.CarriedUnits == null) continue;
                foreach (string key in mount.CargoLoad.CarriedUnits)
                    if (Pallets.TryGet(key, out Pallet pallet)) __result += pallet.Unit.value;
            }
        }

        internal static void BeforeVet(ref float costPerUnit, string carriedUnit)
        {
            if (Pallets.TryGet(carriedUnit, out Pallet pallet)) costPerUnit = Math.Max(costPerUnit, pallet.Unit.value);
        }

        private static float Extra(UnitDefinition unit, float paid) => Pallets.TryGet(unit, out Pallet pallet) ? Math.Max(0f, pallet.Unit.value - paid) : 0f;
    }
}
