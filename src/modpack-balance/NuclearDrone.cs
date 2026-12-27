using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;

namespace ModpackBalance
{
    /// <summary>
    /// Makes the FQ-20AN, the Vortex mod's uncrewed nuclear bomber, an ordinary aircraft. Its mod turns the whole drone into
    /// the bomb: firing starts a countdown, a lost drone still explodes, and the camera and map take over. Here it has one
    /// GPO-N (1.5kt) of the game in its bay instead, dropped like any other bomb and bought and limited like one.
    ///
    /// The mod sets all of that up in one method while it builds the drone, so this takes the method's place. Everything else
    /// the mod does with the drone's bomb waits for the parts that method adds, and stays asleep without them.
    /// </summary>
    internal static class NuclearDrone
    {
        internal const string Key = "JP_FQ20_AN";
        internal const string Bomb = "nuclearBomb1_internal";

        /// <summary>The mod's screens look for exactly one place with this name.</summary>
        internal const string Bay = "Strategic bay";
        private const string InnerBays = "Weapon Bays (inner)", OuterBays = "Weapon Bays (outer)", Cannon = "gun_20mm_internal_500";
        private const int Inner = 1, Outer = 2;

        internal const string LoadoutName = "Nuclear strike";
        private const float Fuel = 0.75f;

        internal static bool Is(AircraftDefinition aircraft) => aircraft != null && aircraft.jsonKey == Key;

        /// <summary>Whether it has our bay, and not its mod's charges because the setting is off.</summary>
        internal static bool IsOrdinary(HardpointSet[] stations) =>
            stations.Any(station => station?.name == Bay && station.weaponOptions.Any(mount => mount != null && mount.jsonKey == Bomb));

        /// <summary>Takes the place of the mod's AnBay.Configure(book, definition, aircraft, holder).</summary>
        internal static bool BeforeConfigure(AircraftDefinition __1, Aircraft __2)
        {
            Configure(__1, __2, Encyclopedia.WeaponLookup[Bomb]);
            Plugin.Log.LogInfo("FQ-20AN: carries one GPO-N (1.5kt) as an ordinary bomb.");
            return false;
        }

        /// <summary>
        /// One bay with one bomb. The drone keeps the real left inner bay with its doors, and loses the other three. An
        /// exception stops the mod from adding the drone, which is better than one with the wrong bays.
        /// </summary>
        internal static void Configure(AircraftDefinition definition, Aircraft aircraft, WeaponMount bomb)
        {
            HardpointSet[] stations = aircraft.weaponManager.hardpointSets;
            if (stations.Length <= Outer || stations[Inner].name != InnerBays || stations[Outer].name != OuterBays)
                throw new InvalidOperationException("The FQ-20AN's weapon bays have changed.");

            HardpointSet bay = stations[Inner];
            bay.name = Bay;
            bay.hardpoints = bay.hardpoints.Take(1).ToList();
            bay.weaponOptions = new List<WeaponMount> { null, bomb };
            bay.precludingHardpointSets = new List<byte>();
            bay.SymmetryWithPrev = false;

            stations = aircraft.weaponManager.hardpointSets = stations.Where((station, i) => i != Outer).ToArray();
            int number = 0;
            foreach (HardpointSet station in stations)
            {
                station.precludingHardpointSets = station.precludingHardpointSets.Where(other => other != Inner && other != Outer)
                    .Select(other => (byte)(other > Outer ? other - 1 : other)).ToList();
                foreach (Hardpoint place in station.hardpoints) place.HardpointIndex = number++;
            }

            definition.description = "An uncrewed Vortex, flown from the ground, that gives up three of its four weapon bays for the equipment to carry "
                + "one tactical nuclear bomb. Its antennas make it far easier to see on radar than the crewed versions. Jamming can cut its link: "
                + "its autopilot then flies it until the link is back.";
            definition.aircraftParameters.DefaultPlayerLoadout = Armed(stations);
            definition.aircraftParameters.StandardLoadouts = Loadouts(stations);
        }

        /// <summary>The loadout with the bomb, for players only. It isn't known how well the AI flies the drone.</summary>
        internal static StandardLoadout[] Loadouts(HardpointSet[] stations)
        {
            return new[] { new StandardLoadout { Name = LoadoutName, disabled = true, loadout = Armed(stations), FuelRatio = Fuel } };
        }

        private static Loadout Armed(HardpointSet[] stations)
        {
            return ReadyLoadouts.Copyable(new Loadout(stations.Select(station =>
            {
                WeaponMount mount = station.weaponOptions.FirstOrDefault(option => option != null && (option.jsonKey == Bomb && station.name == Bay || option.jsonKey == Cannon));
                return mount != null ? new Loadout.Mount(mount) : Loadout.Mount.Empty;
            }).ToList()));
        }

        /// <summary>Other mods add their weapons to every aircraft. The bay takes the one bomb, and the other places nothing nuclear.</summary>
        internal static bool Refuses(HardpointSet station, WeaponMount mount)
        {
            return station.name == Bay ? mount.jsonKey != Bomb : ModpackBalance.Loadouts.IsNuclear(mount.info);
        }

        /// <summary>
        /// Leaving the drone gives it up, as with the game's own. Its mod would hand it to the AI, which then flies on with a
        /// nuclear bomb that nobody ordered it to drop.
        /// </summary>
        internal static bool BeforeHandOff(Aircraft __0, ref bool __result)
        {
            if (__0 == null || !Is(__0.definition as AircraftDefinition)) return true;
            __result = false;
            return false;
        }

        /// <summary>No radiation sign beside its name.</summary>
        internal static bool NoBadge() => false;
    }
}
