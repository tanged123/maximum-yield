using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// The Atlas Class Arsenal Ship of Baanish Industries has 120 AShM-300s in its deck cells and 60 more below deck, sent off
    /// in waves of 16, while a cruiser sinks after about four hits. It keeps <see cref="Missiles"/> in the deck cells and none
    /// below: the state that its own mod knows from a ship that has fired the rest. Supply ships refill it up to that number.
    /// </summary>
    internal static class ArsenalShip
    {
        internal const string Key = "baanish_arsenal_188";
        internal const int Missiles = 64;

        /// <summary>The mod's number for the anti-ship missiles, against 1 for its air defence.</summary>
        private const int Strike = 0;

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Safe to repeat. Returns true if the ship changed.</summary>
        internal static bool Apply(Encyclopedia book)
        {
            ShipDefinition ship = book.ships.FirstOrDefault(one => one != null && one.jsonKey == Key);
            if (ship?.unitPrefab == null) return false;
            object cells = ship.unitPrefab.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(part => part != null && part.GetType().Name == "MissileCells");
            if (cells == null || !Trim(cells, Missiles)) return false;
            ship.description = ship.description?.Replace("120 AShM-300s", Missiles + " AShM-300s").Replace("with 60 and 80 more below deck", "with 80 more RAM-45s below deck");
            return true;
        }

        /// <param name="cells">The mod's record of which cell is loaded and what lies below deck.</param>
        internal static bool Trim(object cells, int missiles)
        {
            Type type = cells.GetType();
            var launchers = (Array)Field(type, "launchers").GetValue(cells);
            var loaded = (bool[])Field(type, "loaded").GetValue(cells);
            Weapon[] strike = launchers.Cast<Weapon>().Where(launcher => Number(launcher, "Kind") == Strike).ToArray();
            if (strike.Length == 0 || strike.Sum(launcher => Number(launcher, "Cells")) <= missiles) return false;
            for (int i = 0; i < strike.Length; i++)
            {
                int first = Number(strike[i], "First"), had = Number(strike[i], "Cells");
                int keeps = Math.Min(had, missiles / strike.Length + (i < missiles % strike.Length ? 1 : 0));
                for (int cell = first + keeps; cell < first + had; cell++) loaded[cell] = false;
                Field(strike[i].GetType(), "Cells").SetValue(strike[i], keeps);
                strike[i].ammo = keeps;
            }
            // Both lists go store by store, each with its anti-ship missiles first.
            foreach (string name in new[] { "spares", "capacity" })
            {
                var below = (int[])Field(type, name).GetValue(cells);
                for (int i = Strike; i < below.Length; i += 2) below[i] = 0;
            }
            return true;
        }

        private static int Number(object launcher, string field) => (int)Field(launcher.GetType(), field).GetValue(launcher);

        private static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, Any) ?? throw new MissingFieldException(type.Name, name);
        }
    }
}
