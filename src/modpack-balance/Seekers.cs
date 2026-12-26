using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace ModpackBalance
{
    /// <summary>
    /// Gives the PL-15E, PL-16E and PL-17E the radar seeker of the AIM-174B from the same pack. Their own holds a lock through
    /// jamming and hard turns that shake off the game's radar missiles. Range, speed and warhead stay as their author made them.
    /// </summary>
    internal static class Seekers
    {
        internal static readonly HashSet<string> Missiles = new HashSet<string> { "PL15_Missile", "PL16_Missile", "PL17_Missile" };

        /// <summary>The AIM-174B's radar: 22 km against the game's 15 km, and otherwise like the game's.</summary>
        internal static readonly RadarParams Radar = new RadarParams(maxRange: 22000f, maxSignal: 4f, minSignal: 0.5f, clutterFactor: 0.08f, dopplerFactor: 0.08f);

        /// <summary>How much jamming the seeker takes before it is blinded, from 0 to 1. The PL missiles ship with 0.91.</summary>
        internal const float JamTolerance = 0.85f;

        /// <summary>Distance in metres at which the seeker switches on. It must lie within the radar's range.</summary>
        internal const float SwitchOn = 20000f;

        private static readonly AccessTools.FieldRef<ARHSeeker, RadarParams> RadarOf = AccessTools.FieldRefAccess<ARHSeeker, RadarParams>("radarParameters");
        private static readonly AccessTools.FieldRef<ARHSeeker, float> JamToleranceOf = AccessTools.FieldRefAccess<ARHSeeker, float>("jamTolerance");
        private static readonly AccessTools.FieldRef<ARHSeeker, float> SwitchOnOf = AccessTools.FieldRefAccess<ARHSeeker, float>("terminalRange");

        /// <summary>Changes the missiles that racks launch and returns how many. Running it again changes nothing.</summary>
        internal static int Apply(Encyclopedia book)
        {
            if (book.weaponMounts == null) return 0;
            int changed = 0;
            foreach (WeaponInfo info in book.weaponMounts.Where(mount => mount != null && mount.info != null).Select(mount => mount.info))
            {
                if (info.weaponPrefab == null || !info.weaponPrefab.TryGetComponent(out Missile missile)) continue;
                if (missile.definition == null || !Missiles.Contains(missile.definition.jsonKey ?? "")) continue;
                if (!info.weaponPrefab.TryGetComponent(out ARHSeeker seeker) || RadarOf(seeker).Equals(Radar)) continue;
                RadarOf(seeker) = Radar;
                JamToleranceOf(seeker) = JamTolerance;
                SwitchOnOf(seeker) = SwitchOn;
                changed++;
            }
            return changed;
        }
    }
}
