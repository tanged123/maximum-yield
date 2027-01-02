using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;

namespace SmoothFrames
{
    /// <summary>
    /// Checks the timer outside the game: patched methods still do the same, and each is charged with its own
    /// time only.   dotnet run --project src/smooth-frames/check
    /// </summary>
    internal static class Check
    {
        private static int failures;

        private static class Work
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Outer() { Spin(10); Inner(); Spin(10); }
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Inner() => Spin(30);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static string Returns(int n)
            {
                if (n == 0) return "none";
                try
                {
                    if (n == 1) return "one";
                    if (n == 2) throw new InvalidOperationException();
                }
                catch (InvalidOperationException) { return "caught"; }
                finally { Spin(1); }
                return n > 5 ? "many" : "few";
            }

            [MethodImpl(MethodImplOptions.NoInlining)] public static void Throws() => throw new ArgumentException();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Catches()
            {
                try { Throws(); }
                catch (ArgumentException) { Spin(10); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)] public static void Many() { for (int i = 0; i < 1600; i++) Small(); Spin(10); }
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Small() => Meter.Clock += Stopwatch.Frequency / 100000;

            private static void Spin(int ms) => Meter.Clock += ms * Stopwatch.Frequency / 1000;
        }

        /// <summary>Plays stretches of ten seconds with frames of the given lengths and counts the lines they bring.</summary>
        private static void SlowStretches()
        {
            var spell = new SlowSpell();
            string line = null;
            int Play(double ms, int stretches, bool paused = false)
            {
                int lines = 0;
                for (int i = 0; i < stretches * SlowSpell.Length * 1000 / ms; i++)
                {
                    spell.Count("graphics card ms", ms / 2);
                    if (!spell.Frame(ms, 4, 2, 1, paused)) continue;
                    lines++;
                    line = spell.Line("7 units");
                    spell.Clear();
                }
                return lines;
            }
            Expect(Play(8, 3) == 0, "quick frames bring no line");
            Expect(Play(20, 1) == 1 && line == "Slow: 20.0 ms a frame, longest 20; simulation 4.0 ms in 2.00 steps; waiting for the graphics card 1.0 ms; graphics card ms 10.0; 7 units.",
                "a slow stretch says what its frames were spent on: " + line);
            Expect(Play(20, 3) == 1, "a slow stretch that lasts gets a line every 30 seconds");
            Expect(Play(8, 1) == 1 && line.StartsWith("Quick again: 8.0 ms"), "the first quick stretch after it gets one too: " + line);
            Expect(Play(8, 2) == 0 && Play(20, 1) == 1, "then nothing until the next slow one, which gets its line at once");
            Expect(Play(8, 1) == 1 && Play(20, 30, true) == 1, "a slow pause of five minutes gets one line");
            Expect(Play(20, 3) == 1 && Play(8, 1) == 1 && Play(20, 9, true) == 1, "flying on gets lines again, and so does the next pause");
        }

        private static void Picture()
        {
            var cost = new PictureCost();
            cost.Whole(18);
            cost.Without("ground", 11);
            cost.Without("clouds", 17.9);
            cost.Without("shadows", 15);
            cost.Whole(19);
            Expect(cost.Line() == "Picture test: the graphics card takes 18.5 ms a frame (18.0 to 19.0). Without one part it saves, in ms: ground 7.5, shadows 3.5, clouds 0.6. 0 more parts save under 0.3 each.",
                "the picture test compares with the whole picture before and after: " + cost.Line());
            cost.Without("sea", 19.1);
            cost.Whole(19);
            Expect(cost.Line().EndsWith("clouds 0.6. 1 more parts save under 0.3 each."), "a part that saves nothing is only counted: " + cost.Line());
        }

        private static void Expect(bool right, string what)
        {
            Console.WriteLine((right ? "OK    " : "WRONG ") + what);
            if (!right) failures++;
        }

        private static bool Near(int id, double ms) => Math.Abs(Meter.Ms(Meter.Frame[id]) - ms) < 0.01;

        private const double Buffer = 1024 / 48000.0;

        /// <summary>A minute of sound that moves on buffer by buffer while the game draws uneven frames. Some buffers are missing, 10 seconds apart.</summary>
        private static double Lost(int missing, double fps)
        {
            var gaps = new SoundGaps();
            var random = new Random(1);
            double lost = 0;
            for (double real = 0; real < 60; real += (0.6 + 0.8 * random.NextDouble()) / fps)
                lost += gaps.Look(100 + real, Math.Floor(real / Buffer) * Buffer - Math.Min(missing, Math.Floor(real / 10)) * Buffer);
            return lost;
        }

