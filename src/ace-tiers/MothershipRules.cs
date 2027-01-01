using System;
using System.Collections.Generic;

namespace AceTiers
{
    /// <summary>Where a squadron's motherships circle and how many drones they send. Knows nothing of the game, so check/ can test it.</summary>
    internal static class MothershipRules
    {
        /// <summary>Metres between the target and the middle of their circle. The circle's radius is what the mothership mod flies.</summary>
        internal const float Standoff = 32000f, Circle = 11000f;
        /// <summary>Metres to the target from which they launch.</summary>
        internal const float Reach = 65000f;
        /// <summary>Drones that go for the squadron's target together. The others look for targets of their own.</summary>
        internal const int Swarm = 8;
        /// <summary>A computer that can't keep up gets this many drones at most, whatever the setting says.</summary>
        internal const int Fewest = 12;
        internal const float SlowestFrame = 1f / 30f;
        /// <summary>Metres between one mothership's height and the next one's.</summary>
        private const float Step = 400f;
        private const float Lowest = 2200f, Highest = 5000f;
        private const int Bearings = 36;

        /// <summary>
        /// The middle of the circle: short of the target on the side they are on, with the whole circle inside the map. On a map too
        /// small for that it is the place inside that is furthest from the target.
        /// </summary>
        internal static Spot Station(Spot target, Spot from, Spot half)
        {
            Spot inside = EntryPoint.Inside(half, Circle);
            double bearing = from.To(target) < 1f ? 0d : Math.Atan2(from.X - target.X, from.Z - target.Z);
            for (int i = 0; i < Bearings; i++)
            {
                // Straight back first, then ever further to either side.
                double turned = bearing + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 2d * Math.PI / Bearings;
                var spot = new Spot(target.X + Standoff * (float)Math.Sin(turned), target.Z + Standoff * (float)Math.Cos(turned));
                if (EntryPoint.Within(spot, inside)) return spot;
            }
            Spot best = default;
            float furthest = -1f;
            foreach (Spot corner in new[] { new Spot(inside.X, inside.Z), new Spot(inside.X, -inside.Z), new Spot(-inside.X, inside.Z), new Spot(-inside.X, -inside.Z) })
            {
                if (corner.To(target) <= furthest) continue;
                furthest = corner.To(target);
                best = corner;
            }
            return best;
        }

        /// <param name="ground">The highest ground on the way.</param>
        /// <param name="arrived">The height at which the squadron came in.</param>
        /// <param name="place">0 for the first mothership. Each has a height of its own, so that they can share a circle.</param>
        internal static float Height(float ground, float arrived, int place) =>
            Math.Max(ground + Lowest, Math.Min(arrived, Highest)) + Step * place;

        /// <summary>How many drones this mothership may have out, so that all of them together stay within the limit.</summary>
        /// <param name="place">Its place among those that still fly, from 0.</param>
        internal static int Share(int most, int motherships, int place) =>
            motherships <= 0 ? 0 : most / motherships + (place < most % motherships ? 1 : 0);

        internal static int Limit(int setting, float frame) => frame > SlowestFrame ? Math.Min(setting, Fewest) : setting;

        /// <summary>Whether this drone joins the swarm. It stays in until it is gone, so that they don't keep changing places.</summary>
        internal static bool Joins<T>(ISet<T> swarm, T drone)
        {
            if (swarm.Contains(drone)) return true;
            return swarm.Count < Swarm && swarm.Add(drone);
        }
    }
}
