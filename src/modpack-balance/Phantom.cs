using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// The F-4E's mod builds its aircraft from the KR-67 while the game loads its unit list. On the way it changes racks that
    /// other aircraft use too: the game's 20 mm gun becomes a tail hook, and whole racks of six bombs cost 3.5M to 5M. Both
    /// are put back here. The aircraft itself gets a radar of its age, and AI pilots get our ready-made loadouts instead of the
    /// author's, which hold cruise missiles, nuclear bombs and the KR-67's best missiles.
    /// </summary>
    internal static class Phantom
    {
        internal const string Key = "F4E_Phantom";

        /// <summary>The F-4J, which our plugin Plane Variants makes from it, would take over the author's loadouts.</summary>
        private const string Navy = "MY_F4J";
        private const string Base = "Multirole1";

        /// <summary>In metres. The MiG-21K, the FS-12 and the F-15D have the same. The author's is 135 km, more than any fighter in the game.</summary>
        internal const float RadarRange = 40000f;

        /// <summary>In km/h, what the encyclopedia shows: Mach 2.2. The author's 3060 is faster than a MiG-31.</summary>
        internal const float TopSpeed = 2370f;

        private static readonly AccessTools.FieldRef<Radar, float> Cone = AccessTools.FieldRefAccess<Radar, float>("radarCone");
        private static readonly AccessTools.FieldRef<Radar, float> JamTolerance = AccessTools.FieldRefAccess<Radar, float>("jamTolerance");

        /// <summary>What <see cref="SetAiLoadouts"/> wrote last, to see whether the mod has replaced it since.</summary>
        private static readonly Dictionary<string, StandardLoadout[]> aiLoadouts = new Dictionary<string, StandardLoadout[]>();

        internal static void BeforeCreate(Encyclopedia __0, out Dictionary<WeaponMount, (bool Hook, float Cost)> __state)
        {
            __state = new Dictionary<WeaponMount, (bool, float)>();
            foreach (WeaponMount mount in Resources.FindObjectsOfTypeAll<WeaponMount>().Concat(__0.weaponMounts).Where(mount => mount != null))
                __state[mount] = (mount.tailHook, mount.emptyCost);
        }

        internal static void AfterCreate(Encyclopedia __0, Dictionary<WeaponMount, (bool Hook, float Cost)> __state)
        {
            int racks = PutBack(__state);
            AircraftDefinition phantom = Find(__0, Key);
            if (phantom == null) return; // its mod has logged why
            SetRadar(phantom, Find(__0, Base));
            if (phantom.aircraftInfo != null) phantom.aircraftInfo.maxSpeed = TopSpeed;
            Plugin.Log.LogInfo($"F-4E: {racks} racks of other aircraft put back as they were, radar range {RadarRange / 1000f:0} km.");
        }

        /// <summary>Undoes what was done to racks that existed before. The mod's own racks are new, so they are not in the list.</summary>
        internal static int PutBack(Dictionary<WeaponMount, (bool Hook, float Cost)> before)
        {
            int changed = 0;
            foreach (KeyValuePair<WeaponMount, (bool Hook, float Cost)> rack in before)
            {
                if (rack.Key == null || rack.Key.tailHook == rack.Value.Hook && rack.Key.emptyCost == rack.Value.Cost) continue;
                rack.Key.tailHook = rack.Value.Hook;
                rack.Key.emptyCost = rack.Value.Cost;
                changed++;
            }
            return changed;
        }

        private static void SetRadar(AircraftDefinition phantom, AircraftDefinition ifrit)
        {
            Radar theirs = phantom.unitPrefab.GetComponentInChildren<Radar>(true), game = ifrit?.unitPrefab.GetComponentInChildren<Radar>(true);
            if (theirs == null || game == null) return;
            RadarParams values = game.RadarParameters;
            values.maxRange = RadarRange;
            theirs.RadarParameters = values;
            Cone(theirs) = Cone(game);
            JamTolerance(theirs) = JamTolerance(game);
        }

        /// <summary>
        /// What AI pilots fly without Equalizer. The mod can write its own list again while the game loads, so this
        /// is safe to repeat. Returns whether anything changed.
        /// </summary>
        internal static bool SetAiLoadouts(Encyclopedia book) => SetAiLoadouts(Find(book, Key)) | SetAiLoadouts(Find(book, Navy));

        private static bool SetAiLoadouts(AircraftDefinition phantom)
        {
            AircraftParameters parameters = phantom?.aircraftParameters;
            if (parameters == null || aiLoadouts.TryGetValue(phantom.jsonKey, out StandardLoadout[] last) && parameters.StandardLoadouts == last) return false;
            StandardLoadout[] ours = ReadyLoadouts.For(phantom).Where(entry => !entry.disabled).ToArray();
            if (ours.Length == 0) return false;
            foreach (StandardLoadout entry in ours) ReadyLoadouts.Copyable(entry.loadout);
            parameters.StandardLoadouts = aiLoadouts[phantom.jsonKey] = ours;
            return true;
        }

        private static AircraftDefinition Find(Encyclopedia book, string key)
        {
            return book.aircraft.FirstOrDefault(aircraft => aircraft != null && string.Equals(aircraft.jsonKey, key, StringComparison.Ordinal));
        }
    }
}
