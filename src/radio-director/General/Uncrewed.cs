using System.Collections.Generic;
using System.Linq;

namespace RadioDirector.Battlefield
{
    /// <summary>
    /// Which units have nobody aboard. No person speaks for them and nobody looks for their parachute. A drone can't be told by
    /// its pilots: the game puts a pilot into everything that the computer flies.
    /// </summary>
    internal static class Uncrewed
    {
        /// <summary>The radio name of drones without one in their record. Without it they would borrow a crewed squadron's.</summary>
        private const string Squadron = "Gopher";

        /// <summary>Drones that fly only as somebody's load or wingman, so that the pack has no full record of them.</summary>
        private static readonly string[] Carried = { "JP_FQ20_A", "baanish_q4l_beacon", "baanish_q4d_volley" };

        private static readonly HashSet<string> keys = new HashSet<string>(UnitTables.Drones.Concat(Carried));

        public static bool Is(UnitDefinition definition) => definition != null && IsKey(definition.jsonKey);

        public static bool IsKey(string key) => key != null && keys.Contains(key);

        /// <summary>Whether a callsign, such as "Gopher 1-1", belongs to a drone.</summary>
        public static bool IsCallsign(string callsign)
        {
            int number = callsign == null ? -1 : callsign.LastIndexOf(' ');
            return number > 0 && UnitTables.Uncrewed.Contains(callsign.Substring(0, number));
        }

        /// <summary>The squadron names of the records, and one for every other drone.</summary>
        public static Dictionary<string, string> Named(Dictionary<string, string> callsigns)
        {
            var all = new Dictionary<string, string>(callsigns);
            foreach (string key in keys)
                if (!all.ContainsKey(key)) all[key] = Squadron;
            return all;
        }
    }
}
