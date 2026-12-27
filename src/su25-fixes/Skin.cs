using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace Su25Fixes;

/// <summary>
/// The mod paints everything one can see with a plain material that the game doesn't know, and hands liveries and damage to the
/// hidden parts of the aircraft it was made from. This gives the visible parts the game's own aircraft skin, with our relief and
/// gloss, and puts them on the game's lists, so that liveries, bullet holes and scorch marks show.
/// </summary>
internal static class Skin
{
    private const string Plain = "Su-25_material_0", OwnLivery = "Su25Camouflage", Paint = "skin.bin", Relief = "relief.bin", Gloss = "gloss.bin";

    private static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
    private static readonly List<Renderer> undressed = new List<Renderer>();
    private static readonly List<LiveryData> unpainted = new List<LiveryData>();
    private static Material skin;
    private static bool stopped;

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
            if (Find(parts, renderer) is UnitPart owner)
            {
                Listed(owner).Add(renderer);
                listed++;
            }
        }
        if (count > 0) Loader.Start(Continue);
        return $"{count} parts, {listed} of them with liveries and damage";
    }

    /// <summary>
    /// A flap or rudder hangs on the game's part that moves it, and after Breakup so does everything else. Without it the rest hangs
    /// together under the aircraft, so its name decides.
    /// </summary>
    private static UnitPart Find(Dictionary<string, UnitPart> parts, Renderer renderer)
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
        var made = new Material(game) { name = "Su-25 Fixes skin" };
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
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "Su-25 Fixes " + colour };
        texture.SetPixels32(new[] { colour });
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>
    /// The game is about to put the mod's camouflage on all listed parts. The same asset paints parts later, so the picture is
    /// changed in the asset. It may be unloaded and loaded again with the mod's picture, so this looks every time.
    /// </summary>
    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery")]
    [HarmonyPrefix]
    private static void BeforeLivery(LiveryData livery)
    {
        if (stopped || livery == null || livery.name != OwnLivery) return;
        try
        {
            if (Get(Paint).Texture != null) Repaint(livery);
            else
            {
                if (!unpainted.Contains(livery)) unpainted.Add(livery);
                Loader.Start(Continue);
            }
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    private static void Repaint(LiveryData livery)
    {
        livery.Texture = Get(Paint).Texture;
        livery.Glossiness = 0f;          // ours is in the gloss picture
    }

    private static Picture Get(string file)
    {
        if (!pictures.TryGetValue(file, out Picture picture)) pictures.Add(file, picture = new Picture(file, file != Paint));
        return picture;
    }

    /// <summary>The pictures, in steps for the loading screen.</summary>
    internal static IEnumerable<bool> Steps()
    {
        // All three are unpacked side by side.
        foreach (Picture picture in new[] { Get(Paint), Get(Relief), Get(Gloss) })
        {
            while (picture.Texture == null && !picture.Unpacked) yield return false;
            if (picture.Texture == null) picture.Upload();
            yield return true;
        }
    }

    /// <summary>Called every frame while pictures are on their way. Hands one a frame to the graphics card; false when all is done.</summary>
    internal static bool Continue()
    {
        if (stopped) return false;
        try
        {
            Picture[] all = { Get(Paint), Get(Relief), Get(Gloss) };
            if (all.Any(p => p.Texture == null))
            {
                all.FirstOrDefault(p => p.Texture == null && p.Unpacked)?.Upload();
                return true;
            }
            Texture old = skin != null ? skin.GetTexture("_Basecolor") : null;
            // Each part has a copy of the skin by now if it has worn a livery.
            foreach (Material material in undressed.Where(r => r != null).Select(r => r.sharedMaterial).Append(skin).Where(m => m != null).Distinct().ToArray())
            {
                if (material.GetTexture("_Livery") == old)
                {
                    material.SetTexture("_Livery", all[0].Texture);
                    material.SetFloat("_Glossiness", 0f);
                }
                material.SetTexture("_Basecolor", all[0].Texture);
                material.SetTexture("_Normal", all[1].Texture);
                material.SetTexture("_Metallic", all[2].Texture);
            }
            undressed.Clear();
            foreach (LiveryData livery in unpainted.Where(l => l != null)) Repaint(livery);
            unpainted.Clear();
            return false;
        }
        catch (Exception problem)
        {
            Stop(problem);
            return false;
        }
    }

    private static void Stop(Exception problem)
    {
        stopped = true;
        Plugin.Report("skin", problem);
    }
}
