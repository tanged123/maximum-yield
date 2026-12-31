using System;
using System.Collections.Generic;

namespace AceTiers
{
    /// <summary>A place on the map in metres, with the map's middle at 0, 0.</summary>
    internal readonly struct Spot
    {
        internal readonly float X, Z;

        internal Spot(float x, float z) { X = x; Z = z; }

        internal float To(Spot other) => (float)Math.Sqrt((X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z));
    }

    /// <summary>Something that aces shouldn't appear next to.</summary>
    internal readonly struct KeepClear
    {
        internal readonly Spot At;
        internal readonly float Radius;

        internal KeepClear(Spot at, float radius) { At = at; Radius = radius; }
    }

    /// <summary>Where a squadron appears when the place meant for it is outside the map. Knows nothing of the game, so check/ can test it.</summary>
    internal static class EntryPoint
    {
        /// <summary>Metres from the map's edge. A flight is about 1 km across, and NO Aces High takes leaving aces off the map 1.5 km from it.</summary>
        internal const float Margin = 5000f;
        /// <summary>Metres from the players of the other side: time for a warning, and beyond the first missile shot.</summary>
        internal const float Fair = 35000f;
        private const float Step = 2000f;
        private const int Bearings = 72;

        /// <summary>The map without its margin, which takes at most a quarter of a small map's half.</summary>
        internal static Spot Inside(Spot half, float margin = Margin) => new Spot(half.X - Math.Min(margin, half.X / 4f), half.Z - Math.Min(margin, half.Z / 4f));

        internal static bool Within(Spot spot, Spot half) => Math.Abs(spot.X) <= half.X && Math.Abs(spot.Z) <= half.Z;

        /// <summary>
        /// The planned place if it is inside the map. Otherwise the best one along the inner edge, or inside at the planned distance:
        /// clear of the other side first, then at about the planned distance, then towards where they were meant to come from. For a
        /// player far outside that is the edge facing them.
        /// </summary>
        /// <param name="player">The hunted aircraft, wherever it is.</param>
        /// <param name="half">Half the map's size.</param>
        internal static Spot Choose(Spot player, Spot planned, Spot half, IReadOnlyList<KeepClear> others)
        {
            Spot inside = Inside(half);
            if (Within(planned, inside)) return planned;
            float distance = player.To(planned);
            Spot best = default;
            float least = float.MaxValue;
            foreach (Spot spot in Candidates(player, distance, inside))
            {
                float cost = 5f * Covered(spot, others) + Math.Abs(spot.To(player) - distance) + 0.3f * spot.To(planned);
                if (cost >= least) continue;
                least = cost;
                best = spot;
            }
            return best;
        }

        /// <summary>Metres that a place is too near to the worst of them. 0 when it is clear.</summary>
        internal static float Covered(Spot spot, IReadOnlyList<KeepClear> others)
        {
            float covered = 0f;
            foreach (KeepClear other in others) covered = Math.Max(covered, other.Radius - spot.To(other.At));
            return covered;
        }

        private static IEnumerable<Spot> Candidates(Spot player, float distance, Spot inside)
        {
            foreach (Spot spot in Rim(inside)) yield return spot;
            for (int i = 0; i < Bearings; i++)
            {
                double bearing = 2d * Math.PI * i / Bearings;
                var spot = new Spot(player.X + distance * (float)Math.Sin(bearing), player.Z + distance * (float)Math.Cos(bearing));
                if (Within(spot, inside)) yield return spot;
            }
        }

        /// <summary>Places all along the edge of this area.</summary>
        internal static IEnumerable<Spot> Rim(Spot inside)
        {
            int across = (int)Math.Ceiling(2f * inside.X / Step), along = (int)Math.Ceiling(2f * inside.Z / Step);
            for (int i = 0; i <= across; i++)
            {
                float x = -inside.X + 2f * inside.X * i / across;
                yield return new Spot(x, inside.Z);
                yield return new Spot(x, -inside.Z);
            }
            for (int i = 0; i <= along; i++)
            {
                float z = -inside.Z + 2f * inside.Z * i / along;
                yield return new Spot(inside.X, z);
                yield return new Spot(-inside.X, z);
            }
        }
    }
}
