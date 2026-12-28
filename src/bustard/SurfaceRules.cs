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

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
