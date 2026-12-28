using System;

namespace Peregrine;

/// <summary>
/// When the scramjets burn, and what that costs. They light by themselves at full throttle, once the aircraft is high and fast
/// enough, and burn until they are too hot. Then they have to cool down completely. Every player's game works this out for itself
/// from the throttle, speed and height that it knows anyway, so nothing has to be sent.
/// </summary>
internal sealed class ScramRules
{
    // Speeds in metres per second, heights in metres, times in seconds.
    internal const float LightSpeed = 1800f / 3.6f, LightHeight = 8000f, LightThrottle = .99f;
    /// <summary>A little lower than for lighting, so that they don't flicker at the limit.</summary>
    internal const float KeepSpeed = 1700f / 3.6f, KeepHeight = 7500f, KeepThrottle = .95f;
    internal const float BurnTime = 20f, CoolTime = 90f;
    internal const float BurstSpeed = 3600f / 3.6f, NormalSpeed = 2400f / 3.6f;
    /// <summary>Weapons stay locked until it has slowed down to this.</summary>
    internal const float WeaponSpeed = 2900f / 3.6f;
    private const float Push = 32f, Brake = 22f, Taper = 60f;
    /// <summary>How long the flaps take to close before the flame lights, and to open again.</summary>
    internal const float CloseTime = .9f, OpenTime = 1.6f;
    private const float LightUpTime = .45f, DieTime = .5f;

    private bool burst;
    private float showTime;

    internal bool Burning => burst || showTime > 0f;

    /// <summary>0 when cool, 1 when too hot to go on.</summary>
    internal float Heat { get; private set; }

    /// <summary>How far the exhaust flaps are closed, 0 to 1.</summary>
    internal float Flaps { get; private set; }

    /// <summary>How strongly the flame burns, 0 to 1.</summary>
    internal float Flame { get; private set; }

    /// <summary>How brightly the gaps between the tiles glow. Fades while they cool, so anyone can see when they are ready again.</summary>
    internal float Glow { get; private set; }

    /// <summary>Set by a burst, until it is back at its normal top speed. Going faster by itself, as in a dive, doesn't count.</summary>
    internal bool Slowing { get; private set; }

    internal bool Cooling => !Burning && Heat > 0f;

    internal bool WeaponsLocked(float speed) => Burning || (Slowing && speed > WeaponSpeed);

    /// <summary>
    /// Burns them for a while at any speed, height and throttle, for a camera. That costs nothing: the real burst is ready right after.
    /// </summary>
    internal void Show(float seconds) => showTime = Math.Max(showTime, seconds);

    /// <param name="able">Both engines run and there is fuel.</param>
    internal void Step(float time, float throttle, float speed, float height, bool able)
    {
        if (time <= 0f) return;
        showTime = able ? Math.Max(0f, showTime - time) : 0f;
        if (burst)
        {
            Heat = Math.Min(1f, Heat + time / BurnTime);
            if (Heat >= 1f || !able || throttle < KeepThrottle || speed < KeepSpeed || height < KeepHeight) burst = false;
        }
        else
        {
            Heat = Math.Max(0f, Heat - time / CoolTime);
            if (Heat <= 0f && able && throttle >= LightThrottle && speed >= LightSpeed && height >= LightHeight) burst = Slowing = true;
        }
        if (!Burning && speed <= NormalSpeed + 1f) Slowing = false;

        Flaps = Burning ? Math.Min(1f, Flaps + time / CloseTime) : Flame > 0f ? Flaps : Math.Max(0f, Flaps - time / OpenTime);
        Flame = Burning && Flaps >= 1f ? Math.Min(1f, Flame + time / LightUpTime) : Burning ? Flame : Math.Max(0f, Flame - time / DieTime);
        float glow = Burning ? Math.Max(Flame, Flaps * Flaps * .5f) : .6f * Heat * Heat;
        // It heats up fast and cools slowly.
        Glow += (glow - Glow) * (1f - (float)Math.Exp(-time * (glow > Glow ? 6f : .9f)));
    }

    /// <summary>How hard the aircraft should speed up now (m/s²). Null while the scramjets have no say.</summary>
    internal float? WantedPush(float speed)
    {
        if (Burning) return Flame <= 0f ? (float?)null : Flame * Push * Clamp((BurstSpeed - speed) / Taper);
        if (Slowing && speed > NormalSpeed) return -Brake * Clamp((speed - NormalSpeed) / Taper + .15f);
        return null;
    }

    private static float Clamp(float t) => t < -1f ? -1f : t > 1f ? 1f : t;
}
