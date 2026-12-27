using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace J36Looks;

/// <summary>
/// Swaps five pictures. Every J-36 is a copy of one prefab, whose skin materials all share the mod's relief, shade and gloss, so changing
/// those materials before a mission begins changes every J-36 in it. Its two liveries are swapped when the game puts one on.
/// </summary>
internal static class Skin
{
    private const string AircraftKey = "Eroge_J36_Yulong";
    private const string Colour = "J36_Skin_BaseColor_2K", Colour2 = "J36_Skin_Mix2_BaseColor_2K";

    /// <summary>The mod's picture, our file for it, and whether it holds numbers instead of colours.</summary>
    private static readonly (string theirs, string file, bool linear)[] Pictures =
    {
        ("J36_Skin_BaseNormal_2K", "relief.bin", true),
        ("J36_Skin_AO_2K", "shade.bin", true),
        ("J36_Skin_MetallicSmoothness_2K", "gloss.bin", true),
        (Colour, "colour.bin", false),
        (Colour2, "colour2.bin", false),
    };

    internal static IEnumerable<string> Files => Pictures.Select(picture => picture.file);

    internal static bool Installed => Model != null;

    /// <summary>What every J-36 is copied from.</summary>
    private static GameObject Model =>
        Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(AircraftKey, out UnitDefinition unit) ? unit.unitPrefab : null;

    /// <summary>The work while the first mission after <see cref="Plugin.WhenModsAreIn"/> loads. Nothing changes until all pictures are there, because they only fit each other.</summary>
    internal static IEnumerable<bool> Steps(string folder)
    {
        var ours = new Dictionary<string, Texture2D>();
        foreach (bool worked in Load(folder, ours)) yield return worked;
        Plugin.Log.LogInfo($"J-36 skin: {Dress(Model.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials), ours)} materials changed");
        Ready = ours;
    }

    internal static IEnumerable<bool> Load(string folder, Dictionary<string, Texture2D> ours)
    {
        foreach ((string theirs, string file, bool linear) in Pictures)
        {
            var picture = new PackedPicture(Path.Combine(folder, file), "J-36 Looks " + theirs, linear);
            while (picture.Texture == null)
            {
                if (picture.Waiting) picture.Step();
                yield return picture.Texture != null;
            }
            ours.Add(theirs, picture.Texture);
        }
    }

    /// <summary>Null until all pictures are there.</summary>
    internal static Dictionary<string, Texture2D> Ready;

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"), prefix: new HarmonyMethod(typeof(Skin), nameof(BeforeSetLivery)));

    /// <summary>The first J-36 that gets one of the mod's two liveries changes it for all others.</summary>
    private static void BeforeSetLivery(LiveryData livery)
    {
        if (Ready != null && livery != null && livery.Texture != null && Ready.TryGetValue(livery.Texture.name, out Texture2D picture)) livery.Texture = picture;
    }

    internal static int Dress(IEnumerable<Material> materials, Dictionary<string, Texture2D> ours)
    {
        int changed = 0;
        foreach (Material material in materials.Where(m => m != null).Distinct())
        {
            // Eroge Compat may have given them the game's shader, which has the same slots.
            bool skin = false;
            foreach (string slot in material.GetTexturePropertyNames())
            {
                Texture worn = material.GetTexture(slot);
                if (worn == null || !ours.TryGetValue(worn.name, out Texture2D picture)) continue;
                material.SetTexture(slot, picture);
                skin = true;
            }
            if (skin) changed++;
        }
        if (changed == 0) throw new InvalidOperationException("none of its materials shows the pictures this plugin knows");
        return changed;
    }
}
