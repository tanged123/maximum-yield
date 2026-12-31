using System;

namespace Peregrine;

/// <summary>How far the wings are swept: the faster it flies, the further. They follow a change of speed no faster than they can turn.</summary>
internal sealed class WingRules
{
    /// <summary>Up to the first speed they stay spread, from the second on they are fully swept (km/h).</summary>
    internal const float SpreadSpeed = 1000f, SweptSpeed = 1800f;

    /// <summary>Seconds to sweep them all the way, and to spread them again.</summary>
    internal const float SweepTime = 1.8f, SpreadTime = 2.4f;

    /// <summary>Until here the flaps and slats come to rest, after that the wing turns.</summary>
    internal const float FlapsUntil = .2f;

    private float progress;

    /// <summary>0 with the wings spread, 1 with the wings swept.</summary>
    internal float Swept => progress * progress * (3f - 2f * progress);

    /// <param name="speed">In metres a second.</param>
    /// <param name="burst">The scramjets sweep them all the way at any speed.</param>
    internal void Step(float time, float speed, bool burst)
    {
        float wanted = burst ? 1f : Math.Min(1f, Math.Max(0f, (speed * 3.6f - SpreadSpeed) / (SweptSpeed - SpreadSpeed)));
        progress = progress < wanted ? Math.Min(wanted, progress + time / SweepTime) : Math.Max(wanted, progress - time / SpreadTime);
    }

    /// <summary>How far the wing itself has turned at this point of the sweep, 0 to 1.</summary>
    internal static float Turn(float swept) => Math.Max(0f, (swept - FlapsUntil) / (1f - FlapsUntil));

    /// <summary>How much the flaps and slats are held in line with the wing, 0 when they move freely.</summary>
    internal static float Held(float swept)
    {
        float share = Math.Min(1f, swept / FlapsUntil);
        return share * share * (3f - 2f * share);
    }
}
