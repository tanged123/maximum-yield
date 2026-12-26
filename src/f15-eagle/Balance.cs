using System;
using System.Collections.Generic;
using System.Linq;

namespace F15Eagle
{
    /// <summary>Shares a total weight over parts so that it balances at a chosen point along the aircraft.</summary>
    internal static class Balance
    {
        /// <summary>
        /// Scales the weights to the total, then moves weight between two groups of parts, in proportion to what each part has,
        /// until the centre of gravity is at the target.
        /// </summary>
        /// <param name="weights">What each part weighs now, for the proportions.</param>
        /// <param name="places">How far forward each part's centre is, in metres.</param>
        /// <param name="group">1 for parts in the forward group, -1 for the aft group, 0 for parts that keep their share.</param>
        /// <param name="most">The largest share of a group's weight that may move.</param>
        internal static float[] Share(IReadOnlyList<float> weights, IReadOnlyList<float> places, IReadOnlyList<int> group, float total, float target, float most)
        {
            float scale = total / weights.Sum();
            float[] shared = weights.Select(weight => weight * scale).ToArray();
            (float fore, float forePlace) = Sum(shared, places, group, 1);
            (float aft, float aftPlace) = Sum(shared, places, group, -1);
            float apart = forePlace - aftPlace;
            if (fore <= 0f || aft <= 0f || apart < 0.5f) throw new ArgumentException("there is nothing to balance with");

            float moved = (target - Centre(shared, places)) * total / apart;
            if (moved < -most * fore || moved > most * aft) throw new ArgumentException($"{moved:0} kg would have to move, which is too much");
            for (int i = 0; i < shared.Length; i++)
                if (group[i] != 0) shared[i] *= group[i] > 0 ? 1f + moved / fore : 1f - moved / aft;
            return shared;
        }

        internal static float Centre(IReadOnlyList<float> weights, IReadOnlyList<float> places) => weights.Select((weight, i) => weight * places[i]).Sum() / weights.Sum();

        private static (float Weight, float Place) Sum(float[] weights, IReadOnlyList<float> places, IReadOnlyList<int> group, int which)
        {
            int[] members = Enumerable.Range(0, weights.Length).Where(i => group[i] == which).ToArray();
            float weight = members.Sum(i => weights[i]);
            return (weight, weight > 0f ? members.Sum(i => weights[i] * places[i]) / weight : 0f);
        }
    }
}
