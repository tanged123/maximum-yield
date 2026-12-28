using System;

namespace Rosomakha;

/// <summary>
/// How the three slanted joints of a nozzle turn so that the whole nozzle points down. The first joint turns about the engine's length, the
/// second about a line that leans 45 degrees outwards, and the last carries the end. Turning the second swings the end around in a cone,
/// and the first turns that cone so that the end only ever moves up and down. The idea of the joints is Boscali Summer's.
/// Only numbers, so that it can be checked without the game.
/// </summary>
internal static class NozzleRules
{
    /// <param name="down">How far the nozzle points down, from 0 for straight back to 90 degrees.</param>
    /// <returns>The first and the second joint's angles on the right side. On the left both are the other way round.</returns>
    internal static (float First, float Second) Joints(float down)
    {
        double wanted = Math.Max(0.0, Math.Min(90.0, down)) * Math.PI / 180.0;
        if (wanted < 1e-4) return (0f, 0f);
        double second = Math.Acos(Math.Max(-1.0, Math.Min(1.0, 2.0 * Math.Cos(wanted) - 1.0)));
        // Where the second joint alone would point the push: to the side by x and up by y.
        double x = (1.0 - Math.Cos(second)) / 2.0, y = Math.Sin(second) * Math.Sqrt(0.5);
        double first = Math.Atan2(x, y);
        return ((float)(first * 180.0 / Math.PI), (float)(-second * 180.0 / Math.PI));
    }
}
