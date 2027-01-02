using System.Collections.Generic;
using System.Globalization;

namespace SmoothFrames
{
    /// <summary>
    /// Adds up what the frames of a stretch spent their time on, and puts it into one line when the stretch was slow.
    /// The first quick stretch after a slow one gets a line too, so that the two can be compared.
    /// </summary>
    internal sealed class SlowSpell
    {
        /// <summary>Seconds in a stretch, and the mean milliseconds a frame from which it is slow.</summary>
        internal const double Length = 10, Slow = 16;
        /// <summary>Slow stretches that go without a line after one that got it, and the most lines of a session.</summary>
        internal const int Skipped = 2, MostLines = 150;

        private readonly SortedDictionary<string, double> sums = new SortedDictionary<string, double>();
        private double total, longest, simulation, waiting;
        private int frames, steps, skip, lines;
        private bool wasSlow, saidPaused;

        /// <summary>Counts a frame. Returns true when it ends a stretch that deserves a line: then read <see cref="Line"/> and call <see cref="Clear"/>.</summary>
        /// <remarks>A pause gets one line while it is slow: the picture stands still, so the next lines would say the same.</remarks>
        public bool Frame(double ms, double simulationMs, int physicsSteps, double waitingMs, bool paused = false)
        {
            if (!paused) saidPaused = false;
            frames++;
            total += ms;
            if (ms > longest) longest = ms;
            simulation += simulationMs;
            steps += physicsSteps;
            waiting += waitingMs;
            if (total < Length * 1000) return false;
            bool slow = total / frames > Slow, report = slow ? skip == 0 : wasSlow;
            if (slow && paused)
            {
                if (saidPaused) report = false;
                else saidPaused = report;
            }
            skip = !slow ? 0 : skip == 0 ? Skipped : skip - 1;
            wasSlow = slow;
            if (report && lines < MostLines)
            {
                lines++;
                return true;
            }
            Clear();
            return false;
        }

        /// <summary>Adds what one of Unity's counters said in this frame.</summary>
        public void Count(string name, double value)
        {
            sums.TryGetValue(name, out double sum);
            sums[name] = sum + value;
        }

        public string Line(string where)
        {
            var parts = new List<string>
            {
                $"{(wasSlow ? "Slow" : "Quick again")}: {Number(total / frames)} ms a frame, longest {longest:F0}",
                $"simulation {Number(simulation / frames)} ms in {(steps / (double)frames).ToString("F2", CultureInfo.InvariantCulture)} steps",
                $"waiting for the graphics card {Number(waiting / frames)} ms",
            };
            foreach (KeyValuePair<string, double> sum in sums) parts.Add($"{sum.Key} {Number(sum.Value / frames)}");
            parts.Add(where);
            return string.Join("; ", parts) + ".";
        }

        /// <summary>Starts the next stretch.</summary>
        public void Clear()
        {
            sums.Clear();
            total = longest = simulation = waiting = 0;
            frames = steps = 0;
        }

        private static string Number(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
    }
}
