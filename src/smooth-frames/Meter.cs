using System;
using System.Diagnostics;

namespace SmoothFrames
{
    /// <summary>
    /// Times nested calls on the game's main thread. Each method is charged only with its own time, without that
    /// of measured methods it calls. <see cref="Enter"/> and <see cref="Exit"/> are put into the measured methods.
    /// A method called very often would mostly show the cost of the clock itself, and slow the game down, so only one
    /// in <see cref="Share"/> of its calls is timed and counts for all of them.
    /// </summary>
    internal static class Meter
    {
        internal const int Deepest = 256, Share = 16, OftenPerFrame = 500;

        private static readonly int[] Ids = new int[Deepest];
        private static readonly long[] Resumed = new long[Deepest], Own = new long[Deepest];
        private static int depth, thread;

        /// <summary>Per method: own time since the last reset and in the current frame, and the calls.</summary>
        public static long[] Total = new long[0], Frame = new long[0];
        public static int[] Calls = new int[0];
        private static int[] callsBefore = new int[0];
        /// <summary>Methods called often, and whether one of their timed calls is running.</summary>
        private static bool[] often = new bool[0], timing = new bool[0];

#if CHECK
        /// <summary>The check turns the clock itself, so that a busy computer can't change the result.</summary>
        public static long Clock;
        private static long Now() => Clock;
#else
        private static long Now() => Stopwatch.GetTimestamp();
#endif

        public static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        public static void Begin(int methods)
        {
            Total = new long[methods];
            Frame = new long[methods];
            Calls = new int[methods];
            callsBefore = new int[methods];
            often = new bool[methods];
            timing = new bool[methods];
            thread = Environment.CurrentManagedThreadId;
        }

        public static void Enter(int id)
        {
            // Before the thread is looked up, which would cost more than the rest: other threads' calls are counted here too.
            if (often[id] && (timing[id] || (Calls[id] + 1) % Share != 0))
            {
                Calls[id]++;
                return;
            }
            if (Environment.CurrentManagedThreadId != thread || depth >= Deepest) return;
            long now = Now();
            if (depth > 0) Charge(depth - 1, now);
            Ids[depth] = id;
            Own[depth] = 0;
            timing[id] = true;
            Resumed[depth++] = now;
            Calls[id]++;
        }

        public static void Exit(int id)
        {
            if (often[id] && !timing[id]) return;
            if (Environment.CurrentManagedThreadId != thread) return;
            // A method left by an exception never gets here: drop what is above the one that does.
            // It keeps the time since it was called, as nothing says when it ended.
            int at = depth - 1;
            while (at >= 0 && Ids[at] != id) at--;
            if (at < 0) return;
            long now = Now();
            Charge(depth - 1, now);
            for (int i = at; i < depth; i++) timing[Ids[i]] = false;
            depth = at;
            if (depth > 0) Resumed[depth - 1] = now;
            if (!often[id]) return;
            // The calls that weren't timed are in the caller's time: move them.
            long others = Own[at] * (Share - 1);
            Frame[id] += others;
            if (depth > 0) Frame[Ids[depth - 1]] -= others;
        }

        private static void Charge(int at, long now)
        {
            long time = now - Resumed[at];
            Frame[Ids[at]] += time;
            Own[at] += time;
        }

        /// <summary>Adds the frame that has just ended to the totals. The caller has read <see cref="Frame"/>.</summary>
        public static void EndFrame()
        {
            depth = 0;
            for (int i = 0; i < Frame.Length; i++)
            {
                Total[i] += Frame[i];
                Frame[i] = 0;
                if (Calls[i] - callsBefore[i] > OftenPerFrame) often[i] = true;
                callsBefore[i] = Calls[i];
                timing[i] = false;
            }
        }

        public static void Reset()
        {
            Array.Clear(Total, 0, Total.Length);
            Array.Clear(Frame, 0, Frame.Length);
            Array.Clear(Calls, 0, Calls.Length);
            Array.Clear(callsBefore, 0, callsBefore.Length);
        }
    }
}
