// The drone's own sums, without the game: that it circles where it should, holds its height, and that its legs stand a hard landing.
using System;
using Mantis;

internal static class Check
{
    private static int failures;

    private static int Main()
    {
        Circles();
        Heights();
        Landings();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    /// <summary>A point that turns at most 1.5 g, told where to go once a second as in the game.</summary>
    private static void Circles()
    {
        const float speed = 140f, step = 0.1f;
        (float middleX, float middleZ) = Rules.Middle(0f, 0f, -50000f, 0f);
        That(MathF.Abs(middleX + Rules.StandOff) < 1f && MathF.Abs(middleZ) < 1f, "the circle lies towards home");
        (float nearX, _) = Rules.Middle(0f, 0f, -3000f, 0f);
        That(MathF.Abs(nearX + 3000f) < 1f, "an airbase closer than that is the middle itself");
        That(Rules.Middle(5f, 5f, 5f, 5f) == (5f, 5f), "a place at home is its own middle");

        foreach ((float startX, float startZ, string from) in new[] { (-50000f, 0f, "from home"), (5000f, 3000f, "from past the target"), (middleX, middleZ, "from the middle") })
        {
            float x = startX, z = startZ, heading = 0f, goalX = 0f, goalZ = 0f, least = float.MaxValue, most = 0f, farthest = 0f;
            for (int i = 0; i < 12000; i++)
            {
                if (i % 10 == 0) (goalX, goalZ) = Rules.Next(x, z, middleX, middleZ);
                float turn = MathF.IEEERemainder(MathF.Atan2(goalZ - z, goalX - x) - heading, 2f * MathF.PI), limit = 9.81f * 1.1f / speed * step;
                heading += Math.Clamp(turn, -limit, limit);
                x += speed * step * MathF.Cos(heading);
                z += speed * step * MathF.Sin(heading);
                if (i < 8000) continue;
                float radius = MathF.Sqrt((x - middleX) * (x - middleX) + (z - middleZ) * (z - middleZ));
                least = MathF.Min(least, radius);
                most = MathF.Max(most, radius);
                farthest = MathF.Max(farthest, MathF.Sqrt(x * x + z * z + Rules.Height * Rules.Height));
            }
            That(least > Rules.Radius * 0.8f && most < Rules.Radius * 1.1f, $"{from} it settles on a circle of {least / 1000f:F1} to {most / 1000f:F1} km");
            That(farthest < Rules.SightRange, $"{from} the watched place stays in sight, {farthest / 1000f:F1} km at most");
        }
    }

    private static void Heights()
    {
        float asked = 50f, height = 50f;
        for (int second = 0; second < 600; second++)
        {
            asked = Rules.NextHeight(asked, height);
            That2(asked - height <= Rules.Lead + 0.1f, "it asks for too steep a climb");
            height += Math.Clamp(asked - height, -15f, 15f);
        }
        That(MathF.Abs(height - Rules.Height) < 1f, "after take-off it reaches its height and stays there");
        for (int second = 0; second < 300; second++) asked = Rules.NextHeight(MathF.Max(asked + 5f, 0f), height); // the game adds 5 m a second
        That(asked <= Rules.Height + 5f, "it doesn't drift up");
        for (int second = 0; second < 60; second++)
        {
            asked = MathF.Max(Rules.NextHeight(asked, height) - 50f, 50f); // a radar that guides missiles at it
            height += Math.Clamp(asked - height, -30f, 15f);
        }
        That(height < 2000f, $"a radar that aims at it drives it down, to {height:F0} m after a minute");
        That(Rules.NeedsPower(100f, Rules.Height) && Rules.NeedsPower(140f, 1000f) && !Rules.NeedsPower(140f, Rules.Height), "full power when slow or low, not at its height");
    }

    private static void That2(bool ok, string fault)
    {
        if (!ok) That(false, fault);
    }

    /// <summary>One main leg with its share of 6,000 kg, with the springs and dampers that the author gave it, dropped at 6 m/s.</summary>
    private static void Landings()
    {
        const float mass = 2700f, spring = 410000f, damper = 26000f, step = 0.001f;
        float Deepest(float speed)
        {
            float travel = 0f, deepest = 0f;
            for (float time = 0f; time < 2f; time += step)
            {
                float push = MathF.Max(spring * travel + damper * speed, 0f);
                speed += (9.81f - push / mass) * step;
                travel = MathF.Max(travel + speed * step, 0f);
                deepest = MathF.Max(deepest, travel);
            }
            return deepest;
        }
        That(Deepest(3f) > 0.161f, $"the author's limit of 16 cm breaks at 3 m/s, which takes {Deepest(3f) * 100f:F0} cm");
        That(Deepest(6f) < Rules.MainGearTravel, $"ours stands 6 m/s, which takes {Deepest(6f) * 100f:F0} cm");
    }
}
