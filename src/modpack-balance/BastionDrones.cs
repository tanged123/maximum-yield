using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackBalance
{
    /// <summary>
    /// Two drones side by side in each bay of the BG-280 Bastion, of every class that Drone Orders can take back aboard. The
    /// doors slide out of the way, so each drone drops straight down.
    /// </summary>
    internal static class BastionDrones
    {
        private const string Prefix = "mpb_bastion_drones_";

        /// <summary>
        /// The folded Q-4D from the place of its mount, in metres, measured on its model. The game draws and releases a drone some
        /// way above its mount (the definition's spawnOffset), which is part of these numbers.
        /// </summary>
        internal const float HalfWidth = 1.47f, Bottom = 0.61f, Top = 2.83f, HalfLength = 4.5f;

        /// <summary>From the middle of the bay to the middle of each drone.</summary>
        internal const float Side = 1.5f;

        /// <summary>The drone's belly is this far above the bay's floor, and its back that far below the hull when it is let go.</summary>
        private const float OffFloor = 0.05f;
        internal const float Height = BastionRacks.Floor + OffFloor - Bottom, Fall = Height + Top + 4.05f;
        private const float FallSpeed = 6f;

        /// <summary>Seconds between two drones from one bay. Their wings unfold right after they fall clear.</summary>
        private const float Spacing = 1.5f;

        private static readonly AccessTools.FieldRef<MountedUnit, float> RailLength = AccessTools.FieldRefAccess<MountedUnit, float>("railLength");
        private static readonly AccessTools.FieldRef<MountedUnit, float> RailSpeed = AccessTools.FieldRefAccess<MountedUnit, float>("railSpeed");
        private static readonly AccessTools.FieldRef<MountedUnit, float> RailDelay = AccessTools.FieldRefAccess<MountedUnit, float>("railDelay");
        private static readonly AccessTools.FieldRef<MountedUnit, MountedUnit.RailDirection> RailDirection = AccessTools.FieldRefAccess<MountedUnit, MountedUnit.RailDirection>("railDirection");

        private static GameObject holder;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(MountedUnit), nameof(MountedUnit.Fire)),
                prefix: new HarmonyMethod(typeof(BastionDrones), nameof(BeforeFire)), postfix: new HarmonyMethod(typeof(BastionDrones), nameof(AfterFire)));
        }

        internal static bool IsOurs(string key) => key != null && key.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>The racks for one bay, all three the same; none without the C-75 Mothership mod.</summary>
        internal static IEnumerable<WeaponMount> Racks(Encyclopedia book)
        {
            if (!DroneBays.Returning().Any()) return Enumerable.Empty<WeaponMount>();
            return DroneBays.Stock.Concat(DroneBays.Returning()).Concat(DroneBays.HydrasReturn() ? DroneBays.Hydras : new string[0]).Concat(DroneBays.ReturningMantises()).Select(key => Find(book, key)).Where(mount => mount != null);
        }

        private static WeaponMount Find(Encyclopedia book, string single)
        {
            string key = Prefix + single;
            if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount known) && known != null) return known;
            if (!Encyclopedia.WeaponLookup.TryGetValue(single, out WeaponMount one) || one == null || one.prefab == null) return null;
            MountedUnit drone = one.prefab.GetComponentInChildren<MountedUnit>(true);
            return drone != null ? RackBuilder.Register(book, Build(key, one, drone)) : null;
        }

        private static WeaponMount Build(string key, WeaponMount one, MountedUnit drone)
        {
            if (holder == null)
            {
                holder = new GameObject("ModpackBalance drone racks");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
            }
            var body = new GameObject(key);
            body.transform.SetParent(holder.transform, false);
            foreach (int side in new[] { -1, 1 })
            {
                MountedUnit copy = Object.Instantiate(drone.gameObject, body.transform, false).GetComponent<MountedUnit>();
                copy.name = key + (side < 0 ? "_left" : "_right");
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localPosition = new Vector3(side * Side, Height, 0f) + (DroneBays.Hydras.Contains(one.jsonKey) ? DroneBays.HydraSeat : Vector3.zero);
                copy.info = one.info;
                copy.priority = side < 0 ? 0 : 1;
                RailDirection(copy) = MountedUnit.RailDirection.Down;
                RailLength(copy) = Fall;
                RailSpeed(copy) = FallSpeed;
                RailDelay(copy) = 0f;
            }

            WeaponMount mount = Object.Instantiate(one);
            mount.name = mount.jsonKey = key;
            mount.prefab = body;
            mount.mountName = one.mountName + " x2";
            mount.ammo = 2;
            mount.mass = one.emptyMass + 2f * (one.mass - one.emptyMass);
            mount.dontAutomaticallyAddToEncyclopedia = true;
            return mount;
        }

        private static void BeforeFire(MountedUnit __instance, out float __state)
        {
            __state = __instance.ammo > 0 && IsOurs(__instance.name) ? BastionRacks.Wait(__instance, Spacing) : -1f;
            if (__state >= 0f) RailDelay(__instance) = __state;
        }

        private static void AfterFire(MountedUnit __instance, float __state)
        {
            if (__state >= 0f) BastionRacks.KeepOpen(__instance, __state + Fall / FallSpeed);
        }
    }
}
