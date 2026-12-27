using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Looks.Su25;

/// <summary>
/// The mod paints everything one can see with a plain material that the game doesn't know, and hands liveries and damage to the
/// hidden parts of the aircraft it was made from. This gives the visible parts the game's own aircraft skin, with our relief and
/// gloss, and puts them on the game's lists, so that liveries, bullet holes and scorch marks show.
/// </summary>
internal static class Skin
{
    private const string Plain = "Su-25_material_0", OwnLivery = "Su25Camouflage", Paint = "skin.bin", Relief = "relief.bin", Gloss = "gloss.bin";

    internal static readonly string[] Files = { Paint, Relief, Gloss };

    /// <summary>What waits for our pictures.</summary>
    private static readonly List<Renderer> undressed = new List<Renderer>();
    private static readonly List<LiveryData> unpainted = new List<LiveryData>();
    private static Look look;
    private static Part part;
    private static Material skin;

    /// <summary>Which of the game's parts a visible part belongs to, by the start of its name. {0} is the side, L or R.</summary>
    private static readonly (string start, string part)[] Places =
    {
        ("AntennasTail", "tail"), ("Tail", "tail"), ("Chaffs", "tail"), ("HorizontalStabilizer", "hstab_{0}"),
        ("Airbrake", "wingtip_{0}"), ("LightBox", "wingtip_{0}"), ("LightLanding", "wingtip_{0}"), ("LightRed", "wingtip_L"), ("LightGreen", "wingtip_R"),
        ("Slat1", "wing3_{0}"), ("Slat2", "wing3_{0}"), ("Slat5", "wing1_{0}"), ("Slat", "wing2_{0}"),
        ("Pylon1", "wing3_{0}"), ("Pylon5", "wing1_{0}"), ("Pylon", "wing2_{0}"), ("Wing", "wing2_{0}"),
        ("EngineIntakes", "engine_{0}"), ("EngineNozzle", "engine_{0}"), ("EngineExhaust", "engine_{0}"), ("Flares", "engine_{0}"),
        ("Engine", "wing1_{0}"), ("Intake", "wing1_{0}"), ("Turbine", "wing1_{0}"),
        ("GearDoorNose", "cockpit"), ("GearBoxNose", "cockpit"), ("GearDoor", "wing1_{0}"), ("GearBox", "wing1_{0}"),
        ("AntennasNose", "nose"), ("Optics", "nose"), ("AntennasFuselage", "fuselage_R"), ("Fuselage", "fuselage_F"), ("", "cockpit"),
    };

    internal static void Install(Harmony harmony, Look owner, Part ours)
    {
        look = owner;
        part = ours;
        harmony.Patch(Find.Method(typeof(LiveryBehaviour), "SetLivery"), prefix: Find.Own(typeof(Skin), nameof(BeforeLivery)));
    }

    /// <summary>Gets the pictures, and dresses what waits for them once all three are there.</summary>
    internal static void Fetch() =>
        Pictures.Want(look, new[] { new Pictures.Source(look.At(Paint), linear: false), new Pictures.Source(look.At(Relief), linear: true), new Pictures.Source(look.At(Gloss), linear: true) }, Dress, part.Stop);

