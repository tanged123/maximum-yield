using System;
using System.Collections.Generic;
using System.Linq;

namespace AceTiers
{
    /// <summary>One weapon that a station can carry.</summary>
    internal sealed class Option
    {
        /// <summary>The game's own object for it.</summary>
        internal object Mount;
        internal string Name;
        /// <summary>Rounds on the whole station, so both wings of a pair together.</summary>
        internal int Rounds;
        /// <summary>Millions per round.</summary>
        internal float Price;
        internal bool AirMissile;
        internal bool Radar;
        internal bool Gun;
        /// <summary>Can hurt aircraft at all.</summary>
        internal bool AntiAir;
    }

    internal sealed class Station
    {
        internal readonly List<Option> Options = new List<Option>();
        /// <summary>Stations that must stay empty when this one is loaded.</summary>
        internal readonly HashSet<int> Excludes = new HashSet<int>();
        /// <summary>The other side of the same aircraft carries the same.</summary>
        internal bool MirrorsPrevious;
    }

    internal sealed class WeaponLimits
    {
        internal int MostMissiles;
        internal float HighestPrice = float.PositiveInfinity;
        internal HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Super weapons to carry. Empty for everyone but a boss.</summary>
        internal HashSet<string> Super = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Take the strongest missiles and the fullest racks, not any that fit.</summary>
        internal bool Best;
    }

    /// <summary>Loads an ace's stations for its tier. Knows nothing of the game, so check/ can test it.</summary>
    internal static class WeaponRules
    {
        /// <summary>The same super weapon goes on this many stations at most, so that a boss brings different ones.</summary>
        internal const int MostOfOneSuper = 2;

        /// <summary>One entry per station, null for empty. Null when nothing on the aircraft can shoot at aircraft.</summary>
        internal static Option[] Load(IReadOnlyList<Station> stations, WeaponLimits limits, Random random)
        {
            var load = new Option[stations.Count];
            for (int i = 0; i < stations.Count; i++)
            {
                if (!Free(stations, load, i)) continue;
                load[i] = stations[i].Options.Where(option => option.AntiAir && limits.Super.Contains(option.Name))
                    .Select(option => new { option, used = load.Count(other => other != null && Same(other, option)) })
                    .Where(item => item.used < MostOfOneSuper)
                    .OrderBy(item => item.used).ThenBy(_ => random.Next())
                    .Select(item => item.option).FirstOrDefault();
            }

            int radar = 0, heat = 0;
            for (int i = 0; i < stations.Count; i++)
            {
                if (load[i] != null || !Free(stations, load, i)) continue;
                int room = limits.MostMissiles - radar - heat;
                var fitting = stations[i].Options.Where(option => option.AirMissile && option.Rounds <= room
                    && option.Price <= limits.HighestPrice && !limits.Never.Contains(option.Name) && !limits.Super.Contains(option.Name)).ToList();
                if (fitting.Count > 0)
                {
                    load[i] = Mirrored(stations, load, i, fitting) ?? Pick(fitting, radar >= 2 * heat && radar > 0, limits.Best, random);
                    if (load[i].Radar) radar += load[i].Rounds; else heat += load[i].Rounds;
                }
                else
                {
                    load[i] = stations[i].Options.FirstOrDefault(option => option.Gun && option.AntiAir && !limits.Never.Contains(option.Name) && !limits.Super.Contains(option.Name));
                }
            }
            return load.Any(option => option != null) ? load : null;
        }

        private static Option Pick(List<Option> fitting, bool wantHeat, bool best, Random random)
        {
            var kind = fitting.Where(option => option.Radar != wantHeat).ToList();
            if (kind.Count == 0) kind = fitting;
            var weapons = kind.GroupBy(option => option.Name, StringComparer.OrdinalIgnoreCase).ToList();
            if (best) weapons = weapons.OrderByDescending(weapon => weapon.Max(option => option.Price)).Take(2).ToList();
            var racks = weapons[random.Next(weapons.Count)].OrderBy(option => option.Rounds).ToList();
            return best ? racks[racks.Count - 1] : racks[0];
        }

        private static Option Mirrored(IReadOnlyList<Station> stations, Option[] load, int index, List<Option> fitting)
        {
            if (!stations[index].MirrorsPrevious || index == 0 || load[index - 1] == null) return null;
            Option other = load[index - 1];
            return fitting.FirstOrDefault(option => Same(option, other) && option.Rounds == other.Rounds);
        }

        private static bool Free(IReadOnlyList<Station> stations, Option[] load, int index)
        {
            for (int i = 0; i < load.Length; i++)
                if (load[i] != null && (stations[index].Excludes.Contains(i) || stations[i].Excludes.Contains(index))) return false;
            return true;
        }

        private static bool Same(Option one, Option other) => string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase);
    }
}
