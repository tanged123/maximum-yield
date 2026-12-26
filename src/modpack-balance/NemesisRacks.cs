using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Bigger bay racks for the AGM-111 Nemesis on bombers. The weapon's own racks hold two, and the Centurion and Praetor
    /// hold eight in bays that have room for more. Fighters keep their racks, because more would stick out.
    /// </summary>
    internal static class NemesisRacks
    {
        /// <summary>The weapon's own bay rack, whose missile is copied into the new ones.</summary>
        internal const string Donor = "Aryx_FastAShM1_double_internal";

        /// <summary>One missile in a rack: the middle of its body from where the rack hangs, in metres, and how far it drops before its motor starts.</summary>
        internal readonly struct Slot
        {
            internal readonly Vector3 Middle;
            internal readonly float Drop;

            internal Slot(Vector3 middle, float drop)
            {
                Middle = middle;
                Drop = drop;
            }
        }

        internal sealed class Rack
        {
            internal readonly string Key;
            internal readonly string Aircraft;
            internal readonly string[] Stations;

            /// <summary>In the order of release: the lowest layer first, so that no missile drops onto another.</summary>
            internal readonly Slot[] Slots;

            internal Rack(string key, string aircraft, string[] stations, Slot[] slots)
            {
                Key = key;
                Aircraft = aircraft;
                Stations = stations;
                Slots = slots;
            }
        }

        /// <summary>The missile's body with fins, in metres, and its middle seen from the missile's own origin.</summary>
        internal static readonly Vector3 Size = new Vector3(0.8265f, 0.548f, 6.026f);
        internal static readonly Vector3 Middle = new Vector3(0f, -0.001f, 0.332f);

        private const float Gap = 0.08f;

        /// <summary>
        /// The room in each bay was measured from other racks that the bay already carries: 48 AShM-300 in the Praetor, the
        /// ballistic missiles in the Centurion, and four AShM-300 or two ALND-4 in the others.
        /// </summary>
        internal static readonly Rack[] All =
        {
            new Rack("mpb_nemesis_x16", "baanish_praetor", new[] { "Bay 1", "Bay 2", "Bay 3", "Bay 4" },
                Layers(-1.207f, 4.08f, 0f, 0f, 4, 4, 4, 4)),
            new Rack("mpb_nemesis_x10_fwd", "baanish_centurion", new[] { "Forward Bay" }, Layers(-1.578f, 1.19f, 0.63f, -1f, 2, 2, 3, 3)),
            new Rack("mpb_nemesis_x10_aft", "baanish_centurion", new[] { "Aft Bay" }, Layers(-1.578f, 1.19f, 0.63f, 0f, 2, 2, 3, 3)),
            new Rack("mpb_nemesis_x4", "Darkreach", new[] { "Inner Weapon Bays (Combined)" }, Stack()),
            new Rack("mpb_nemesis_x4", "FastBomber1", new[] { "Combined Weapon Bays" }, Stack()),
            new Rack("mpb_nemesis_x4", "PB22Trident", new[] { "Combined Weapon Bays" }, Stack())
        };

        private static Slot[] Stack()
        {
            return Layers(-0.474f, 2f, 1f, 0f, 2, 2);
        }

        /// <summary>
        /// Layers from the bottom up, each with its number of missiles side by side. Layers of three can only stand where the
        /// bay is widest, which is <paramref name="wideSlide"/> along it.
        /// </summary>
        private static Slot[] Layers(float lowest, float drop, float dropPerLayer, float wideSlide, params int[] columns)
        {
            var slots = new List<Slot>();
            for (int layer = 0; layer < columns.Length; layer++)
                for (int column = 0; column < columns[layer]; column++)
                {
                    float x = (column - (columns[layer] - 1) / 2f) * (Size.x + Gap);
                    float z = layer > 0 ? wideSlide : 0f;
                    slots.Add(new Slot(new Vector3(x, lowest + layer * (Size.y + Gap), z), drop + layer * dropPerLayer));
                }
            return slots.ToArray();
        }

        /// <summary>
        /// Makes the racks once the weapon is loaded, and offers each on its stations. Returns how many options were added.
        /// Safe to repeat: mods finish their aircraft at different times while the game loads.
        /// </summary>
        internal static int AddOptions(Encyclopedia book)
        {
            int added = 0;
            foreach (Rack rack in All)
            {
                AircraftDefinition definition = book.aircraft.FirstOrDefault(a => a != null && a.jsonKey == rack.Aircraft);
                if (definition == null || definition.unitPrefab == null) continue;
                if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) continue;
                WeaponMount mount = Find(book, rack);
                if (mount == null) continue;
                foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                {
                    if (station?.weaponOptions == null || !rack.Stations.Contains(station.name)) continue;
                    if (station.weaponOptions.Any(option => option != null && option.jsonKey == rack.Key)) continue;
                    station.weaponOptions.Add(mount);
                    added++;
                }
            }
            return added;
        }

        private static WeaponMount Find(Encyclopedia book, Rack rack)
        {
            if (Encyclopedia.WeaponLookup == null || book.IndexLookup == null) return null;
            if (Encyclopedia.WeaponLookup.TryGetValue(rack.Key, out WeaponMount known) && known != null) return known;
            if (!Encyclopedia.WeaponLookup.TryGetValue(Donor, out WeaponMount donor) || donor == null || donor.prefab == null) return null;
            MountedMissile missile = donor.prefab.GetComponentInChildren<MountedMissile>(true);
            if (missile == null || missile.info == null) return null;

            float[] drops = rack.Slots.Select(slot => slot.Drop).ToArray();
            Vector3[] places = rack.Slots.Select(slot => slot.Middle).ToArray();
            return RackBuilder.Register(book, RackBuilder.Build(rack.Key, missile, Middle, places, place => drops[Array.IndexOf(places, place)], 4f));
        }
    }
}
