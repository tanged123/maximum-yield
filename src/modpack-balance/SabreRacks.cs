using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Two AAM-45 Sabres for each large bay of the XF-72. Its bays are 4 m long and the FS-41's missile is 4.3 m, so on the
    /// rack it hangs slightly smaller than it is. What flies off is the full missile.
    /// </summary>
    internal static class SabreRacks
    {
        internal const string Aircraft = "BS_Nightjar";

        /// <summary>The FS-41's bay rack, whose missile is copied into the new ones. Its fins are folded.</summary>
        internal const string Donor = "Aryx_Missile_AAM45_Double_Internal";

        /// <summary>The missile's size with folded fins, in metres, its middle seen from its own origin, and how much of that size it has on the rack.</summary>
        internal static readonly Vector3 Size = new Vector3(0.43f, 0.43f, 4.29f), Middle = new Vector3(0f, -0.01f, 0.165f);
        internal const float Scale = 0.93f;

        private const float Apart = 0.22f, Drop = 1f, Speed = 4f;

        internal readonly struct Rack
        {
            internal readonly string Key, Station;

            /// <summary>The middle between both missiles, seen from where the bay's racks hang.</summary>
            internal readonly float Height, Forward;

            internal Rack(string key, string station, float height, float forward)
            {
                Key = key;
                Station = station;
                Height = height;
                Forward = forward;
            }

            internal Vector3[] Places => new[] { new Vector3(Apart, Height, Forward), new Vector3(-Apart, Height, Forward) };
        }

        /// <summary>Each bay hangs its racks at another place, and neither from its own middle. Measured on the XF-72's model.</summary>
        internal static readonly Rack[] All =
        {
            new Rack("mpb_sabre_x2_fwd", "Forward Weapon Bay", -0.12f, 0.29f),
            new Rack("mpb_sabre_x2_aft", "Rear Weapon Bay", -0.13f, 0.125f)
        };

        /// <summary>Offers each rack on its bay, once both mods have loaded. Returns how many were added. Safe to repeat.</summary>
        internal static int AddOptions(Encyclopedia book)
        {
            AircraftDefinition definition = book.aircraft.FirstOrDefault(a => a != null && a.jsonKey == Aircraft);
            if (definition == null || definition.unitPrefab == null) return 0;
            if (!definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) return 0;
            int added = 0;
            foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                foreach (Rack rack in All)
                {
                    if (station?.weaponOptions == null || station.name != rack.Station) continue;
                    if (station.weaponOptions.Any(option => option != null && option.jsonKey == rack.Key)) continue;
                    WeaponMount mount = Find(book, rack);
                    if (mount == null) continue;
                    station.weaponOptions.Add(mount);
                    added++;
                }
            return added;
        }

        private static WeaponMount Find(Encyclopedia book, Rack rack)
        {
            Dictionary<string, WeaponMount> known = Encyclopedia.WeaponLookup;
            if (known == null || book.IndexLookup == null) return null;
            if (known.TryGetValue(rack.Key, out WeaponMount made) && made != null) return made;
            if (!known.TryGetValue(Donor, out WeaponMount donor) || donor == null || donor.prefab == null) return null;
            MountedMissile missile = donor.prefab.GetComponentInChildren<MountedMissile>(true);
            if (missile == null || missile.info == null) return null;

            WeaponMount mount = RackBuilder.Build(rack.Key, missile, Middle * Scale, rack.Places, _ => Drop, Speed);
            foreach (MountedMissile copy in mount.prefab.GetComponentsInChildren<MountedMissile>(true)) copy.transform.localScale = Vector3.one * Scale;
            return RackBuilder.Register(book, mount);
        }
    }
}
