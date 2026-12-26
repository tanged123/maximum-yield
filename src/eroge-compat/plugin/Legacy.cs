using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using NuclearOption.UIStyleSystem;
using UnityEngine;

namespace ErogeCompat
{
    /// <summary>
    /// 0.34 game calls that no longer exist in 0.35, written in terms of the 0.35 ones.
    /// The ported J-36 and Type 004 DLLs call these; see porter/Program.cs for the mapping.
    /// </summary>
    public static class Legacy
    {
        // ---- Loadouts: 0.35 wraps every mounted weapon in Loadout.Mount ----

        /// <summary>Loadout.weapons, read-only: changes to the returned list are not stored.</summary>
        public static List<WeaponMount> Weapons(Loadout loadout)
        {
            var weapons = new List<WeaponMount>(loadout.mounts.Count);
            foreach (Loadout.Mount mount in loadout.mounts) weapons.Add(mount.WeaponMount);
            return weapons;
        }

        /// <summary>Loadout.weapons.Add</summary>
        public static void AddWeapon(List<Loadout.Mount> mounts, WeaponMount weapon) =>
            mounts.Add(Loadout.Mount.FromWeaponMountSafe(weapon));

        public static WeaponMount WeaponOf(Loadout.Mount mount) => mount.WeaponMount;

        /// <summary>Hardpoint.GetMount</summary>
        public static WeaponMount MountOn(Hardpoint hardpoint) => hardpoint.GetMount().WeaponMount;

        /// <summary>SavedLoadout.SelectedMount.Key</summary>
        public static string KeyOf(SavedMount saved) => (saved as SavedWeaponMount)?.Key;

        // ---- Unit parts: attachInfo became a struct, so "no attachment" is Valid == false, not null ----

        private static readonly FieldInfo AttachInfo = AccessTools.Field(typeof(UnitPart), "attachInfo");
        private static readonly FieldInfo AttachValid = AccessTools.Field(AttachInfo.FieldType, "Valid");
        private static readonly FieldInfo AttachParent = AccessTools.Field(AttachInfo.FieldType, "ParentPart");

        public static object AttachInfoOrNull(object part, string field)
        {
            object info = AttachInfo.GetValue(part);
            return (bool)AttachValid.GetValue(info) ? info : null;
        }

        /// <summary>Stops <paramref name="handler"/> listening to the part that <paramref name="part"/> hangs on.</summary>
        public static void ForgetParent(UnitPart part, Action<UnitPart> handler)
        {
            var parent = (UnitPart)AttachParent.GetValue(AttachInfo.GetValue(part));
            if (parent) parent.OnDetach -= handler;
        }

        // ---- Interface themes ----

        /// <summary>ThemeManager.ThemeGroupChanged += callback</summary>
        public static void OnThemeChanged(Action callback) =>
            ThemeManager.ThemeGroupChanged.AddListener(callback.Target, callback);

        // ---- Only used by the Type 004's own command-line test runs ----

        public static Airbase.TrySpawnResult TrySpawnAircraft(Hangar hangar, Player player, AircraftDefinition definition,
            LiveryKey livery, Loadout loadout, float fuelLevel) =>
            hangar.TrySpawnAircraft(player, definition, livery, loadout, null, fuelLevel);

        public static GlobalPosition StartPosition(Unit unit) => unit.transform.position.ToGlobalPosition();

        public static Quaternion StartRotation(Unit unit) => unit.transform.rotation;
    }
}
