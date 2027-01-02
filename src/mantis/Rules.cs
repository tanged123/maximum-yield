using System;

namespace Mantis;

/// <summary>The drone's numbers and the sums behind its circling. Nothing here needs the game, so check/rules runs it anywhere.</summary>
internal static class Rules
{
    // ---------- flight ----------

    /// <summary>
    /// What is left of the engine's thrust at each speed (m/s). The author's engine reaches 690 km/h clean at sea level; with this it
    /// fades out near 600, between the game's two propeller planes and its attack jet. Slow flight and climbing stay as they were.
    /// </summary>
    internal static readonly (float Speed, float Thrust)[] Engine = { (0f, 1f), (100f, 0.94f), (140f, 0.85f), (170f, 0.52f), (190f, 0.22f), (220f, 0f) };

    /// <summary>The carrier version's: a third more thrust for a start from 180 m of deck with a ramp. From 360 km/h on it is the same engine.</summary>
    internal static readonly (float Speed, float Thrust)[] NavalEngine = { (0f, 1.35f), (50f, 1.25f), (100f, 0.95f), (140f, 0.85f), (170f, 0.52f), (190f, 0.22f), (220f, 0f) };

    /// <summary>The high-altitude version's. Near 560 km/h it ends, and at 8,000 m it still climbs.</summary>
    internal static readonly (float Speed, float Thrust)[] HighEngine = { (0f, 1f), (100f, 0.94f), (140f, 0.85f), (165f, 0.6f), (190f, 0.3f), (220f, 0f) };

    /// <summary>The air-launched version's: a Q-4D with four fifths of its weight and a small engine that ends near 650 km/h. Newtons and m/s.</summary>
    internal const float LittleMass = 0.8f, LittleThrust = 11000f, HammerheadThrust = 22000f, LittleTopSpeed = 180f;
    internal static readonly (float Speed, float Thrust)[] LittleEngine = { (0f, 1f), (100f, 0.95f), (150f, 0.93f), (180f, 0.86f), (195f, 0.4f), (210f, 0f) };

    /// <summary>How much stiffer the carrier version's dampers are.</summary>
    internal const float NavalDamping = 1.3f;

    /// <summary>With full fuel and 1,500 kg of weapons it weighs 6,000 kg.</summary>
    internal const float MaxWeight = 6000f;

    /// <summary>km/h, for the hangar and the encyclopedia.</summary>
    internal const float TopSpeed = 600f, StallSpeed = 140f;

    internal const float GLimit = 4.5f;

    /// <summary>
    /// The author's legs hold the aircraft up, but break after 16 cm of travel, which is a touchdown at about 2 m/s with a full load.
    /// They have 48 and 36 cm of travel. These limits stand 6 m/s.
    /// </summary>
    internal const float MainGearTravel = 0.42f, NoseGearTravel = 0.32f;

    // ---------- eyes ----------

    /// <summary>How far the camera looks (m), and how much closer things seem. A tank shows at 18 km, a truck-sized target at 12 to 15.</summary>
    internal const float SightRange = 18000f, Magnification = 3f;

    internal const int LaserTargets = 3, Flares = 32;
    internal const float LaserRange = 15000f;

    // ---------- circling ----------

    /// <summary>How a drone keeps watch. All in metres and m/s.</summary>
    internal readonly struct Watch
    {
        internal readonly float Height, Radius;

        /// <summary>The middle of the circle is this much nearer to home than the place it watches, so that it looks at it from the side.</summary>
        internal readonly float StandOff;

        /// <summary>
        /// It never asks for more than this above where it is. The autopilot looks about 1,600 m ahead, so 150 m is a climb of 5 degrees, which
        /// the engine can hold. Steeper, it would lose speed, and below twice its landing speed the game sends a pilot down to 100 m.
        /// </summary>
        internal readonly float Lead;

        /// <summary>Slower than this, or well below its height, it flies at full power.</summary>
        internal readonly float Slow;

        internal Watch(float height, float radius, float standOff, float lead, float slow)
        {
            Height = height;
            Radius = radius;
            StandOff = standOff;
            Lead = lead;
            Slow = slow;
        }
    }

    /// <summary>The Mantis and its carrier version: guns and the smallest missiles don't reach them at 3,000 m.</summary>
    internal static readonly Watch Medium = new Watch(3000f, 6000f, 8000f, 150f, 120f);

    /// <summary>The unarmed one with the radar: high up, and far enough behind that fighters have to come for it.</summary>
    internal static readonly Watch High = new Watch(8000f, 8000f, 30000f, 110f, 112f);

    /// <summary>How far along the circle the drone steers ahead of itself: a third of the radius.</summary>
    private const float Ahead = 1f / 3f;

    /// <summary>How fast the height it asks for changes, in metres for each second's look. A radar that finds it takes 20 to 50 m off each time.</summary>
    internal const float Change = 30f;

    /// <summary>The middle of the circle round a watched place: pulled towards home, but never past it.</summary>
    internal static (float X, float Z) Middle(Watch watch, float watchX, float watchZ, float homeX, float homeZ)
    {
        float x = homeX - watchX, z = homeZ - watchZ, far = MathF.Sqrt(x * x + z * z);
        if (far < 1f) return (watchX, watchZ);
        float share = MathF.Min(watch.StandOff, far) / far;
        return (watchX + x * share, watchZ + z * share);
    }

    /// <summary>The next point to fly to on the circle, which turns left. From outside it leads onto the circle.</summary>
    internal static (float X, float Z) Next(Watch watch, float x, float z, float middleX, float middleZ)
    {
        float outX = x - middleX, outZ = z - middleZ;
        float angle = (outX * outX + outZ * outZ < 1f ? 0f : MathF.Atan2(outZ, outX)) + Ahead;
        return (middleX + watch.Radius * MathF.Cos(angle), middleZ + watch.Radius * MathF.Sin(angle));
    }

    /// <summary>The height above ground to ask for next, from the last one and where the drone is.</summary>
    internal static float NextHeight(Watch watch, float asked, float actual)
    {
        float goal = MathF.Min(watch.Height, actual + watch.Lead);
        return asked < goal ? MathF.Min(asked + Change, goal) : MathF.Max(asked - Change, goal);
    }

    internal static bool NeedsPower(Watch watch, float speed, float actual) => speed < watch.Slow || actual < watch.Height - 2f * watch.Lead;
}
