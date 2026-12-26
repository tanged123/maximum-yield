using System;
using System.Collections.Generic;
using System.Linq;

namespace SmoothFrames
{
    /// <summary>
    /// Finds what happens just before slow frames in which the game only waits, where no script's own time gives it away:
    /// something that ran in most of the moments before such a frame, but seldom otherwise.
    /// </summary>
    internal sealed class Suspects
    {
        /// <summary>How many frames back still count as just before.</summary>
        private const int Before = 5;
        private const int Never = int.MinValue / 2;

        private readonly List<string> others = new List<string>();
        private readonly Dictionary<string, int> otherIds = new Dictionary<string, int>();
        private readonly int methods;
        private int[] last, near, nearSlow;
        private int frame, frames, slow;

        public Suspects(int methods)
        {
            this.methods = methods;
            last = Enumerable.Repeat(Never, methods).ToArray();
            near = new int[methods];
            nearSlow = new int[methods];
        }

        /// <summary>This timed method ran in the current frame.</summary>
        public void Ran(int method) => last[method] = frame;

        /// <summary>Something else happened in the current frame, such as a camera drawing.</summary>
        public void Happened(string what)
        {
            if (!otherIds.TryGetValue(what, out int id))
            {
                otherIds[what] = id = methods + others.Count;
                others.Add(what);
                if (id >= last.Length)
                {
                    int size = id + 64;
                    int old = last.Length;
                    Array.Resize(ref last, size);
                    Array.Resize(ref near, size);
                    Array.Resize(ref nearSlow, size);
                    for (int i = old; i < size; i++) last[i] = Never;
                }
            }
            last[id] = frame;
        }

        public void EndFrame(bool waited)
        {
            int since = frame - Before;
            for (int i = 0; i < last.Length; i++)
            {
                if (last[i] < since) continue;
                near[i]++;
                if (waited) nearSlow[i]++;
            }
            frame++;
            frames++;
            if (waited) slow++;
        }

        public void Reset()
        {
            Array.Clear(near, 0, near.Length);
            Array.Clear(nearSlow, 0, nearSlow.Length);
            frames = slow = 0;
        }

        /// <summary>
        /// The likeliest causes: the share of the waits they ran just before, and the share of all moments they ran
        /// just before. The larger the difference, the likelier.
        /// </summary>
        public (int Slow, List<(string Name, double OfSlow, double OfAll)> Found) Find(Func<int, string> methodName, int most)
        {
            var found = new List<(string, double, double)>();
            if (slow < 5) return (slow, found);
            foreach (int i in Enumerable.Range(0, methods + others.Count).Where(i => nearSlow[i] > 1)
                         .OrderByDescending(i => (double)nearSlow[i] / slow - (double)near[i] / frames).Take(most))
            {
                double ofSlow = (double)nearSlow[i] / slow, ofAll = (double)near[i] / frames;
                if (ofSlow - ofAll < 0.1) break;
                found.Add((i < methods ? methodName(i) : others[i - methods], ofSlow, ofAll));
            }
            return (slow, found);
        }
    }
}
