using System;

namespace Nightjar;

/// <summary>
/// What drives it, and what that costs. Low down its turbines are weak and it is slower than most fighters. High up at full throttle the
/// scramjets light by themselves and burn for as long as there is fuel, up to heights where no other engine works. Drag sets the top
/// speed at every height. Fast flight heats the skin, and heat seekers see that from much further away.
/// Every player's game works this out for itself from the throttle, speed and height that it knows anyway, so nothing has to be sent.
/// Only numbers, so that it can be checked without the game. Speeds in metres per second, heights in metres, times in seconds.
/// </summary>
internal sealed class SpeedRules
{
    /// <summary>They light at full throttle, above this speed and height.</summary>
    internal const float LightSpeed = 1800f / 3.6f, LightHeight = 11000f, LightThrottle = .99f;

    /// <summary>A little lower than for lighting, so that they don't flicker at the limit. They may be throttled back to cruise.</summary>
    internal const float KeepSpeed = 1700f / 3.6f, KeepHeight = 10500f, KeepThrottle = .5f;

    /// <summary>How long they take to reach their full thrust, and to go out.</summary>
    private const float LightUpTime = 1.5f, DieTime = 1f;

    /// <summary>The engines lose their thrust between this speed and a fifth more: turbines alone, and with the scramjets.</summary>
    internal const float TurbineSpeed = 700f, ScramSpeed = 1350f;

    /// <summary>How much of the KR-67's thrust the turbines alone have at each height, and the scramjets.</summary>
    internal static readonly (float Height, float Value)[] Turbine = { (0f, .55f), (6000f, .8f), (12000f, 1.05f), (18000f, .45f), (24000f, .08f) };
    internal static readonly (float Height, float Value)[] Scram = { (11000f, 1.6f), (16000f, 1.5f), (20000f, .79f), (25000f, .5f), (30000f, .36f), (33000f, .1f) };

    /// <summary>The engines go out where the air is thinner than this (kg/m³), and light again further down.</summary>
    internal const float ThinnestAir = .0015f;

    /// <summary>
    /// Fast and high it rides on its own shock wave: at each height its wings then carry as if they were this many times as large.
    /// Without that it would have to fly at 20 degrees nose up to stay at 30 km.
    /// </summary>
    internal static readonly (float Height, float Value)[] Ride = { (20000f, 1f), (25000f, 1.4f), (30000f, 3.5f), (33000f, 6f) };

    /// <summary>The shock wave begins to carry it at the first speed, and carries it fully from the second on.</summary>
    internal const float RideFrom = 2500f / 3.6f, RideFull = 3500f / 3.6f;

    /// <summary>The skin gets hot between these speeds. At the upper one heat seekers see it this many times as brightly.</summary>
    internal const float WarmSpeed = 2000f / 3.6f, HotSpeed = 4800f / 3.6f, Hotter = 4f;

    /// <summary>The flame is this strong just after lighting, and grows to its full length and brightness up to this speed.</summary>
    internal const float LeastFlame = .7f, FullFlameSpeed = 5000f / 3.6f;

    private bool burning;

    /// <summary>How strongly the scramjets burn, 0 to 1.</summary>
    internal float Flame { get; private set; }

    /// <param name="able">Both engines run and there is fuel.</param>
    internal void Step(float time, float throttle, float speed, float height, bool able)
    {
        burning = able && (burning
            ? throttle >= KeepThrottle && speed >= KeepSpeed && height >= KeepHeight
            : throttle >= LightThrottle && speed >= LightSpeed && height >= LightHeight);
        Flame = burning ? Math.Min(1f, Flame + time / LightUpTime) : Math.Max(0f, Flame - time / DieTime);
    }

    /// <summary>How much of the KR-67's thrust there is.</summary>
    internal float Thrust(float height) => Between(At(Turbine, height), At(Scram, height));

    /// <summary>From this speed on the engines lose their thrust.</summary>
    internal float EngineSpeed => Between(TurbineSpeed, ScramSpeed);

    private float Between(float turbine, float scram) => turbine + (scram - turbine) * Flame;

    /// <summary>How long and bright the scramjets' flame is at this speed, 0 to 1.</summary>
    internal float Show(float speed)
    {
        float t = Math.Min(1f, Math.Max(0f, (speed - LightSpeed) / (FullFlameSpeed - LightSpeed)));
        return Flame * (LeastFlame + (1f - LeastFlame) * t);
    }

    /// <summary>How many times as large its wings are for the game at this speed and height.</summary>
    internal static float Wings(float speed, float height)
    {
        float t = Math.Min(1f, Math.Max(0f, (speed - RideFrom) / (RideFull - RideFrom)));
        return 1f + (At(Ride, height) - 1f) * t;
    }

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
