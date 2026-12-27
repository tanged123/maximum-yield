using System;

namespace Peregrine;

/// <summary>How far the wings are swept. They start slowly, stop gently, and can turn round on the way.</summary>
internal sealed class WingRules
{
    /// <summary>Seconds to sweep them, and to spread them again.</summary>
    internal const float SweepTime = 1.8f, SpreadTime = 2.4f;

    /// <summary>Until here the flaps and slats come to rest, after that the wing turns.</summary>
    internal const float FlapsUntil = .2f;

    private float progress;

    /// <summary>0 with the wings spread, 1 with the wings swept.</summary>
    internal float Swept => progress * progress * (3f - 2f * progress);

    internal void Step(float time, bool sweep) =>
        progress = sweep ? Math.Min(1f, progress + time / SweepTime) : Math.Max(0f, progress - time / SpreadTime);

    /// <summary>How far the wing itself has turned at this point of the sweep, 0 to 1.</summary>
    internal static float Turn(float swept) => Math.Max(0f, (swept - FlapsUntil) / (1f - FlapsUntil));

    /// <summary>How much the flaps and slats are held in line with the wing, 0 when they move freely.</summary>
    internal static float Held(float swept)
    {
        float share = Math.Min(1f, swept / FlapsUntil);
        return share * share * (3f - 2f * share);
    }
}
