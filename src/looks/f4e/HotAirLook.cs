using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.F4e;

/// <summary>
/// The F-4E brings its own hot air behind the engines, two layers of particles that bend what is behind them. Their waves are so narrow
/// and steep that neighbouring pixels come from places far apart: the tail's colours lay behind it as loose dots, and the ground as a weave.
/// Here each particle has one broad wave, and bends less. Where the air is, and when, stays the mod's.
/// </summary>
internal sealed class HotAirLook : Look
{
    internal const string ModId = "com.user.f4phantom";

    /// <summary>How much of the mod's strength is left.</summary>
    internal const float Strength = .3f;

    private const int Size = 64;
    private const string Rig = "F4PhantomMod.F4EngineHeatHazeRig";

    private static Part part;
    private static FieldInfo[] materials;
    private static Texture2D relief;

    internal HotAirLook() => part = new Part(this, "waves");

    internal override string Name => "F-4E hot air";
    internal override string Folder => "f4e";
    internal override string Mod => ModId;

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Fixes, "F-4E hot air", "Soft waves in the hot air behind the F-4E's engines, instead of loose dots in the colours of its tail."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Type rig = Find.Type(mod, Rig);
        materials = new[] { Find.Field(rig, "coreMatInst"), Find.Field(rig, "plumeMatInst") };
        harmony.Patch(Find.Method(rig, "Resolve"), postfix: Find.Own(typeof(HotAirLook), nameof(AfterResolve)));
        harmony.Patch(Find.Method(rig, "ApplyMaterialDistortion"), prefix: Find.Own(typeof(HotAirLook), nameof(BeforeStrength)));
    }

    /// <summary>Each F-4E has two materials of its own, made in here.</summary>
    private static void AfterResolve(object __instance) => part.Do(() =>
    {
        foreach (FieldInfo field in materials)
            if (field.GetValue(__instance) is Material air && air != null) air.SetTexture("_BumpMap", Relief());
    });

    private static void BeforeStrength(ref float strengthScaled)
    {
        if (!part.Stopped) strengthScaled *= Strength;
    }

    private static Texture2D Relief()
    {
        if (relief != null) return relief;
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                (float across, float up) = Slope((x + .5f) / Size * 2f - 1f, (y + .5f) / Size * 2f - 1f);
                byte green = Byte(up);
                pixels[y * Size + x] = new Color32(255, green, green, Byte(across)); // the order in which the game's shaders read a relief
            }
        relief = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = "Looks F-4E hot air", wrapMode = TextureWrapMode.Clamp };
        relief.SetPixels32(pixels);
        relief.Apply(true, true);
        return relief;
    }

    private static byte Byte(float slope) => (byte)Mathf.RoundToInt((slope * .5f + .5f) * 255f);

    /// <summary>Which way a particle bends the view at a place on it, from -1 to 1 both ways: one wave from edge to edge, and nothing at the rim.</summary>
    internal static (float across, float up) Slope(float x, float y)
    {
        float rim = Mathf.Clamp01(1f - x * x - y * y);
        return (.8f * rim * Mathf.Sin(Mathf.PI * y + .7f), .8f * rim * Mathf.Sin(Mathf.PI * x - .4f));
    }
}
