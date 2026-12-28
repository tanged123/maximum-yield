using System;

namespace Rosomakha;

/// <summary>
/// How the visible flaps, tails and rudders move. The FS-20 has no tailplanes: it steers with two flaps on each wing and two rudders, and
/// flies with those. The KR-37 shows them, and its tailplanes and canards help. Angles in degrees; positive raises the back edge, and
/// turns a rudder's front edge to the right.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class SurfaceRules
{
    private const float Tail = .5f, Canard = -.35f, Splay = 30f;

    internal static (float Tail, float Canard) Pitch(float inner) => (inner * Tail, inner * Canard);

    /// <summary>As an airbrake both rudders swing their back edges outwards.</summary>
    /// <param name="brake">How far the airbrake is open, from 0 to 1.</param>
    internal static float Rudder(float rudder, float brake, bool right) => rudder + (right ? -Splay : Splay) * brake;

    internal static float Limit(float angle, float most) => Math.Max(-most, Math.Min(most, angle));
}
