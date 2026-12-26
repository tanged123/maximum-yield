using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>
    /// The parts of Eroge Weapon Pack's pallet drop that this plugin uses. They are internal there, so they are looked up by
    /// name once. A pallet is a round of the type "LoongRound" with a child "Cassette", which holds "Cells", one child for
    /// each missile, and "Bridle" with "Yoke", the straps that unfold and what hangs on the parachute's lines.
    /// </summary>
    internal static class DropSystem
    {
        internal const string Guid = "com.erogeweaponpack.additional";

        /// <summary>How the pack names its own AGM-158 rack, by aircraft. It shows which planes can drop pallets.</summary>
        internal const string PatternKey = "EWP_RapidLoong_AGM158_";

        private static Type round;
        private static FieldInfo chute, jet, travel;
        private static MethodInfo label;

        /// <summary>The pack has put its pallets on the planes.</summary>
        internal static MethodInfo Registered { get; private set; }

        /// <summary>The pack has put the names that falling pallets show on the map into the encyclopedia.</summary>
        internal static MethodInfo Named { get; private set; }

        /// <summary>Looks everything up. Returns the first part that is missing, or null.</summary>
        internal static string Find()
        {
            const string space = "ErogeWeaponPack.Wt42.";
            round = AccessTools.TypeByName(space + "LoongRound");
            Type pallets = AccessTools.TypeByName(space + "RapidLoong"), contact = AccessTools.TypeByName(space + "LoongContact");
            if (round == null || !typeof(MountedMissile).IsAssignableFrom(round)) return "LoongRound";
            if (pallets == null) return "RapidLoong";
            if (contact == null) return "LoongContact";
            chute = round.GetField("Chute");
            jet = round.GetField("C75");
            travel = round.GetField("Travel");
            if (chute?.FieldType != typeof(Parachute)) return "LoongRound.Chute";
            if (jet?.FieldType != typeof(bool)) return "LoongRound.C75";
            if (travel?.FieldType != typeof(float)) return "LoongRound.Travel";
            Registered = AccessTools.Method(pallets, "Register", new[] { typeof(Encyclopedia), typeof(bool) });
            if (Registered == null) return "RapidLoong.Register";
            Named = AccessTools.Method(contact, "Index", new[] { typeof(Encyclopedia), typeof(bool) });
            if (Named == null) return "LoongContact.Index";
            label = AccessTools.Method(contact, "Label", new[] { typeof(string) });
            return label != null && typeof(UnitDefinition).IsAssignableFrom(label.ReturnType) ? null : "LoongContact.Label";
        }

        internal static MountedMissile AddRound(GameObject to) => (MountedMissile)to.AddComponent(round);

        internal static MountedMissile RoundOf(WeaponMount pattern) => (MountedMissile)pattern.prefab.GetComponentInChildren(round, true);

        /// <param name="distance">How far the pallet slides back before it is free of the plane.</param>
        internal static void SetUp(MountedMissile pallet, MountedMissile pattern, bool c75, float distance)
        {
            chute.SetValue(pallet, chute.GetValue(pattern));
            jet.SetValue(pallet, c75);
            travel.SetValue(pallet, distance);
        }

        /// <summary>What a falling pallet of this name is on the map. The pack keeps one for each name and makes it when first asked.</summary>
        internal static UnitDefinition Label(string name) => (UnitDefinition)label.Invoke(null, new object[] { name });
    }
}
