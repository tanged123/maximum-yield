using System.Collections.Generic;

namespace Peregrine;

/// <summary>At most a few micromissiles at the same target at a time, so that the launcher is for swarms and not for one sure kill.</summary>
internal sealed class SalvoRules
{
    internal const int PerTarget = 4;
    internal const float Window = 6f;

    private readonly List<(int Target, float Time)> fired = new List<(int, float)>();

    /// <summary>Whether one more may go at this target now. If so, it counts as fired.</summary>
    internal bool Allow(int target, float now)
    {
        fired.RemoveAll(shot => now - shot.Time >= Window || shot.Time > now);
        int already = 0;
        foreach ((int other, float _) in fired)
            if (other == target) already++;
        if (already >= PerTarget) return false;
        fired.Add((target, now));
        return true;
    }
}