    internal static string Connect(Aircraft aircraft)
    {
        // The hidden parts still have the lists that the visible ones are missing from, and the game's material.
        var parts = new Dictionary<string, UnitPart>();
        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true)) parts[part.name] = part;
        Material game = parts.Values.SelectMany(Listed).Where(r => r != null).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && m.HasProperty("_Livery"));
        if (game == null) return "the game's aircraft skin is missing, nothing changed";

        int count = 0, listed = 0;
        foreach (MeshRenderer renderer in aircraft.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.name.EndsWith("Interior", StringComparison.Ordinal) || renderer.sharedMaterials.Length != 1) continue;
            Material old = renderer.sharedMaterial;
            if (old == null || !old.name.StartsWith(Plain, StringComparison.Ordinal)) continue;
            if (skin == null) skin = Make(game, old);
            renderer.sharedMaterial = skin;
            count++;
            undressed.Add(renderer);
            if (Owner(parts, renderer) is UnitPart owner)
            {
                Listed(owner).Add(renderer);
                listed++;
            }
        }
        if (count > 0) Fetch();
        return $"{count} parts, {listed} of them with liveries and damage";
    }

    /// <summary>
    /// A flap or rudder hangs on the game's part that moves it, and after Breakup so does everything else. Without it the rest hangs
    /// together under the aircraft, so its name decides.
    /// </summary>
    private static UnitPart Owner(Dictionary<string, UnitPart> parts, Renderer renderer)
    {
        UnitPart above = renderer.GetComponentInParent<AeroPart>(true);
        // The middle of the hull is a part of its own, on the aircraft itself.
        if (renderer.name.IndexOf(Breakup.Cut) >= 0) return above;
        if (above != null && above.transform != renderer.transform.root && above.GetComponent<Aircraft>() == null) return above;
        return parts.TryGetValue(PlaceOf(renderer.name), out UnitPart part) ? part : null;
    }

    internal static string PlaceOf(string name) =>
        string.Format(Places.First(place => name.StartsWith(place.start, StringComparison.Ordinal)).part, name.EndsWith("Right", StringComparison.Ordinal) ? "R" : "L");

    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");

    private static List<Renderer> Listed(UnitPart part) => (damage(part) ??= new DamageMaterial()).renderers;

    internal static Material Make(Material game, Material old)
    {
        var made = new Material(game) { name = "Looks Su-25 skin" };
        Texture picture = old.GetTexture("_BaseMap");
        made.SetTexture("_Basecolor", picture);
        made.SetTexture("_Livery", picture);
        // Without a picture the surface would keep the relief of another aircraft, so it is flat and dull until ours is there.
        made.SetTexture("_Normal", Single(Flat));
        made.SetTexture("_Metallic", Single(new Color32(0, 0, 0, 80)));
        // The game's baked shading is drawn for the layout of the aircraft it came from. Its shadows would lie anywhere on this one,
        // black wherever the sun doesn't reach, under every livery. Our paint has its own shading, so there is none here.
        made.SetTexture("_AO", Single(new Color32(255, 255, 255, 255)));
        made.SetFloat("_HitPoints", 100f);
        return made;
    }

    internal static Color32 Flat => new Color32(128, 128, 255, 255);

    internal static Texture2D Single(Color32 colour)
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "Looks Su-25 " + colour };
        texture.SetPixels32(new[] { colour });
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>
    /// The game is about to put the mod's camouflage on all listed parts. The same asset paints parts later, so the picture is
    /// changed in the asset. It may be unloaded and loaded again with the mod's picture, so this looks every time.
    /// </summary>
    private static void BeforeLivery(LiveryData livery)
    {
        if (livery == null || livery.name != OwnLivery) return;
        part.Do(() =>
        {
            unpainted.Add(livery);
            Fetch();
        });
    }

    private static void Dress()
    {
        Texture2D paint = Pictures.Get(look.At(Paint)), relief = Pictures.Get(look.At(Relief)), gloss = Pictures.Get(look.At(Gloss));
        Texture old = skin != null ? skin.GetTexture("_Basecolor") : null;
        // Each part has a copy of the skin by now if it has worn a livery.
        foreach (Material material in undressed.Where(r => r != null).Select(r => r.sharedMaterial).Append(skin).Where(m => m != null).Distinct().ToArray())
        {
            if (material.GetTexture("_Livery") == old)
            {
                material.SetTexture("_Livery", paint);
                material.SetFloat("_Glossiness", 0f);
            }
            material.SetTexture("_Basecolor", paint);
            material.SetTexture("_Normal", relief);
            material.SetTexture("_Metallic", gloss);
        }
        undressed.Clear();
        foreach (LiveryData livery in unpainted.Where(l => l != null))
        {
            livery.Texture = paint;
            livery.Glossiness = 0f;          // ours is in the gloss picture
        }
        unpainted.Clear();
    }
}
