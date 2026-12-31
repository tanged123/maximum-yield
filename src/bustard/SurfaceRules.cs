using System;

namespace Bustard;

/// <summary>
/// How the visible flaps, ailerons, spoilers and rudders move with the CI-22's. Every surface here has two leaves, and the outer flaps
/// steer as well. Angles in degrees; positive raises the back edge, and turns a rudder's front edge to the right.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class SurfaceRules
{
    /// <summary>How far the CI-22's flaps go down.</summary>
    internal const float TheirFlap = 23f;
    private const float SecondLeaf = .8f, Droop = .5f;
    /// <summary>The spoiler helps to roll once the outer flap on its side is well up.</summary>
    private const float SpoilerFrom = 5f, SpoilerFull = 20f;

    /// <summary>Less throttle than this is none. The small propellers start at this share of their full speed, and need so long to reach it (s).</summary>
    private const float IdleThrottle = .02f, SlowestBlower = .3f, BlowerTime = 1.5f;
    /// <summary>From this airspeed on (m/s) the air alone turns them. Faster than the aircraft taxies.</summary>
    private const float WindFrom = 25f;

    /// <summary>How far the flaps are out, from 0 to 1.</summary>
    internal static float Out(float theirs) => Math.Max(0f, Math.Min(1f, -theirs / TheirFlap));

    internal static (float Fore, float Aft) Flap(float outBy, float mostFore, float mostAft) => (-outBy * mostFore, -outBy * mostAft);

    internal static (float Fore, float Aft) Outer(float aileron, float outBy, float mostFore, float mostAft)
    {
        float fore = Limit(aileron - outBy * Droop * mostFore, mostFore);
        return (fore, Limit(fore * SecondLeaf, mostAft));
    }

    internal static (float Fore, float Aft) Rudder(float rudder, float mostFore, float mostAft) => (Limit(rudder, mostFore), Limit(rudder * SecondLeaf, mostAft));

    internal static float Spoiler(float aileron, float most) => most * Math.Max(0f, Math.Min(1f, (aileron - SpoilerFrom) / (SpoilerFull - SpoilerFrom)));

    /// <summary>
    /// The small propellers' speed after a moment, from 0 to 1. They run on power: they stand still without throttle or with the engine
    /// off, and take a moment to follow. In flight the air keeps them turning.
    /// </summary>
    /// <param name="speed">Their speed before, from 0 to 1.</param>
    /// <param name="throttle">From 0 to 1.</param>
    /// <param name="airspeed">In m/s.</param>
    /// <param name="seconds">How long the moment is.</param>
    internal static float Blowers(float speed, bool running, float throttle, float airspeed, float seconds)
    {
        float power = running && throttle > IdleThrottle ? SlowestBlower + (1f - SlowestBlower) * Math.Min(1f, throttle) : 0f;
        float wind = airspeed > WindFrom ? SlowestBlower : 0f;
        float step = seconds / BlowerTime, wanted = Math.Max(power, wind);
        return speed < wanted ? Math.Min(wanted, speed + step) : Math.Max(wanted, speed - step);
    }

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
