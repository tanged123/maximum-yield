using System;

namespace Nightjar;

/// <summary>
/// How fast the engines may drive it, and what that costs. Down low it is an ordinary jet. Its speed comes with height, and it is
/// only at home near 20 km. Fast flight heats the skin, and heat seekers see that from much further away.
/// Only numbers, so that it can be checked without the game. Speeds in metres per second, heights in metres.
/// </summary>
internal static class SpeedRules
{
    /// <summary>The engines lose their thrust between this speed and a fifth more.</summary>
    internal static readonly (float Height, float Value)[] EngineSpeed = { (0f, 430f), (9000f, 500f), (20000f, 1230f) };

    /// <summary>How much of their thrust the engines have. The KR-67's fall to a third at 20 km; these are built for thin air.</summary>
    internal static readonly (float Height, float Value)[] Thrust = { (0f, 1f), (9000f, 1f), (20000f, 1.6f), (26000f, 1.2f) };

    /// <summary>The engines go out where the air is thinner than this (kg/m³), above some 26 km, and light again further down.</summary>
    internal const float ThinnestAir = .02f;

    /// <summary>No weapon leaves the bays above this.</summary>
    internal const float WeaponSpeed = 2900f / 3.6f;

    /// <summary>The skin gets hot between these speeds. At the upper one heat seekers see it this many times as brightly.</summary>
    internal const float WarmSpeed = 2000f / 3.6f, HotSpeed = 4800f / 3.6f, Hotter = 4f;

    internal static bool WeaponsLocked(float speed) => speed > WeaponSpeed;

    internal static float Heat(float speed)
    {
        float t = Math.Min(1f, Math.Max(0f, (speed - WarmSpeed) / (HotSpeed - WarmSpeed)));
        return 1f + (Hotter - 1f) * t * t;
    }

    /// <summary>The value at a height, in straight lines between the given ones and level beyond them.</summary>
    internal static float At((float Height, float Value)[] steps, float height)
    {
        if (height <= steps[0].Height) return steps[0].Value;
        for (int i = 1; i < steps.Length; i++)
        {
            if (height > steps[i].Height) continue;
            float t = (height - steps[i - 1].Height) / (steps[i].Height - steps[i - 1].Height);
            return steps[i - 1].Value + (steps[i].Value - steps[i - 1].Value) * t;
        }
        return steps[steps.Length - 1].Value;
    }
}
