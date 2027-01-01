using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Makes Overwatch name aircraft by <see cref="SquadronNames"/>. By itself it names them by their role, so that all
    /// fighters are "Viper". The captions, the RTS mode and our own voices all take the name from Overwatch.
    /// </summary>
    internal static class Callsigns
    {
        /// <summary>In a pack's folder: the names that its recordings can say, one on each line.</summary>
        private const string ListFile = "callsigns.txt";

        private static SquadronNames names;
        private static FieldInfo isAircraft, isHelicopter, id, key;

        public static void Install(Harmony harmony, string packs)
        {
            Type roster = AccessTools.TypeByName("Overwatch.Game.CallsignRoster");
            if (roster == null) return; // Overwatch isn't installed
            MethodInfo nameOf = AccessTools.Method(roster, "Override");
            Type unit = nameOf?.GetParameters().FirstOrDefault()?.ParameterType;
            isAircraft = Field(unit, "IsAircraft", typeof(bool));
            isHelicopter = Field(unit, "IsHelicopter", typeof(bool));
            id = Field(unit, "Id", typeof(uint));
            key = Field(unit, "DefinitionKey", typeof(string));
            if (nameOf?.ReturnType != typeof(string) || isAircraft == null || isHelicopter == null || id == null || key == null)
            {
                Plugin.Log.LogWarning("Overwatch changed: it names aircraft by their role again, so a squadron can mix types.");
                return;
            }
            List<string> recorded = Recorded(packs);
            names = new SquadronNames(Uncrewed.Named(UnitTables.Callsign), recorded);
            harmony.Patch(nameOf, postfix: new HarmonyMethod(typeof(Callsigns), nameof(NameBySquadron)));
            Plugin.Log.LogInfo($"One squadron name for each aircraft type, {recorded.Count} of them recorded besides Overwatch's own.");
        }

        private static FieldInfo Field(Type unit, string name, Type type)
        {
            FieldInfo field = unit == null ? null : AccessTools.Field(unit, name);
            return field?.FieldType == type ? field : null;
        }

        private static List<string> Recorded(string packs)
        {
            if (!Directory.Exists(packs)) return new List<string>();
            return Directory.GetFiles(packs, ListFile, SearchOption.AllDirectories).SelectMany(File.ReadAllLines)
                .Select(line => line.Trim()).Where(line => line.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// After Overwatch looked for a name in its settings. What a player set there stays. An id of 0 is no aircraft in the
        /// air but a line in Overwatch's list of all types.
        /// </summary>
        private static void NameBySquadron(object __0, ref string __result)
        {
            if (__result != null || !(bool)isAircraft.GetValue(__0) || (uint)id.GetValue(__0) == 0) return;
            string type = (string)key.GetValue(__0);
            if (!string.IsNullOrEmpty(type)) __result = names.For(type, (bool)isHelicopter.GetValue(__0), Time.time);
        }
    }
}
