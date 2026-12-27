using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.J36;

/// <summary>
/// A smoother skin for the J-36 Yulong, without rivets and zigzag joints. Every J-36 is a copy of one prefab, whose skin materials all
/// share the mod's relief, shade and gloss, so changing those materials before a mission begins changes every J-36 in it. Its two liveries
/// are swapped when the game puts one on. Nothing changes until all five pictures are there, because they only fit each other.
/// </summary>
internal sealed class YulongLook : Look
{
    internal const string Before = "tanged123.j36looks";
    private const string AircraftKey = "Eroge_J36_Yulong";

    /// <summary>The mod's picture, our file for it, and whether it holds numbers instead of colours.</summary>
    private static readonly (string theirs, string file, bool linear)[] Swaps =
    {
        ("J36_Skin_BaseNormal_2K", "relief.bin", true),
        ("J36_Skin_AO_2K", "shade.bin", true),
        ("J36_Skin_MetallicSmoothness_2K", "gloss.bin", true),
        ("J36_Skin_BaseColor_2K", "colour.bin", false),
        ("J36_Skin_Mix2_BaseColor_2K", "colour2.bin", false),
    };

    /// <summary>Our pictures by the name of the mod's. Null until all are there.</summary>
    private static Dictionary<string, Texture2D> ready;

    private readonly Part skin;

    internal YulongLook() => skin = new Part(this, "skin");

    internal override string Name => "J-36";
    internal override string Folder => "j36";
    internal override IEnumerable<string> Files => Swaps.Select(swap => swap.file);

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "J-36 Yulong", "No rivets and fewer, fainter seams, in all of its liveries.", new Earlier(Before, "Looks", "Smooth skin")),
    };

    internal override void Start(Harmony harmony, Assembly mod) =>
        harmony.Patch(Find.Method(typeof(LiveryBehaviour), "SetLivery"), prefix: Find.Own(typeof(YulongLook), nameof(BeforeSetLivery)));

    /// <summary>What every J-36 is copied from, or null if it isn't installed. Blueprinter adds it, so it isn't there when the plugin starts.</summary>
    private static GameObject Model =>
        Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(AircraftKey, out UnitDefinition unit) ? unit.unitPrefab : null;

    internal override IEnumerable<bool> Steps()
    {
        if (Model == null)
        {
            Say("isn't installed");
            yield break;
        }
        Pictures.Want(this, Swaps.Select(swap => new Pictures.Source(At(swap.file), swap.linear)).ToArray(), Dress, skin.Stop);
    }

    private void Dress()
    {
        Dictionary<string, Texture2D> ours = Swaps.ToDictionary(swap => swap.theirs, swap => Pictures.Get(At(swap.file)));
        Say($"skin: {Dress(Model.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials), ours)} materials changed");
        ready = ours;
    }

    /// <summary>The first J-36 that gets one of the mod's two liveries changes it for all others.</summary>
    private static void BeforeSetLivery(LiveryData livery)
    {
        if (ready != null && livery != null && livery.Texture != null && ready.TryGetValue(livery.Texture.name, out Texture2D picture)) livery.Texture = picture;
    }

    private static int Dress(IEnumerable<Material> materials, Dictionary<string, Texture2D> ours)
    {
        int changed = 0;
        foreach (Material material in materials.Where(m => m != null).Distinct())
        {
            // Eroge Compat may have given them the game's shader, which has the same slots.
            bool isSkin = false;
            foreach (string slot in material.GetTexturePropertyNames())
            {
                Texture worn = material.GetTexture(slot);
                if (worn == null || !ours.TryGetValue(worn.name, out Texture2D picture)) continue;
                material.SetTexture(slot, picture);
                isSkin = true;
            }
            if (isSkin) changed++;
        }
        if (changed == 0) throw new InvalidOperationException("none of its materials shows the pictures this plugin knows");
        return changed;
    }
}
