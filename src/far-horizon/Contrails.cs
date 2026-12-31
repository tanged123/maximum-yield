using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FarHorizon;

/// <summary>
/// Makes the condensation trails of Client Effects &amp; Weather soft. The game itself has none. The mod draws each as a ribbon that keeps
/// its width and full opacity for minutes, with a picture that has no smaller copies for the distance, so from afar it is a hard white
/// line. A ribbon also holds at most 1,000 points: a fast jet runs out, and what it flew meanwhile becomes one straight line.
/// </summary>
internal static class Contrails
{
    /// <summary>The most points the mod gives one trail.</summary>
    internal const int MostPoints = 1000;

    /// <summary>Points a trail may use, a little below the limit because the oldest ones go a moment late.</summary>
    internal const int PointsUsed = 950;

    /// <summary>Below this speed (m/s) the mod halves the distance between points.</summary>
    internal const float SlowBelow = 600f / 3.6f;

    /// <summary>How much wider than the mod's final width a trail is when it disappears.</summary>
    internal const float SpreadsTo = 3f;

    private const string Trails = "KropClientEffects.Patches.ContrailEffectPatch", Pictures = "KropClientEffects.EffectTextures";

    private static Func<bool> on;
    private static Func<float> spacing, lifetime, widenTime, firstWidth, finalWidth;
    private static AccessTools.FieldRef<object, float> untilNextPoint;
    private static Texture hard, soft;
    private static bool pictureFailed;

    internal static void Install(Harmony harmony, Func<bool> setting)
    {
        on = setting;
        Type trails = AccessTools.TypeByName(Trails) ?? throw new MissingMemberException("Not found: " + Trails);
        Type pictures = AccessTools.TypeByName(Pictures) ?? throw new MissingMemberException("Not found: " + Pictures);
        spacing = Number(trails, "SegmentLengthFastMeters");
        lifetime = Number(trails, "LifetimeSeconds");
        widenTime = Number(trails, "WidenDurationSeconds");
        Type settings = trails.Assembly.GetType("KropClientEffects.ContrailConfig") ?? throw new MissingMemberException("Not found: ContrailConfig");
        firstWidth = Number(settings, "StartThickness");
        finalWidth = Number(settings, "EndThickness");

        MethodInfo tune = Method(trails, "ApplyTuning", typeof(ParticleSystem));
        MethodInfo material = Method(pictures, "GetContrailMaterial");
        MethodInfo drive = AccessTools.DeclaredMethod(trails, "DriveContrail");
        if (drive == null || !Array.Exists(drive.GetParameters(), p => p.Name == "velocity" && p.ParameterType == typeof(Vector3)))
            throw new MissingMemberException("Not found: DriveContrail with a velocity");
        untilNextPoint = AccessTools.FieldRefAccess<float>(drive.GetParameters()[0].ParameterType, "EmitCounter");

        harmony.Patch(tune, postfix: new HarmonyMethod(typeof(Contrails), nameof(AfterTuning)));
        harmony.Patch(material, postfix: new HarmonyMethod(typeof(Contrails), nameof(AfterMaterial)));
        harmony.Patch(drive, prefix: new HarmonyMethod(typeof(Contrails), nameof(BeforeDrive)));
    }

    private static Func<float> Number(Type type, string property)
    {
        MethodInfo get = AccessTools.DeclaredPropertyGetter(type, property);
        if (get == null || get.ReturnType != typeof(float)) throw new MissingMemberException("Not found: " + property);
        return (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), get);
    }

    private static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        AccessTools.DeclaredMethod(type, name, parameters) ?? throw new MissingMemberException("Not found: " + name);

    /// <summary>Metres between two points, wide enough that a trail never runs out of them.</summary>
    internal static float Spacing(float speed, float normal, float life) =>
        Math.Max(speed >= SlowBelow ? normal : normal * .5f, speed * life / PointsUsed);

    /// <summary>
    /// Width over a trail's life, as multiples of its first width: the mod's own widening, then on to three times that. Each key has its
    /// slope, so the trail keeps growing through the middle one.
    /// </summary>
    internal static (float time, float width, float slope)[] Widths(float first, float final, float widen, float life)
    {
        float join = Math.Min(Math.Max(widen / life, .01f), .5f), slope = final * (SpreadsTo - 1f) / first / (1f - join);
        return new[] { (0f, 1f, 0f), (join, final / first, slope), (1f, final * SpreadsTo / first, slope) };
    }

    /// <summary>Opacity over a trail's life: it thins as it spreads, and is gone at the end without a last jump.</summary>
    internal static readonly (float time, float opacity)[] Opacity = { (0f, 0f), (.01f, 1f), (.06f, .95f), (.3f, .8f), (.7f, .5f), (1f, 0f) };

    // Runs when a trail is made and when the mod's settings change. The mod has just set width and opacity its own way.
    private static void AfterTuning(ParticleSystem system)
    {
        if (!on()) return;
        float first = firstWidth();
        ParticleSystem.MainModule main = system.main;
        // Every point differs a little in width and opacity, so the trail isn't an even band.
        main.startSize = new ParticleSystem.MinMaxCurve(first * .85f, first * 1.15f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, .8f), Color.white);

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(Array.ConvertAll(
            Widths(first, finalWidth(), widenTime(), lifetime()), k => new Keyframe(k.time, k.width, k.slope, k.slope))));

        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            Array.ConvertAll(Opacity, k => new GradientAlphaKey(k.opacity, k.time)));
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.color = gradient;
    }

    // The mod adds the distance flown, in spacings, and sets a point at 1. Taking away the difference beforehand spaces them wider.
    private static void BeforeDrive(object state, Vector3 velocity)
    {
        if (on()) untilNextPoint(state) -= Excess(velocity.magnitude, Time.fixedDeltaTime, spacing(), lifetime());
    }

    /// <summary>What the mod counts too much in one step, in spacings of its own.</summary>
    internal static float Excess(float speed, float step, float normal, float life)
    {
        float mods = speed >= SlowBelow ? normal : normal * .5f;
        return step * speed * (1f / mods - 1f / Spacing(speed, normal, life));
    }

    // Asked for once per new trail; all trails share the one material.
    private static void AfterMaterial(Material __result)
    {
        if (__result == null || pictureFailed) return;
        try
        {
            if (soft == null)
            {
                hard = __result.mainTexture;
                soft = WithSmallerCopies((Texture2D)hard);
                Plugin.Log.LogInfo($"Contrails: soft trails are on, their picture has {soft.mipmapCount} sizes");
            }
            __result.mainTexture = on() ? soft : hard;
        }
        catch (Exception e)
        {
            pictureFailed = true;
            Plugin.Log.LogWarning("Contrails: distant trails keep a rough edge. " + e.Message);
        }
    }

    private static Texture2D WithSmallerCopies(Texture2D picture)
    {
        var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, true)
        {
            name = "Soft contrail", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear, anisoLevel = 8,
        };
        copy.SetPixels32(picture.GetPixels32());
        copy.Apply(true, true);
        return copy;
    }
}
