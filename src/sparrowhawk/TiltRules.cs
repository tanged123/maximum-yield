using System;

namespace Sparrowhawk;

/// <summary>
/// How the engines tilt and the rotors turn. The VT-7 flies on three swivelling jets inside the hull. The engines at the wingtips show
/// where those push: 0 is ahead, 90 is up. Only numbers, so that it can be checked without the game.
/// </summary>
internal static class TiltRules
{
    /// <summary>The engines can lean a little further back than straight up, to brake.</summary>
    internal const float Most = 97f;

    /// <summary>Degrees in a second.</summary>
    internal const float Rate = 45f;

    /// <summary>With the engines level the rotors would hit the ground, so near it they stay at least this high.</summary>
    internal const float LowestNearGround = 50f;

    /// <summary>Below this height of the hull above the ground (m) the rotors have to stay clear of it.</summary>
    internal const float NearGround = 4f;

    /// <summary>Above this share of the full speed the blades blur into a disc.</summary>
    internal const float Blurred = .4f;

    /// <summary>Turns in a second at full speed. A real rotor of this size turns about as fast.</summary>
    internal const float TurnsPerSecond = 8f;

    /// <param name="jets">Where the VT-7's jets point.</param>
    /// <param name="height">The hull's height above where it would stand on the ground.</param>
    internal static float Wanted(float jets, float height, float speed)
    {
        float tilt = Math.Max(0f, Math.Min(Most, jets));
        if (height > NearGround) return tilt;
        // Parked with the rotors on top, as tiltrotors do. They come forward while it rolls.
        float rolling = Math.Max(0f, Math.Min(1f, (speed - 4f) / 16f));
        return Math.Max(tilt, 90f + (LowestNearGround - 90f) * rolling);
    }

    internal static float Step(float now, float wanted, float seconds) => now + Math.Max(-Rate * seconds, Math.Min(Rate * seconds, wanted - now));
}
