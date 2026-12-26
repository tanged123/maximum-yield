using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LivelierSea;

/// <summary>Raises what Client Effects &amp; Weather hands its sea shader each frame. Stronger weather keeps its own, higher values.</summary>
internal static class Sea
{
    private const string Dressing = "BoscaliSummer.Modules.Weather.Visuals.OceanDressing";
    private const string State = "BoscaliSummer.Modules.Weather.Domain.SeaState";

    /// <summary>Place of the foam texture in the mod's list of layers, and how many metres it covers there and here.</summary>
    private const int FoamLayer = 2;
    private const float ModFoamTile = 46f, FoamTile = 92f;

    /// <summary>Share of the sea under solid white crests. The rest of the foam is lace, from the foam texture.</summary>
    private const float Crests = 0.0004f;

    /// <summary>Foam far away, where single patches are too small to draw.</summary>
    private const float FarFoam = 0.01f;

    private const float Ripples = 0.86f, Gusts = 0.6f;

    // Vectors of the mod's shader: _OceanSea is roughness, limit for crests, limit for lace, far foam. A lower limit means
    // more foam. _OceanWind is the wind's direction twice, ripples, gusts.
    private static readonly int SeaId = Shader.PropertyToID("_OceanSea");
    private static readonly int WindId = Shader.PropertyToID("_OceanWind");
    private static readonly int DeepId = Shader.PropertyToID("_OceanDeep");

    private static Func<Look> look;
    private static FieldInfo water;
    private static float[] tiles;

    internal static void Install(Harmony harmony, Func<Look> settings)
    {
        look = settings;
        Type dressing = Find(Dressing), state = Find(State);
        MethodInfo upload = Need(AccessTools.DeclaredMethod(dressing, "Upload"), "Upload");
        MethodInfo amplitudes = Need(AccessTools.DeclaredMethod(state, "Amplitudes", new[] { typeof(float), typeof(float[]) }), "Amplitudes");
        water = Need(AccessTools.DeclaredField(dressing, "water"), "water");
        tiles = Need(AccessTools.DeclaredField(dressing, "Tile"), "Tile").GetValue(null) as float[];
        if (tiles == null || tiles.Length <= FoamLayer || tiles[FoamLayer] != ModFoamTile)
            throw new MissingMemberException("The foam layer has changed");
        harmony.Patch(amplitudes, prefix: new HarmonyMethod(typeof(Sea), nameof(BeforeAmplitudes)));
        harmony.Patch(upload, prefix: new HarmonyMethod(typeof(Sea), nameof(BeforeUpload)),
            postfix: new HarmonyMethod(typeof(Sea), nameof(AfterUpload)));
    }

    // By position, because the names of the arguments are the mod's own.
    private static void BeforeAmplitudes(ref float __0)
    {
        Look wanted = look();
        if (wanted.On) __0 = Math.Max(__0, wanted.LeastWind);
    }

    /// <summary>The mod reads the size of its layers here and when it moves them along.</summary>
    private static void BeforeUpload()
    {
        Look wanted = look();
        tiles[FoamLayer] = wanted.On && wanted.Foam > 0f ? FoamTile : ModFoamTile;
    }

    private static void AfterUpload(object __instance)
    {
        Look wanted = look();
        if (!wanted.On || water.GetValue(__instance) is not Material material || material == null) return;
        material.SetVector(SeaId, Foam(material.GetVector(SeaId), wanted.Foam));
        material.SetVector(WindId, Wind(material.GetVector(WindId)));
        if (wanted.Dark) material.SetColor(DeepId, Darker(material.GetColor(DeepId)));
    }

    internal static Vector4 Foam(Vector4 sea, float share) => share <= 0f ? sea
        : new Vector4(sea.x, Math.Min(sea.y, Limit(Crests)), Math.Min(sea.z, Limit(share)), Math.Max(sea.w, FarFoam));

    internal static Vector4 Wind(Vector4 wind) => new(wind.x, wind.y, Math.Max(wind.z, Ripples), Math.Max(wind.w, Gusts));

    internal static Color Darker(Color deep) => new(deep.r * 0.83f, deep.g * 0.67f, deep.b * 0.68f, deep.a);

    /// <summary>
    /// The height, in standard deviations, that only this share of a random sea rises above. The usual approximation of the
    /// normal distribution's upper tail, Abramowitz and Stegun 26.2.23, for shares up to one half.
    /// </summary>
    internal static float Limit(float share)
    {
        double t = Math.Sqrt(-2.0 * Math.Log(Math.Min(Math.Max(share, 1e-6), 0.5)));
        return (float)(t - (2.515517 + t * (0.802853 + t * 0.010328)) / (1.0 + t * (1.432788 + t * (0.189269 + t * 0.001308))));
    }

    private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null)
        ?? throw new MissingMemberException("Not found in this version of Client Effects & Weather: " + name);

    private static T Need<T>(T member, string name) where T : MemberInfo =>
        member ?? throw new MissingMemberException("Not found in this version of Client Effects & Weather: " + name);
}
