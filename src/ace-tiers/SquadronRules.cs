using System;
using System.Collections.Generic;
using System.Linq;

namespace AceTiers
{
    /// <summary>Which tier a random squadron gets, and which jet it flies. Knows nothing of the game, so check/ can test it.</summary>
    internal static class SquadronRules
    {
        /// <summary>Chance in percent of tier 1, 2 and 3 for the first, second, third and every later squadron of a mission.</summary>
        internal static readonly int[][] Odds =
        {
            new[] { 75, 25, 0 },
            new[] { 35, 50, 15 },
            new[] { 10, 55, 35 },
            new[] { 0, 40, 60 }
        };

        /// <param name="launched">How many squadrons this mission has already had.</param>
        /// <param name="roll">0 up to but not including 100.</param>
        internal static int RollTier(int launched, int highest, double roll)
        {
            int[] odds = Odds[Math.Max(0, Math.Min(launched, Odds.Length - 1))];
            int tier = roll < odds[0] ? 1 : roll < odds[0] + odds[1] ? 2 : 3;
            return Math.Max(1, Math.Min(tier, highest));
        }

        /// <summary>The highest tier that may appear by itself as the squadron after this many. The first is never a boss.</summary>
        internal static int HighestTier(int launched) => Odds[Math.Max(0, Math.Min(launched, Odds.Length - 1))][2] == 0 ? 2 : 3;

        /// <summary>The tier of an ace's weapons.</summary>
        /// <param name="squadron">Tier of its squadron.</param>
        /// <param name="jet">Tier of the jet it flies.</param>
        /// <param name="handmade">From a squadron file: such a squadron flies what its file says, whatever the jet's tier.</param>
        /// <param name="ours">One of our own files, which are meant to be bosses in any jet.</param>
        internal static int WeaponTier(int squadron, int jet, bool handmade, bool ours) => !handmade ? squadron : ours ? Math.Max(squadron, jet) : jet;

        /// <summary>Whether an ace of a boss squadron carries super weapons. A pair has no wingman: both are the boss.</summary>
        internal static bool Boss(bool lead, int namedPilots) => lead || namedPilots == 2;

        /// <summary>
        /// One of the jets, leaving out the ones flown last. When all have been flown lately, the one that was longest ago.
        /// </summary>
        /// <param name="recent">Jets flown lately, the latest last.</param>
        internal static string PickJet(IReadOnlyList<string> jets, IReadOnlyList<string> recent, Random random)
        {
            if (jets.Count == 0) return null;
            var fresh = jets.Where(jet => !recent.Contains(jet)).ToList();
            if (fresh.Count > 0) return fresh[random.Next(fresh.Count)];
            return jets.OrderBy(jet => recent.ToList().LastIndexOf(jet)).First();
        }
    }
}
