using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackBalance
{
    /// <summary>Makes a bay rack out of copies of one weapon from an existing rack, and adds it to the game's weapon list.</summary>
    internal static class RackBuilder
    {
        internal static readonly AccessTools.FieldRef<MountedMissile, float> RailDelay = AccessTools.FieldRefAccess<MountedMissile, float>("railDelay");
        private static readonly AccessTools.FieldRef<MountedMissile, MountedMissile.RailDirection> RailDirection =
            AccessTools.FieldRefAccess<MountedMissile, MountedMissile.RailDirection>("railDirection");
        private static readonly AccessTools.FieldRef<MountedMissile, float> RailLength = AccessTools.FieldRefAccess<MountedMissile, float>("railLength");
        private static readonly AccessTools.FieldRef<MountedMissile, float> RailSpeed = AccessTools.FieldRefAccess<MountedMissile, float>("railSpeed");
        private static readonly AccessTools.FieldRef<MountedMissile, BayDoor[]> BayDoors = AccessTools.FieldRefAccess<MountedMissile, BayDoor[]>("bayDoors");
        private static readonly AccessTools.FieldRef<MountedMissile, Transform> Rotary = AccessTools.FieldRefAccess<MountedMissile, Transform>("rotaryTransform");

        private static GameObject holder;

        /// <summary>
        /// Every weapon hangs with the middle of its body at its place, seen from the hardpoint, and drops straight down.
        /// </summary>
        /// <param name="middle">The middle of the weapon's body, seen from its own origin.</param>
        /// <param name="places">In the order of release.</param>
        /// <param name="drop">How far the weapon at a place moves before it is let go, in metres.</param>
        internal static WeaponMount Build(string key, MountedMissile weapon, Vector3 middle, IReadOnlyList<Vector3> places, Func<Vector3, float> drop, float speed)
        {
            if (holder == null)
            {
                // Switched off, so that the racks in it stay parts to copy and never act as weapons themselves.
                holder = new GameObject("ModpackBalance racks");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
            }
            var body = new GameObject(key);
            body.transform.SetParent(holder.transform, false);
            for (int i = 0; i < places.Count; i++)
            {
                GameObject copy = Object.Instantiate(weapon.gameObject, body.transform, false);
                copy.name = key + "_" + i;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localPosition = places[i] - middle;
                MountedMissile mounted = copy.GetComponent<MountedMissile>();
                mounted.info = weapon.info;
                mounted.ammo = 1;
                mounted.priority = i;
                RailDirection(mounted) = MountedMissile.RailDirection.Down;
                RailLength(mounted) = drop(places[i]);
                RailSpeed(mounted) = speed;
                RailDelay(mounted) = 0f;
                BayDoors(mounted) = Array.Empty<BayDoor>(); // the station opens its own doors
                Rotary(mounted) = null;
            }

            WeaponMount mount = ScriptableObject.CreateInstance<WeaponMount>();
            mount.name = mount.jsonKey = key;
            mount.prefab = body;
            mount.info = weapon.info;
            mount.ammo = places.Count;
            mount.Initialize(); // names it and works out its weight
            return mount;
        }

        internal static WeaponMount Register(Encyclopedia book, WeaponMount mount)
        {
            book.weaponMounts.Add(mount);
            Encyclopedia.WeaponLookup.Add(mount.jsonKey, mount);
            // Saved games and other players name a weapon by its place in this list.
            ((INetworkDefinition)mount).LookupIndex = book.IndexLookup.Count;
            book.IndexLookup.Add(mount);
            return mount;
        }
    }
}
