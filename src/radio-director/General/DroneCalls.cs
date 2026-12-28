using System.Collections.Generic;

namespace RadioDirector.Battlefield
{
    /// <summary>Gathers the drones' reports for a moment, so that several drones doing the same thing make one call.</summary>
    internal sealed class DroneCalls
    {
        private const float Gather = 0.7f; // seconds
        internal const int Several = 0;

        private readonly List<(string What, int Number, float Due)> waiting = new List<(string, int, float)>();

        public void Clear() => waiting.Clear();

        public void Add(string what, int number, float now)
        {
            int same = waiting.FindIndex(call => call.What == what);
            if (same < 0) waiting.Add((what, number, now + Gather));
            else if (waiting[same].Number != number) waiting[same] = (what, Several, waiting[same].Due);
        }

        /// <summary>The next call whose moment is over.</summary>
        public bool Next(float now, out string what, out int number)
        {
            int due = waiting.FindIndex(call => call.Due <= now);
            (what, number) = due < 0 ? (null, Several) : (waiting[due].What, waiting[due].Number);
            if (due >= 0) waiting.RemoveAt(due);
            return due >= 0;
        }
    }
}
