using System;
using System.Collections.Generic;
using System.Linq;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Gives every aircraft type a radio name of its own, so that a squadron flies one kind of aircraft: all F-15s are
    /// "Longhorn", whatever else is in the air. Variants with the same callsign in their record are one squadron.
    /// </summary>
    /// <remarks>
    /// A name that nobody has recorded would leave its pilots silent. Until a type's own name is recorded, it borrows one that
    /// is, and that no other type is using.
    /// </remarks>
    internal sealed class SquadronNames
    {
        /// <summary>The names that Overwatch 1.12 has recordings for, in the order in which planes and helicopters borrow them.</summary>
        private static readonly string[] ForPlanes =
        {
            "Viper", "Hornet", "Maverick", "Warlock", "Spectre", "Bandit", "Mustang", "Colt", "Nomad", "Hawg",
            "Mystic", "Mage", "Wizard", "Junebug", "Bigbird", "Donkey", "Scout", "Gunfighter", "Cujo", "Dustoff"
        };

        private static readonly string[] ForHelicopters = { "Cujo", "Gunfighter", "Scout", "Dustoff" };

        /// <summary>How long after its last aircraft was seen a squadron keeps its name to itself, in seconds.</summary>
        private const float Rest = 60f;

        private readonly Dictionary<string, string> own;
        private readonly HashSet<string> recorded;
        private readonly Dictionary<string, (string Squadron, float Seen)> holders = new Dictionary<string, (string, float)>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <param name="own">The name in each aircraft's record.</param>
        /// <param name="recorded">Names with recordings, besides Overwatch's.</param>
        public SquadronNames(Dictionary<string, string> own, IEnumerable<string> recorded)
        {
            this.own = own;
            this.recorded = new HashSet<string>(ForPlanes.Concat(recorded), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The name for an aircraft of this type that is in the air now, in seconds on any clock that only runs forward.
        /// Null if every name is in use.
        /// </summary>
        public string For(string type, bool helicopter, float now)
        {
            // Variants share the name in their records, and so belong to one squadron even while they borrow another.
            string wanted = own.TryGetValue(type, out string word) ? word : null;
            string squadron = wanted ?? type;
            if (!names.TryGetValue(squadron, out string name) || holders[name].Squadron != squadron)
            {
                name = Pick(wanted, helicopter, now);
                if (name == null) return null;
                names[squadron] = name;
            }
            holders[name] = (squadron, now);
            return name;
        }

        private string Pick(string wanted, bool helicopter, float now)
        {
            if (wanted != null && recorded.Contains(wanted) && IsFree(wanted, now)) return wanted;
            return (helicopter ? ForHelicopters.Concat(ForPlanes) : ForPlanes)
                .Where(name => IsFree(name, now))
                .OrderBy(name => holders.TryGetValue(name, out var last) ? last.Seen : float.MinValue) // stable: unused ones stay in order
                .FirstOrDefault();
        }

        private bool IsFree(string name, float now) => !holders.TryGetValue(name, out var holder) || now - holder.Seen > Rest;
    }
}
