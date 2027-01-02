using System;

namespace WingVapour;

/// <summary>
/// The look: how streaks are sized and how they move. Everything is measured in the aircraft's own wing, so a small drone and a bomber get
/// the same picture. Plain numbers only, so that check/rules can run it without the game.
/// </summary>
internal static class Flow
{
    /// <summary>How fast a streak rushes back over the aircraft, in m/s.</summary>
    internal const float Speed = 50f;

    /// <summary>How long a streak lasts at least and at most, in seconds.</summary>
    internal const float Shortest = .05f, Longest = .2f;

    /// <summary>How many times longer than wide a streak is drawn.</summary>
    internal const float Length = 6f;

    /// <summary>How many streaks lie over each other above a wing, and around the body in a shock cone.</summary>
    internal const float Layers = 8f, ConeLayers = 9f;

    /// <summary>How opaque the middle of one streak gets, over a wing and in the cone.</summary>
    internal const float Opacity = .42f, ConeOpacity = .24f;

    /// <summary>Every sixth streak is a thin bright one that starts at the front edge near the root and runs on behind the wing.</summary>
    internal const int ThinEvery = 6;

    internal static float Life(float way) => Math.Clamp(way / Speed, Shortest, Longest);

    /// <summary>Width of a streak over a wing with this mean chord (m).</summary>
    internal static float Width(float chord) => Math.Clamp(.13f * chord, .15f, 1.5f);

    /// <summary>Streaks a second that keep an area (m²) covered with so many layers.</summary>
    internal static float Rate(float area, float width, float life, float layers) => layers * area / (width * width * Length * life);

    /// <summary>
    /// How far above the skin (m) the middle of a streak is at the front edge and at the end of its way. Close to the skin it would fade,
    /// as all smoke of the game does in front of something solid.
    /// </summary>
    internal static float Lift(float width, float chord, bool end) => .25f + (end ? .4f * width + .03f * chord : .2f * width);

    /// <summary>The cone's rim and where it starts, as shares of the half span, and its depth as a share of its rim's radius.</summary>
    internal const float Rim = .8f, Root = .2f, Depth = .95f;
}
