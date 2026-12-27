using System;

namespace Nightjar;

/// <summary>
/// How the visible flaps and fins move. The KR-67 steers with an aileron, a flap and a slanted tail on each side, and flies with
/// those. The Nightjar has two flaps on each side and an upright fin that turns as a whole. Each of its flaps shows a share of what
/// the KR-67's surfaces do. Angles in degrees; positive raises the back edge.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class SurfaceRules
{
    private const float PitchInner = .45f, PitchOuter = .35f, Yaw = 1.8f, Brake = .7f;

    /// <param name="aileron">The KR-67's aileron on this side.</param>
    /// <param name="flap">Its flap on this side, as an aileron and as a flap together.</param>
    /// <param name="split">How far that flap has opened as an airbrake.</param>
    /// <param name="tail">Its tail on this side.</param>
    /// <param name="otherTail">Its tail on the other side. What both tails do together pitches the aircraft.</param>
    internal static (float Inner, float Outer) Flaps(float aileron, float flap, float split, float tail, float otherTail)
    {
        float pitch = (tail + otherTail) / 2f;
        // As an airbrake the inner flap goes up and the outer one down.
        return (flap + pitch * PitchInner + split * Brake, aileron + pitch * PitchOuter - split * Brake);
    }

    /// <summary>What the tails do against each other yaws the aircraft. A positive angle turns the fins' front edges to the right.</summary>
    internal static float Fins(float leftTail, float rightTail) => (rightTail - leftTail) / 2f * Yaw;

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
