using System;
using System.Diagnostics;

namespace SmoothFrames
{
    /// <summary>
    /// Times nested calls on the game's main thread. Each method is charged only with its own time, without that
    /// of measured methods it calls. <see cref="Enter"/> and <see cref="Exit"/> are put into the measured methods.
    /// </summary>
    internal static class Meter
    {
        private const int Deepest = 256;

        private static readonly int[] Ids = new int[Deepest];
        private static readonly long[] Resumed = new long[Deepest];
        private static int depth, thread;

        /// <summary>Per method: own time since the last reset and in the current frame, and the calls.</summary>
        public static long[] Total = new long[0], Frame = new long[0];
        public static int[] Calls = new int[0];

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
            thread = Environment.CurrentManagedThreadId;
        }

        public static void Enter(int id)
        {
            if (Environment.CurrentManagedThreadId != thread || depth >= Deepest) return;
            long now = Now();
            if (depth > 0) Charge(depth - 1, now);
            Ids[depth] = id;
            Resumed[depth++] = now;
            Calls[id]++;
        }

        public static void Exit(int id)
        {
            if (Environment.CurrentManagedThreadId != thread) return;
            // A method left by an exception never gets here: drop what is above the one that does.
            // It keeps the time since it was called, as nothing says when it ended.
            int at = depth - 1;
            while (at >= 0 && Ids[at] != id) at--;
            if (at < 0) return;
            long now = Now();
            Charge(depth - 1, now);
            depth = at;
            if (depth > 0) Resumed[depth - 1] = now;
        }

        private static void Charge(int at, long now) => Frame[Ids[at]] += now - Resumed[at];

        /// <summary>Adds the frame that has just ended to the totals. The caller has read <see cref="Frame"/>.</summary>
        public static void EndFrame()
        {
            depth = 0;
            for (int i = 0; i < Frame.Length; i++)
            {
                Total[i] += Frame[i];
                Frame[i] = 0;
            }
        }

        public static void Reset()
        {
            Array.Clear(Total, 0, Total.Length);
            Array.Clear(Frame, 0, Frame.Length);
            Array.Clear(Calls, 0, Calls.Length);
        }
    }
}
