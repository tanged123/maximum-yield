using System;

namespace WingVapour;

/// <summary>When and how strongly vapour forms. Plain numbers only, so that check/rules can run it without the game.</summary>
internal static class Rules
{
    /// <summary>The air's dampness (0 to 1) where no weather mod tells it, without clouds and in full cloud cover.</summary>
    internal const float ClearSky = .4f, Overcast = .9f;

    /// <summary>G at which vapour starts over the wings of a 15 t fighter in bone-dry and in soaked air.</summary>
    internal const float DryStart = 6.5f, DampStart = 3f;

    /// <summary>So many G past the start, the vapour is as thick as it gets.</summary>
    internal const float Growth = 3f;

    /// <summary>The Mach numbers between which a shock cone shows, strongest in the middle.</summary>
    internal const float ConeFrom = .94f, ConeTo = 1.05f;

    /// <summary>
    /// Dampness where the aircraft flies, 0 to 1. <paramref name="weather"/> is what the weather says at the ground. The height of the clouds
    /// is damper, and high up the cold air holds hardly any water.
    /// </summary>
    internal static float Damp(float weather, float altitude, float cloudHeight)
    {
        float nearClouds = 1f - Ramp(150f, 600f, Math.Abs(altitude - cloudHeight));
        return Math.Clamp(weather + .3f * nearClouds, 0f, 1f) * (1f - .9f * Smooth(4000f, 11000f, altitude));
    }

    /// <summary>
    /// How thick the vapour over the wings is, 0 to 1. Heavy aircraft carry more load on each square metre of wing, so theirs starts at
    /// fewer G. Near the speed of sound it starts earlier, and slow flight at a steep angle gives thinner vapour without much G.
    /// </summary>
    internal static float Wings(float g, float angle, float speed, float mach, float density, float damp, float tonnes)
    {
        float heavy = Math.Clamp((float)Math.Pow(15f / Math.Max(tonnes, 1f), .25), .55f, 1.1f);
        float start = (DryStart + (DampStart - DryStart) * damp) * heavy * (1f - .2f * Bell(.8f, 1.1f, mach));
        float pulling = Ramp(start, start + Growth * heavy, g) * Smooth(80f, 160f, speed);
        float steep = .6f * Ramp(14f, 28f, angle) * Smooth(60f, 110f, speed) * Smooth(1f, 2f, g) * damp;
        return Math.Max(pulling, steep) * Smooth(.25f, .7f, density) * (.45f + .55f * damp);
    }

    /// <summary>How thick the shock cone is, 0 to 1: only close to Mach 1, and only low down or in damp air.</summary>
    internal static float Cone(float mach, float density, float damp) =>
        Bell(ConeFrom, ConeTo, mach) * Smooth(.15f, .5f, damp) * Smooth(.3f, .8f, density);

    /// <summary>How much of the half span the vapour covers, from the wing root outwards.</summary>
    internal static float Reach(float strength) => .4f + .6f * Smooth(0f, .8f, strength);

    /// <summary>From farther away (m) the vapour of an aircraft this wide (m) isn't drawn.</summary>
    internal static float SeenFrom(float span) => Math.Clamp(150f * span, 2000f, 4000f);

    /// <summary>Far away, fewer and wider streaks give the same picture: 1 near the camera, up to 4 far off.</summary>
    internal static float Coarse(float distance, float span) => Math.Clamp(distance / (25f * Math.Max(span, 1f)), 1f, 4f);

    /// <summary>The next value of something that grows within about 0.1 s and fades a little slower.</summary>
    internal static float Follow(float now, float wanted, float seconds)
    {
        float time = wanted > now ? .08f : .15f;
        return now + (wanted - now) * (1f - (float)Math.Exp(-seconds / time));
    }

    internal static float Ramp(float from, float to, float x) => Math.Clamp((x - from) / (to - from), 0f, 1f);

    internal static float Smooth(float from, float to, float x)
    {
        float t = Ramp(from, to, x);
        return t * t * (3f - 2f * t);
    }

    /// <summary>0 at both ends, 1 in the middle.</summary>
    private static float Bell(float from, float to, float x)
    {
        float middle = (from + to) / 2f;
        return Smooth(from, middle, x) * (1f - Smooth(middle, to, x));
    }
}