        /// <summary>A minute in which the sound stands still for a while at 30 s, and the game itself for a while at 40 s. Returns every standstill noticed.</summary>
        private static double[] Stalls(double sound, double game, double fps)
        {
            var stall = new SoundStall();
            var found = new System.Collections.Generic.List<double>();
            bool froze = false;
            for (double real = 0; real < 60; real += 1 / fps)
            {
                if (!froze && real >= 40)
                {
                    real += game;
                    froze = true;
                }
                double lost = stall.Look(100 + real, Math.Floor((real - Math.Max(0, Math.Min(real - 30, sound))) / Buffer) * Buffer);
                if (lost > 0) found.Add(lost);
            }
            return found.ToArray();
        }

        private static int Main()
        {
            SlowStretches();
            Picture();
            MethodInfo[] methods = new[] { "Outer", "Inner", "Returns", "Throws", "Catches", "Many", "Small" }.Select(n => AccessTools.Method(typeof(Work), n)).ToArray();
            Meter.Begin(methods.Length);
            var harmony = new Harmony("check");
            for (int i = 0; i < methods.Length; i++) TimerPatch.Install(harmony, methods[i], i);

            Work.Outer();
            Expect(Near(0, 20) && Near(1, 30) && Meter.Calls[0] == 1 && Meter.Calls[1] == 1, $"own time only: {Meter.Ms(Meter.Frame[0]):F1} and {Meter.Ms(Meter.Frame[1]):F1} ms, expected 20 and 30");
            Meter.EndFrame();
            Expect(Meter.Frame.All(t => t == 0) && Meter.Total[1] > 0, "a frame is added to the totals");
            Meter.Reset();

            string said = string.Join(" ", new[] { 0, 1, 2, 3, 9 }.Select(Work.Returns));
            Expect(said == "none one caught few many" && Meter.Calls[2] == 5, "every way out of a method: " + said);
            Meter.Reset();

            Work.Catches();
            Work.Inner();
            double both = Meter.Ms(Meter.Frame[3] + Meter.Frame[4]);
            Expect(Math.Abs(both - 10) < 0.01 && Near(1, 30), $"after an exception: {both:F1} and {Meter.Ms(Meter.Frame[1]):F1} ms, expected 10 and 30");
            Meter.Reset();

            for (int frame = 0; frame < 3; frame++)
            {
                Work.Many();
                Expect(Near(5, 10) && Near(6, 16), $"called 1,600 times, frame {frame + 1}: {Meter.Ms(Meter.Frame[5]):F1} and {Meter.Ms(Meter.Frame[6]):F1} ms, expected 10 and 16");
                Meter.EndFrame();
            }
            Expect(Meter.Calls[6] == 4800, "every call is counted");
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 1000000; i++) { Meter.Enter(6); Meter.Exit(6); }
            double often = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            for (int i = 0; i < 1000000; i++) { Meter.Enter(1); Meter.Exit(1); }
            Console.WriteLine($"      a call costs {often:F0} ns when called often, {clock.Elapsed.TotalMilliseconds:F0} ns otherwise");
            Meter.Begin(methods.Length);

            var other = new Thread(Work.Outer);
            other.Start();
            other.Join();
            Expect(Meter.Calls.All(c => c == 0), "other threads are left out");

            // Method 0 always runs, 1 runs three frames before each wait, 2 runs at other times.
            var suspects = new Suspects(3);
            for (int f = 0; f < 1000; f++)
            {
                suspects.Ran(0);
                if (f % 100 == 47) suspects.Ran(1);
                if (f % 100 == 80) suspects.Ran(2);
                if (f % 100 == 49) suspects.Happened("camera");
                suspects.EndFrame(f % 100 == 50);
            }
            var (slow, found) = suspects.Find(i => "method " + i, 5);
            Expect(slow == 10 && string.Join(", ", found.Select(x => x.Name).OrderBy(n => n)) == "camera, method 1" && found.All(x => x.OfSlow == 1 && x.OfAll < 0.07),
                "what happens before a wait: " + string.Join(", ", found.Select(x => $"{x.Name} {x.OfSlow:P0} of waits, {x.OfAll:P0} of all")));
            Expect(Lost(0, 40) == 0, "sound that keeps up isn't called lost at 40 fps");
            Expect(Lost(0, 24) == 0, "nor at 24 fps");
            Expect(Lost(0, 6) == 0, "nor when there are too few frames to tell");
            double lost = Lost(3, 30);
            Expect(Math.Abs(lost - 3 * Buffer) < 0.01, $"three missing buffers: {lost * 1000:F0} ms, expected {3 * Buffer * 1000:F0}");
            double[] stood = Stalls(0.6, 1.5, 120);
            Expect(stood.Length == 1 && Math.Abs(stood[0] - 0.6) < 0.05, "a standstill of the sound is noticed once, a freeze of the game isn't: " + string.Join(", ", stood.Select(l => $"{l * 1000:F0} ms")));
            Expect(Stalls(0, 0, 15).Length == 0 && Stalls(0, 2, 90).Length == 0, "no standstill where the sound goes on");
            Console.WriteLine(failures == 0 ? "All right." : $"{failures} wrong.");
            return failures == 0 ? 0 : 1;
        }
    }
}
