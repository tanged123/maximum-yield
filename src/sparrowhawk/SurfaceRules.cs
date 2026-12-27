using System;

namespace Sparrowhawk;

/// <summary>
/// How the visible flaps and tails move. The VT-7 steers with ailerons, level tails and an upright rudder, and flies with those. The
/// Sparrowhawk has two flaps on each wing and a V-tail. Angles in degrees; positive raises the back edge, and turns the VT-7's rudder left.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class SurfaceRules
{
    private const float RollInner = .4f, Yaw = .6f;

    /// <summary>The inner flap follows the VT-7's flap, and helps to roll. The outer one is its aileron, and hangs a little with the flap.</summary>
    internal static (float Inner, float Outer) Flaps(float flap, float aileron) => (flap + aileron * RollInner, aileron + flap * .3f);

    /// <summary>Both halves of the V-tail pitch together, and yaw against each other.</summary>
    internal static float Tail(float elevator, float rudder, bool right) => elevator + (right ? rudder : -rudder) * Yaw;

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
