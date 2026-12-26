using System;
using HarmonyLib;
using NuclearOption.Networking;

namespace ModpackBalance
{
    /// <summary>
    /// Adds rank 7. The game keeps the score each rank needs in a list on every player, which ends at rank 6 with 240.
    /// It takes the highest rank from the length of that list, so one more entry is all a new rank needs.
    /// Rank unlocks the free requisition of an aircraft. Buying one only takes money, at any rank.
    /// </summary>
    internal static class Ranks
    {
        internal const int Highest = 7;

        private static readonly AccessTools.FieldRef<Player, float[]> Scores = AccessTools.FieldRefAccess<Player, float[]>("rankThresholds");

        private static float score;

        internal static void Install(Harmony harmony, float highestScore)
        {
            score = highestScore;
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Player), "Awake"), prefix: new HarmonyMethod(typeof(Ranks), nameof(BeforeAwake)));
        }

        /// <summary>Leaves the list alone if a game update or another mod has already added a rank.</summary>
        private static void BeforeAwake(Player __instance)
        {
            float[] scores = Scores(__instance);
            if (scores == null || scores.Length != Highest || scores[scores.Length - 1] >= score) return;
            Array.Resize(ref scores, Highest + 1);
            scores[Highest] = score;
            Scores(__instance) = scores;
        }
    }
}
