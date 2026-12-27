using System;

namespace Peregrine;

/// <summary>How far the wings are swept. They start slowly, stop gently, and can turn round on the way.</summary>
internal sealed class WingRules
{
    /// <summary>Seconds to sweep them, and to spread them again.</summary>
    internal const float SweepTime = 1.8f, SpreadTime = 2.4f;

    /// <summary>Until here the plates slide out of the hull, after that the wing turns. model/wings.py has the same number.</summary>
    internal const float PlatesUntil = .2f;

    private float progress;

    /// <summary>0 with the wings spread, 1 with the wings swept.</summary>
    internal float Swept => progress * progress * (3f - 2f * progress);

    internal void Step(float time, bool sweep) =>
        progress = sweep ? Math.Min(1f, progress + time / SweepTime) : Math.Max(0f, progress - time / SpreadTime);

    /// <summary>How far the wing itself has turned at this point of the sweep, 0 to 1.</summary>
    internal static float Turn(float swept) => Math.Max(0f, (swept - PlatesUntil) / (1f - PlatesUntil));
}
