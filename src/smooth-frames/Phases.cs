using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine.LowLevel;

namespace SmoothFrames
{
    /// <summary>
    /// Times the steps Unity itself runs in each frame, such as physics, drawing and waiting for the graphics card,
    /// by putting a clock after each of them.
    /// </summary>
    internal static class Phases
    {
        private struct Clock { }

        public static readonly List<string> Names = new List<string>();
        public static long[] Total = new long[0], Frame = new long[0];
        /// <summary>How often physics ran in the current frame.</summary>
        public static int PhysicsSteps;

        private static long last;

        public static void Install()
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                ref PlayerLoopSystem phase = ref loop.subSystemList[i];
                if (phase.subSystemList == null) continue;
                var steps = new List<PlayerLoopSystem>();
                foreach (PlayerLoopSystem step in phase.subSystemList)
                {
                    steps.Add(step);
                    int id = Names.Count;
                    bool physics = step.type?.Name == "PhysicsFixedUpdate";
                    Names.Add($"{phase.type?.Name}.{step.type?.Name}");
                    steps.Add(new PlayerLoopSystem { type = typeof(Clock), updateDelegate = () => Mark(id, physics) });
                }
                phase.subSystemList = steps.ToArray();
            }
            Total = new long[Names.Count];
            Frame = new long[Names.Count];
            last = Stopwatch.GetTimestamp();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void Mark(int id, bool physics)
        {
            long now = Stopwatch.GetTimestamp();
            Frame[id] += now - last;
            last = now;
            if (physics) PhysicsSteps++;
        }

        public static void EndFrame()
        {
            for (int i = 0; i < Frame.Length; i++)
            {
                Total[i] += Frame[i];
                Frame[i] = 0;
            }
            PhysicsSteps = 0;
        }

        public static void Reset()
        {
            Array.Clear(Total, 0, Total.Length);
            Array.Clear(Frame, 0, Frame.Length);
        }

        /// <summary>The longest steps in the given times, with their milliseconds.</summary>
        public static IEnumerable<(string Name, double Ms)> Longest(long[] times, int count, int frames = 1) =>
            Enumerable.Range(0, times.Length).OrderByDescending(i => times[i]).Take(count).Select(i => (Names[i], Meter.Ms(times[i]) / frames));
    }
}
