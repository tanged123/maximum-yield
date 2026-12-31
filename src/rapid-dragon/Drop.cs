using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RapidDragon
{
    /// <summary>
    /// A pallet in the game's own cargo hold: how it stands there, when it may leave, and what happens instead of a unit being set
    /// down. Doors, order and the other players' screens stay the game's work.
    /// </summary>
    internal static class Drop
    {
        /// <summary>The pallet slides on in a straight line until it is this far behind the hold, clear of ramp and tail.</summary>
        private const float Clear = 10f;

        /// <summary>The next piece of cargo waits this long after a pallet has begun to slide, so that two don't touch in the air.</summary>
        private const float Pause = 2.6f;

        /// <summary>The game counts a plane below this as landed when it unloads.</summary>
        private const float Airborne = 5f;

        /// <summary>The targets of a pallet, chosen when it was let go.</summary>
        private sealed class Aim : MonoBehaviour
        {
            internal object Plan;
        }

        private sealed class Count
        {
            internal int Missiles;
        }

        private static readonly AccessTools.FieldRef<Weapon, Hardpoint> PointOf = AccessTools.FieldRefAccess<Weapon, Hardpoint>("hardpoint");
        private static readonly ConditionalWeakTable<Aircraft, Count> Dropped = new ConditionalWeakTable<Aircraft, Count>();

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(CarriedUnit), nameof(CarriedUnit.Initialize)), postfix: new HarmonyMethod(typeof(Drop), nameof(AfterLoaded)));
            harmony.Patch(AccessTools.Method(typeof(CarriedUnit), nameof(CarriedUnit.Deploy)), prefix: new HarmonyMethod(typeof(Drop), nameof(BeforeAll)) { priority = Priority.First });
            // Behind the C-31F's own step, which first drives the load down its long ramp and then asks again.
            harmony.Patch(AccessTools.Method(typeof(CarriedUnit), nameof(CarriedUnit.Deploy)), prefix: new HarmonyMethod(typeof(Drop), nameof(InsteadOfUnit)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.Fire)), prefix: new HarmonyMethod(typeof(Drop), nameof(BeforeFire)));
            harmony.Patch(DropSystem.Synced, postfix: new HarmonyMethod(typeof(Drop), nameof(AfterSynced)));
        }

        internal static void AfterLoaded(CarriedUnit __instance, UnitDefinition definition)
        {
            if (!Pallets.TryGet(definition, out Pallet pallet)) return;
            // The game has copied every mesh of the template into the hold. That copy would stay behind on the ramp when the pallet leaves.
            foreach (Transform copy in __instance.transform)
            {
                copy.gameObject.SetActive(false);
                Object.Destroy(copy.gameObject);
            }
            Object.Instantiate(pallet.Cassette, __instance.transform, false).name = "Cassette";
        }

        /// <summary>Whether the station's next piece of cargo is a pallet.</summary>
        internal static bool Next(WeaponStation station, out Pallet pallet)
        {
            pallet = null;
            UnitCargo hold = station != null && station.Cargo ? station.GetNextCargo() : null;
            return hold != null && Pallets.TryGet(hold.shownDefinition, out pallet);
        }

        /// <summary>
        /// One press lets one pallet go, however many targets are selected. Like a missile without a lock, it stays aboard when there is
        /// nothing to attack, and on the ground too.
        /// </summary>
        internal static bool BeforeFire(WeaponManager __instance, Aircraft ___aircraft, Action ___OnStationFiring)
        {
            WeaponStation station = __instance.currentWeaponStation;
            if (!Next(station, out Pallet pallet)) return true;
            if (___aircraft == null || ___aircraft.disabled || ___aircraft.remoteSim || station.SalvoInProgress || station.SafetyIsOn(___aircraft) || !station.Ready()
                || ___aircraft.radarAlt <= Airborne || DropSystem.Share(___aircraft, __instance.GetTargetList(), pallet.Missiles) == null) return false;
            // The server drops it, so it has to know the targets first.
            __instance.TargetListChanged();
            ___OnStationFiring?.Invoke();
            station.LaunchMount(___aircraft, __instance.GetTargetList()[0], default);
            return false;
        }

        /// <summary>The server takes over the target list of a player whose next piece of cargo is a pallet.</summary>
        internal static void AfterSynced(Unit unit, byte station, ref WeaponManager __result)
        {
            if (__result == null && unit is Aircraft plane && plane.IsServer && plane.remoteSim && station < plane.weaponStations.Count && Next(plane.weaponStations[station], out _)) __result = plane.weaponManager;
        }

        /// <summary>Takes the targets as they are now. Pallets that follow go on where the last one stopped.</summary>
        internal static void BeforeAll(CarriedUnit __instance, UnitDefinition ___definition, UnitCargo ___unitCargo)
        {
            if (!Pallets.TryGet(___definition, out Pallet pallet) || __instance.TryGetComponent(out Aim _)) return;
            Aircraft plane = ___unitCargo.GetAircraft();
            Aim aim = __instance.gameObject.AddComponent<Aim>();
            if (plane == null || !plane.IsServer) return;
            Count count = Dropped.GetOrCreateValue(plane);
            aim.Plan = DropSystem.Share(plane, From(plane.weaponManager.GetTargetList(), count.Missiles), pallet.Missiles);
            count.Missiles += pallet.Missiles;
            plane.NetworkHQ?.missionStatsTracker.MunitionCost(plane, pallet.Unit.value);
        }

        /// <summary>The same list, begun further on.</summary>
        internal static List<T> From<T>(List<T> list, int start) => list.Count == 0 ? new List<T>() : list.Skip(start % list.Count).Concat(list.Take(start % list.Count)).ToList();

        internal static bool InsteadOfUnit(CarriedUnit __instance, UnitDefinition ___definition, UnitCargo ___unitCargo, bool __runOriginal, ref UniTask __result)
        {
            if (!__runOriginal || !Pallets.TryGet(___definition, out Pallet pallet)) return true;
            __result = UniTask.CompletedTask;
            Transform load = __instance.transform, cassette = load.Find("Cassette");
            float length = ___unitCargo.CargoLimits.dimensions.z;
            // The game moves every load to the middle of the ramp first.
            load.localPosition = new Vector3(0f, load.localPosition.y, (___definition.length - length) * .5f);
            try
            {
                cassette.SetParent(load.parent, true);
                // The load stays for a moment to keep the hold busy. Nothing of it may be seen.
                foreach (Renderer left in load.GetComponentsInChildren<Renderer>(true)) left.enabled = false;
                __instance.TryGetComponent(out Aim aim);
                DropSystem.Start(cassette, ___unitCargo.GetAircraft(), aim != null ? aim.Plan : null, pallet, PointOf(___unitCargo), ___definition.length * .5f + Clear);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogError($"{pallet.Unit.unitName} was lost: {e}");
                if (cassette != null) Object.Destroy(cassette.gameObject);
            }
            // The hold is busy until this is gone.
            Object.Destroy(__instance.gameObject, Pause);
            return false;
        }
    }
}
