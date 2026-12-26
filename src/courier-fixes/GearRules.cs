using System;

namespace CourierFixes;

/// <summary>
/// The numbers behind the stronger landing gear, free of game code so that check/gear can drive a simulated aircraft
/// on them.
/// </summary>
internal static class GearRules
{
    /// <summary>Up to this share of the strut's limit the spring keeps the mod's own strength.</summary>
    internal const float SoftShare = 0.35f;

    /// <summary>How many times stiffer the last bit of the strut is than the first.</summary>
    internal const float EndStiffness = 4f;

    /// <summary>Sideways acceleration the nose wheel may ask for, in m/s². A quarter of gravity is a brisk turn.</summary>
    internal const float TurnAcceleration = 2.5f;

    /// <summary>The smallest steering angle left at speed, in degrees, to keep the aircraft straight on the runway.</summary>
    internal const float LeastSteering = 2f;

    /// <summary>Nose wheel to the middle of the three rear axles, in metres, as the mod counts it for its own steering.</summary>
    internal const float Wheelbase = 28.15f;

    /// <summary>
    /// The spring rate at a compression, as a multiple of the mod's own. The game's force is rate times compression, so
    /// this is the average stiffness up to there: 1 on the soft part, then rising like a real oleo strut.
    /// </summary>
    internal static float Stiffness(float compression, float limit)
    {
        if (!(compression > 0f) || !(limit > 0f)) return 1f;
        float share = Math.Min(compression / limit, 1f), past = share - SoftShare;
        if (past <= 0f) return 1f;
        // The local stiffness climbs evenly from 1 to EndStiffness; this is its integral divided by the compression.
        float extra = (EndStiffness - 1f) * past * past / (2f * (1f - SoftShare));
        return (share + extra) / share;
    }

    /// <summary>Steering angle in degrees that turns no harder than <see cref="TurnAcceleration"/> at this speed.</summary>
    internal static float SteeringLimit(float full, float speed, float wheelbase)
    {
        if (!(wheelbase > 0f) || float.IsNaN(speed)) return full;
        double angle = Math.Atan2(TurnAcceleration * wheelbase, speed * speed) * 180.0 / Math.PI;
        return Math.Min(full, Math.Max((float)angle, LeastSteering));
    }
}
