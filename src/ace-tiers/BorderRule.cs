using System;
using System.Collections.Generic;

namespace AceTiers
{
    /// <summary>How far aces follow somebody out of the map, and where they wait. Knows nothing of the game, so check/ can test it.</summary>
    internal static class BorderRule
    {
        /// <summary>Metres past the border that still belong to the fight, for aces and for those they hunt.</summary>
        internal const float Room = 10000f;
        /// <summary>Metres within which aces still go for somebody further out: about a missile shot.</summary>
        internal const float Shot = 35000f;
        /// <summary>Metres at which a fight is too close to break off, until twice the room is used up.</summary>
        internal const float Close = 10000f;
        /// <summary>Metres that somebody has to come nearer again before waiting aces go for them, so they don't dither.</summary>
        private const float Slack = 2000f;
        /// <summary>Radius of the circle that waiting aces fly.</summary>
        internal const float Circle = 8000f;

        /// <summary>Metres outside the map, 0 inside it.</summary>
        internal static float Outside(Spot spot, Spot half) =>
            new Spot(0f, 0f).To(new Spot(Math.Max(0f, Math.Abs(spot.X) - half.X), Math.Max(0f, Math.Abs(spot.Z) - half.Z)));

        /// <summary>Worth going for: in the map or just past its border, or near enough to shoot at.</summary>
        internal static bool InPlay(Spot target, Spot ace, Spot half, bool waiting = false)
        {
            float slack = waiting ? Slack : 0f;
            return Outside(target, half) <= Room - slack || target.To(ace) <= Shot - slack;
        }

        /// <summary>Whether this ace turns back or waits instead of attacking.</summary>
        /// <param name="target">Null for an ace that hunts nobody in the air. It only has to stay near the map.</param>
        /// <param name="before">The last answer for the same ace. One that has turned back comes all the way in.</param>
        internal static bool TurnBack(Spot ace, Spot? target, Spot half, bool before)
        {
            float outside = Outside(ace, half);
            bool close = target != null && target.Value.To(ace) <= Close;
            if (outside > Room * 2f || outside > Room && !close) return true;
            if (target != null && !InPlay(target.Value, ace, half, before)) return true;
            return before && outside > 0f && !close;
        }

        /// <summary>The middle of the circle they wait on: inside the map, near the target's side of it, clear of the other side.</summary>
        internal static Spot WaitAt(Spot target, Spot half, IReadOnlyList<KeepClear> others)
        {
            Spot best = default;
            float least = float.MaxValue;
            foreach (Spot spot in EntryPoint.Rim(EntryPoint.Inside(half, EntryPoint.Margin + Circle)))
            {
                float cost = spot.To(target) + 5f * EntryPoint.Covered(spot, others);
                if (cost >= least) continue;
                least = cost;
                best = spot;
            }
            return best;
        }
    }
}
