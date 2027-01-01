using System.Collections.Generic;

namespace Chaff;

/// <summary>
/// How much chaff helps, without anything of the game, so that it can be checked anywhere. Chaff weakens the echo of its aircraft
/// by a fixed amount, as the game's ECM does. All jets but a few have an ECM of 8, the weakest one that carries chaff has 7.
/// </summary>
internal static class Rules
{
    /// <summary>Against semi-active missiles, which home on the echo of somebody else's radar. Below every ECM on board.</summary>
    internal const float AgainstOld = 6.5f;

    /// <summary>Against missiles with a radar of their own, which tell a cloud from an aircraft much better.</summary>
    internal const float AgainstModern = 2.5f;

    /// <summary>Seconds that a bundle counts for after it has left the aircraft.</summary>
    internal const float Lasts = 2f;

    /// <summary>So many fresh bundles make a full cloud. More don't add anything.</summary>
    internal const int FullCloud = 4;

    /// <summary>Seconds between two pairs of bundles from an aircraft that this plugin gives chaff.</summary>
    internal const float Interval = 0.5f;

    /// <summary>What a full cloud takes off the echo that a missile with this seeker sees. 0: chaff doesn't concern it.</summary>
    internal static float Strength(string seeker) => seeker switch
    {
        "SARH" => AgainstOld,
        "ARH" => AgainstModern,
        _ => 0f,
    };

    /// <summary>What these bundles take off now. times: when each was launched, in any order.</summary>
    internal static float Weakening(string seeker, IReadOnlyList<float> times, float now)
    {
        int fresh = 0;
        for (int i = 0; i < times.Count; i++)
            if (now - times[i] is >= 0f and < Lasts) fresh++;
        return Strength(seeker) * (fresh < FullCloud ? fresh / (float)FullCloud : 1f);
    }
}
