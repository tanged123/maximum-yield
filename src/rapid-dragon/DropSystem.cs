using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>
    /// The parts of Eroge Weapon Pack's pallet drop that this plugin uses. They are internal there, so they are looked up by
    /// name once. What falls is a "Cassette", which holds "Cells", one child for each missile, and "Bridle" with "Yoke", the straps
    /// that unfold and what hangs on the parachute's lines. "LoongDrop" on it slides it out, hangs it up and empties it, and a
    /// "LoongSalvo" shares its missiles out among the targets.
    /// </summary>
    internal static class DropSystem
    {
        internal const string Guid = "com.erogeweaponpack.additional";

        /// <summary>How the pack names its racks of pallets: this, the missile, and the plane that they are sized for.</summary>
        internal const string RackStart = "EWP_RapidLoong_", RackEnd = "_C75";

        /// <summary>The rack whose parachute and metal our own boxes use.</summary>
        internal const string Pattern = RackStart + "AGM158" + RackEnd;

        private static Type round, drop;
        private static FieldInfo chute, cold;
        private static MethodInfo label, begin, share;

        /// <summary>The pack has put its pallets on the planes.</summary>
        internal static MethodInfo Registered { get; private set; }

        /// <summary>The pack has put the names that falling pallets show on the map into the encyclopedia.</summary>
        internal static MethodInfo Named { get; private set; }

        /// <summary>Whose target list the server takes over when another player has changed targets. Null for all but pallets.</summary>
        internal static MethodInfo Synced { get; private set; }

        /// <summary>Looks everything up. Returns the first part that is missing, or null.</summary>
        internal static string Find()
        {
            const string space = "ErogeWeaponPack.Wt42.";
            round = AccessTools.TypeByName(space + "LoongRound");
            drop = AccessTools.TypeByName(space + "LoongDrop");
            Type pallets = AccessTools.TypeByName(space + "RapidLoong"), contact = AccessTools.TypeByName(space + "LoongContact"),
                salvo = AccessTools.TypeByName(space + "LoongSalvo"), sync = AccessTools.TypeByName(space + "LoongStationSync");
            if (round == null || !typeof(MountedMissile).IsAssignableFrom(round)) return "LoongRound";
            if (drop == null || !typeof(MonoBehaviour).IsAssignableFrom(drop)) return "LoongDrop";
            if (pallets == null) return "RapidLoong";
            if (contact == null) return "LoongContact";
            if (salvo == null) return "LoongSalvo";
            if (sync == null) return "LoongStationSync";
            chute = round.GetField("Chute");
            cold = round.GetField("ColdFlight");
            if (chute?.FieldType != typeof(Parachute)) return "LoongRound.Chute";
            if (cold?.FieldType != typeof(GameObject)) return "LoongRound.ColdFlight";
            begin = AccessTools.Method(drop, "Begin", new[] { typeof(Aircraft), salvo, typeof(int), typeof(GameObject), typeof(Parachute), typeof(float), typeof(float), typeof(Hardpoint), typeof(string) });
            if (begin == null) return "LoongDrop.Begin";
            share = AccessTools.Method(salvo, "Create", new[] { typeof(Aircraft), typeof(IList<Unit>), typeof(int), typeof(int) });
            if (share == null) return "LoongSalvo.Create";
            Synced = AccessTools.Method(sync, "RemoteManager", new[] { typeof(Unit), typeof(byte) });
            if (Synced?.ReturnType != typeof(WeaponManager)) return "LoongStationSync.RemoteManager";
            Registered = AccessTools.Method(pallets, "Register", new[] { typeof(Encyclopedia), typeof(bool) });
            if (Registered == null) return "RapidLoong.Register";
            Named = AccessTools.Method(contact, "Index", new[] { typeof(Encyclopedia), typeof(bool) });
            if (Named == null) return "LoongContact.Index";
            label = AccessTools.Method(contact, "Label", new[] { typeof(string) });
            return label != null && typeof(UnitDefinition).IsAssignableFrom(label.ReturnType) ? null : "LoongContact.Label";
        }

        internal static MountedMissile RoundOf(WeaponMount rack) => rack.prefab != null ? (MountedMissile)rack.prefab.GetComponentInChildren(round, true) : null;

        internal static Parachute ChuteOf(MountedMissile pallet) => (Parachute)chute.GetValue(pallet);

        /// <summary>What flies when a missile leaves the pallet. Ballistic ones have a version that lights its engine later.</summary>
        internal static GameObject MissileOf(MountedMissile pallet)
        {
            var late = (GameObject)cold.GetValue(pallet);
            return late != null ? late : pallet.info.weaponPrefab;
        }

        /// <summary>Shares one pallet's missiles out among the targets, in their order. Null when none of them can be attacked.</summary>
        internal static object Share(Aircraft plane, IList<Unit> targets, int missiles) => share.Invoke(null, new object[] { plane, targets, missiles, 1 });

        /// <param name="distance">How far the cassette slides back before it is free of the plane.</param>
        internal static void Start(Transform cassette, Aircraft plane, object plan, Pallet pallet, Hardpoint point, float distance)
        {
            Component falling = cassette.gameObject.AddComponent(drop);
            begin.Invoke(falling, new[] { plane, plan, 0, pallet.Missile, pallet.Chute, distance, 0f, point, pallet.Label });
        }

        /// <summary>What a falling pallet of this name is on the map. The pack keeps one for each name and makes it when first asked.</summary>
        internal static UnitDefinition Label(string name) => (UnitDefinition)label.Invoke(null, new object[] { name });
    }
}
