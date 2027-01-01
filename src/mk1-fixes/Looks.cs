using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// What is wrong with the aircraft at first sight: fountains of glowing balls behind parked engines, paint like a mirror, a
/// canopy that can't be seen, and legs that are still folded when it first touches the ground.
/// </summary>
internal static class Looks
{
    private const string Effects = "PWMk1.VFX.AircraftTrailFX", Legs = "PWMk1.PWLandingGearAnimator";
    private const string Skin = "Aircraft_PwMk1", Glass = "Canopy", Pilot = "pilot";

    /// <summary>How much of the author's glow in the nozzles stays.</summary>
    internal const float Glow = 0.25f;

    /// <summary>Metal and gloss of the paint, like the game's own painted aircraft.</summary>
    internal static readonly Color32 Paint = new(20, 0, 0, 100);

    /// <summary>A light smoke tint. The author's was gold and let 93 % through.</summary>
    internal static readonly Color Tint = new(0.045f, 0.05f, 0.055f, 0.5f);

    /// <summary>Gloss of everything the pilot wears.</summary>
    internal const float VisorGloss = 0.4f;

    private static bool visorsDone;
    private static Type effects;
    private static FieldInfo legsAnimator;

    /// <summary>The mod's class that moves the legs.</summary>
    internal static Type LegsType => legsAnimator.DeclaringType;

    private static Texture2D gloss;

    /// <summary>Returns what this version of the mod doesn't have, or null.</summary>
    internal static string Find(Assembly mod)
    {
        effects = mod.GetType(Effects);
        if (effects == null) return "no " + Effects;
        if (AccessTools.Field(effects, "enableCordiumEmbers")?.FieldType != typeof(bool)) return $"no {Effects}.enableCordiumEmbers";
        if (AccessTools.Field(effects, "afterburnerScale")?.FieldType != typeof(float)) return $"no {Effects}.afterburnerScale";
        if (AccessTools.Field(effects, "afterburnerMaterial")?.FieldType != typeof(Material)) return $"no {Effects}.afterburnerMaterial";
        Type legs = mod.GetType(Legs);
        legsAnimator = legs == null ? null : AccessTools.Field(legs, "animator");
        if (legsAnimator?.FieldType != typeof(Animator)) return $"no {Legs}.animator";
        if (AccessTools.Field(legs, "progress")?.FieldType != typeof(float)) return $"no {Legs}.progress";
        return AccessTools.DeclaredMethod(legs, "SnapExtended") == null ? $"no {Legs}.SnapExtended" : null;
    }

    internal static void Install(Harmony harmony) => harmony.Patch(
        AccessTools.DeclaredMethod(LegsType, "SnapExtended"), postfix: new HarmonyMethod(typeof(Looks), nameof(AfterLegsOut)));

    /// <summary>
    /// The feet become solid at once, but the animation only moves them down with the next picture. Until then the aircraft
    /// fell through its own legs, for as long as that picture took.
    /// </summary>
    private static void AfterLegsOut(object __instance)
    {
        if (legsAnimator.GetValue(__instance) is Animator animator && animator != null && animator.isActiveAndEnabled) animator.Update(0f);
    }

    /// <summary>Changes the aircraft's prefab. Safe to do again.</summary>
    internal static void Change(GameObject aircraft)
    {
        if (aircraft == null) return;
        foreach (Component effect in aircraft.GetComponentsInChildren(effects, true)) Calm(effect, effect.gameObject == aircraft);
        foreach (Renderer renderer in aircraft.GetComponentsInChildren<Renderer>(true))
            foreach (Material material in renderer.sharedMaterials)
                if (material == null) continue;
                else if (material.name == Skin && material.HasProperty("_Metallic")) material.SetTexture("_Metallic", Gloss());
                else if (material.name == Glass) Smoke(material);
        Renderer pilot = Array.Find(aircraft.GetComponentsInChildren<Renderer>(true), renderer => renderer.name == Pilot);
        if (pilot != null && !visorsDone)
        {
            visorsDone = true;
            pilot.sharedMaterials = Array.ConvertAll(pilot.sharedMaterials, Dull);
        }
    }

    /// <summary>
    /// The pilot's visor threw the sun back as a white star that covered the head. The pilot uses the game's own material, which
    /// other aircraft share, so this one gets a copy.
    /// </summary>
    private static Material Dull(Material shared)
    {
        if (shared == null) return null;
        var own = new Material(shared);
        foreach (string gloss in new[] { "_Smoothness", "_GlossMapScale", "_Glossiness" })
            if (own.HasProperty(gloss)) own.SetFloat(gloss, Mathf.Min(own.GetFloat(gloss), VisorGloss));
        if (own.HasProperty("_SpecularHighlights")) own.SetFloat("_SpecularHighlights", 0f);
        own.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        return own;
    }

    /// <summary>
    /// The balls also filled the log: 0.35 refuses the way they swirl and says so for each engine in every picture. The set on
    /// the aircraft itself repeats what each nozzle has, and no engine drives it, so it always ran at full power.
    /// </summary>
    internal static void Calm(object effect, bool repeated)
    {
        AccessTools.Field(effects, "enableCordiumEmbers").SetValue(effect, false);
        AccessTools.Field(effects, "afterburnerScale").SetValue(effect, Glow);
        if (repeated) AccessTools.Field(effects, "afterburnerMaterial").SetValue(effect, null);
    }

    /// <summary>Takes out the author's glow behind the engines. His contrails stay.</summary>
    internal static void NoGlow(GameObject aircraft)
    {
        foreach (Component effect in aircraft.GetComponentsInChildren(effects, true)) AccessTools.Field(effects, "afterburnerMaterial").SetValue(effect, null);
    }

    private static void Smoke(Material glass)
    {
        glass.SetColor("_BaseColor", Tint);
        glass.SetFloat("_Metallic", 0f);
        glass.SetFloat("_Smoothness", 0.93f);
    }

    /// <summary>One even value for the whole aircraft. Metal is in red, gloss in alpha.</summary>
    private static Texture2D Gloss()
    {
        if (gloss != null) return gloss;
        gloss = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "Mk.1 gloss", hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Color32[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Paint;
        gloss.SetPixels32(pixels);
        gloss.Apply(false, true);
        return gloss;
    }
}
