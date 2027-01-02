using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Soldiers of NO Infantry report what happens to them. Reads that mod by reflection; without it, or without
    /// packs/squads, nothing here runs and a squad answers orders like any other ground crew.
    /// </summary>
    internal static class SquadWatch
    {
        private const float LookEvery = 1f, FindEvery = 5f, BaseRange = 1500f;

        private static readonly Dictionary<Unit, SquadTalk> squads = new Dictionary<Unit, SquadTalk>();
        private static readonly List<Unit> gone = new List<Unit>();
        private static Type squadType;
        private static FieldInfo mode, combat, members, body;
        private static MethodInfo underFire, attacker;
        private static float nextLook, nextFind;

        private static bool Wanted => squadType != null && Radio.Listens(SquadWords.Contact);

        /// <summary>Called when every plugin has been loaded.</summary>
        public static void Install()
        {
            Type type = AccessTools.TypeByName("NOInfantry.Squads.Squad");
            if (type == null) return;
            mode = AccessTools.Field(type, "Mode");
            combat = AccessTools.Field(type, "Combat");
            members = AccessTools.Field(type, "Members");
            body = members?.FieldType.GetElementType() is Type member ? AccessTools.Field(member, "Part") : null;
            underFire = combat == null ? null : AccessTools.PropertyGetter(combat.FieldType, "UnderFire");
            attacker = combat == null ? null : AccessTools.PropertyGetter(combat.FieldType, "Attacker");
            if (mode == null || !mode.FieldType.IsEnum || body?.FieldType != typeof(UnitPart) || underFire?.ReturnType != typeof(bool) || attacker?.ReturnType != typeof(Unit))
            {
                Plugin.Log.LogWarning("NO Infantry changed: squads report nothing on the radio.");
                return;
            }
            squadType = type;
            Plugin.Log.LogInfo("Squads of soldiers report on the radio.");
        }

        public static void Reset()
        {
            squads.Clear();
            nextLook = nextFind = 0f;
        }

        public static bool IsSquad(Unit unit) => unit is GroundVehicle && unit.definition != null && SquadWords.IsSquad(unit.definition.jsonKey);

        public static void Look(FactionHQ ours)
        {
            float now = Speech.Clock;
            if (now < nextLook || !Wanted) return;
            nextLook = now + LookEvery;
            if (now >= nextFind)
            {
                nextFind = now + FindEvery;
                foreach (Unit unit in UnitRegistry.allUnits)
                    if (IsSquad(unit) && !unit.disabled && unit.NetworkHQ == ours && !squads.ContainsKey(unit)) squads[unit] = new SquadTalk();
            }
            gone.Clear();
            foreach (KeyValuePair<Unit, SquadTalk> entry in squads)
            {
                Unit unit = entry.Key;
                Component squad = unit == null || unit.disabled || unit.NetworkHQ != ours ? null : unit.GetComponent(squadType);
                if (squad == null)
                {
                    gone.Add(unit);
                    continue;
                }
                object fight = combat.GetValue(squad);
                string news = entry.Value.Look(new SquadLook
                {
                    OnFoot = Convert.ToInt32(mode.GetValue(squad)) == 0,
                    UnderFire = (bool)underFire.Invoke(fight, null),
                    Alive = Alive(members.GetValue(squad) as Array)
                }, now);
                if (news != null) Tell.From(news, unit, news == SquadWords.Contact ? Seen(attacker.Invoke(fight, null) as Unit) : null);
            }
            foreach (Unit unit in gone) squads.Remove(unit);
        }

        /// <summary>A squad of ours is gone: operations says so.</summary>
        public static void Lost(Unit unit)
        {
            if (Wanted && IsSquad(unit)) Tell.ByCommand(SquadWords.Lost);
        }

        /// <summary>A base is ours now. If soldiers stand there, one of them says it, and nobody else needs to.</summary>
        public static bool Took(Vector3 place)
        {
            if (!Wanted) return false;
            Unit nearest = null;
            float best = BaseRange * BaseRange;
            foreach (Unit unit in squads.Keys)
            {
                if (unit == null || unit.disabled) continue;
                float distance = (unit.transform.position - place).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = unit;
            }
            if (nearest == null) return false;
            Tell.From(SquadWords.Taken, nearest);
            return true;
        }

        private static int Alive(Array soldiers)
        {
            int alive = 0;
            foreach (object soldier in soldiers)
                if (soldier != null && body.GetValue(soldier) is UnitPart part && part != null && part.hitPoints > 0f) alive++;
            return alive;
        }

        /// <summary>What the soldiers call whoever shoots at them, or null.</summary>
        private static string Seen(Unit enemy) => enemy == null ? null : IsSquad(enemy) ? "infantry" : RtsWatch.Called(enemy);
    }
}
