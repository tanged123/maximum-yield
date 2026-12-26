using System;

namespace CourierFixes;

/// <summary>
/// The shape of the exhaust haze, free of game code so that check/gear can hold it against the aircraft's measurements.
/// The C-75's own haze is made of 4 to 5 m wide puffs that start inside the engine. Under this wing, 1.2 to 1.9 m above
/// the engines, that is a cloud around everything. This one is a jet as wide as the nozzle.
/// All lengths are metres, and "idle" and "full" are the two ends of the throttle.
/// </summary>
internal static class HazeRules
{
    /// <summary>From the mod's thrust outlet, which sits inside the engine, back to the tip of its tail cone.</summary>
    internal const float Start = 2.3f;

    /// <summary>How far the jet points down, in degrees, away from the wing and its flaps.</summary>
    internal const float Tilt = 8f;

    /// <summary>Radius of the disc that the puffs start in, and how far they fan out from there, in degrees.</summary>
    internal const float Radius = 0.25f, Spread = 2f;

    /// <summary>Width of a puff at the end of its life. It starts at about 0.6 of that.</summary>
    internal const float SizeIdle = 0.8f, SizeFull = 1.1f;

    internal const float SpeedIdle = 5f, SpeedFull = 40f;

    /// <summary>Seconds a puff lasts at a standstill. In flight it is less.</summary>
    internal const float LifeIdle = 0.5f, LifeFull = 0.2f;

    internal const float OpacityIdle = 0.03f, OpacityFull = 0.3f;

    private static readonly double Down = Math.Tan(Tilt * Math.PI / 180), Out = Math.Tan(Spread * Math.PI / 180);

    /// <summary>The longest the jet gets at this throttle (0 to 1).</summary>
    internal static float Reach(float throttle) => Lerp(SpeedIdle, SpeedFull, throttle) * Lerp(LifeIdle, LifeFull, throttle);

    /// <summary>Half the jet's width at this distance behind the engine.</summary>
    internal static float HalfWidth(float behind, float throttle) =>
        Radius + behind * (float)Out + Lerp(SizeIdle, SizeFull, throttle) / 2f;

    /// <summary>Its upper edge there, measured from the engine's axis.</summary>
    internal static float Top(float behind, float throttle) => HalfWidth(behind, throttle) - behind * (float)Down;

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
