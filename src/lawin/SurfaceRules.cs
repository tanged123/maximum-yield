using System;

namespace Lawin;

/// <summary>
/// How the visible flaps, ailerons, tailplanes and rudder move with the T/A-30's. The Lawin has no airbrake panel: its ailerons both rise
/// instead. Angles in degrees; positive raises the back edge, and turns the rudder's front edge to the right.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class SurfaceRules
{
    /// <summary>The T/A-30 lowers its flaps by 20 degrees and swings its tailplanes by up to 40. These go to 30 and 22.</summary>
    private const float FlapMore = 1.5f, TailLess = .55f, BrakeRise = 18f;

    internal static float Flap(float theirs) => theirs * FlapMore;

    internal static float Tail(float theirs) => theirs * TailLess;

    /// <param name="brake">How far the airbrake is open, from 0 to 1.</param>
    internal static float Aileron(float theirs, float brake) => theirs + BrakeRise * brake;

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
