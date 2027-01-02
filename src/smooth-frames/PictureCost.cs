using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SmoothFrames
{
    /// <summary>What each part of a picture that stands still costs the graphics card: its time with the whole picture less its time without the part.</summary>
    internal sealed class PictureCost
    {
        /// <summary>Frames that go by after a change, because the card's time is known some frames late, and frames that count after them.</summary>
        internal const int Settle = 6, Read = 6;
        /// <summary>Parts tried between two looks at the whole picture, whose cost drifts a little.</summary>
        internal const int PartsPerWhole = 5;
        /// <summary>Milliseconds below which a difference is only noise.</summary>
        internal const double Noise = 0.3;

        private readonly List<(string Part, double Ms)> costs = new List<(string, double)>();
        private readonly List<(string Part, double Ms)> waiting = new List<(string, double)>();
        private double whole, first, most, sum;
        private int wholes;

        /// <summary>The card's time with everything drawn. The parts tried since the last time are compared with the mean of both.</summary>
        public void Whole(double ms)
        {
            double between = wholes == 0 ? ms : (whole + ms) / 2;
            foreach ((string part, double without) in waiting) costs.Add((part, between - without));
            waiting.Clear();
            if (wholes == 0) first = most = ms;
            first = System.Math.Min(first, ms);
            most = System.Math.Max(most, ms);
            whole = ms;
            sum += ms;
            wholes++;
        }

        public void Without(string part, double ms) => waiting.Add((part, ms));

        public string Line()
        {
            List<string> shown = costs.Where(cost => cost.Ms >= Noise).OrderByDescending(cost => cost.Ms).Select(cost => $"{cost.Part} {Number(cost.Ms)}").ToList();
            return $"Picture test: the graphics card takes {Number(wholes == 0 ? 0 : sum / wholes)} ms a frame ({Number(first)} to {Number(most)}). Without one part it saves, in ms: " +
                $"{(shown.Count == 0 ? "nothing" : string.Join(", ", shown))}. {costs.Count - shown.Count} more parts save under {Number(Noise)} each.";
        }

        private static string Number(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
    }
}
