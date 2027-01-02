using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The dark grey paint of the AC-48, the housings of its guns, the plates over its windows, its cameras, aerial and flare boxes. Our plugin Plane
/// Variants makes the aircraft from our UC-48, and its guns too. Plane Variants holds the left door open for the big one. The UC-48 has one paint, which is part of its skin and no livery, so here the skin is exchanged.
/// </summary>
internal sealed class GunshipLook : Look
{
    private const string Key = "MY_AC48", Skin = "UC-48 skin", OurSkin = "Looks AC-48 skin", Paint = "night.bin", Shapes = "ac48.bin", Picture = "sheet.bin", Bumps = "bumps.bin";

    private static readonly string[] slots = { "_Basecolor", "_BasecolorDmg", "_Livery" };

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["grey"] = (new Color(.23f, .245f, .26f), .3f), ["port"] = (new Color(.05f, .05f, .055f), .2f),
        ["black"] = (new Color(.10f, .105f, .11f), .35f), ["glass"] = (new Color(.03f, .05f, .07f), .9f),
        ["steel"] = (new Color(.20f, .205f, .21f), .4f),
    };

    private static GunshipLook look;
    private readonly Part paint, fittings;
    private readonly List<Aircraft> waiting = new List<Aircraft>();
    private Material skin;
    private Extras shapes;
    private bool said;

    internal GunshipLook()
    {
        paint = new Part(this, "paint");
        fittings = new Part(this, "shapes");
    }

    internal override string Name => "AC-48";
    internal override string Folder => "ac48";
    internal override IEnumerable<string> Files => new[] { Paint, Shapes, Picture, Bumps };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "AC-48 Bustard", "A dark grey paint, armoured mounts for the three guns, plates over the windows, two cameras and flare boxes."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        shapes = new Extras(At(Shapes), Name, paints, Extras.On.Parts, new ShapeSheet(Name, At(Picture), At(Bumps), .1f, .3f, fittings.Stop));
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(GunshipLook), nameof(AfterAwake)));
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : shapes.Steps();

    private static void AfterAwake(Aircraft __instance)
    {
        if (__instance.definition == null || __instance.definition.jsonKey != Key) return;
        look.paint.Do(() => look.Repaint(__instance));
        look.fittings.Do(() => look.Attach(__instance));
    }

    /// <summary>The UC-48's paint stays on until the picture is there, which takes a moment for the first one only.</summary>
    private void Repaint(Aircraft aircraft)
    {
        foreach (Renderer one in aircraft.GetComponentsInChildren<Renderer>(true))
        {
            if (one.sharedMaterial == null || one.sharedMaterial.name != Skin) continue;
            if (skin == null) skin = new Material(one.sharedMaterial) { name = OurSkin };
            one.sharedMaterial = skin;
        }
        if (skin == null) throw new InvalidOperationException($"nothing wears the {Skin}");
        string file = At(Paint);
        if (Pictures.Get(file) is Texture2D ready && ready != null)
        {
            Put(skin, ready);
            return;
        }
        waiting.Add(aircraft);
        Pictures.Want(this, new[] { new Pictures.Source(file, linear: false) }, Painted, paint.Stop);
    }

    private void Painted()
    {
        Texture2D picture = Pictures.Get(At(Paint));
        Put(skin, picture);
        // The game gives a part that has been hit a skin of its own.
        foreach (Renderer one in waiting.Where(aircraft => aircraft != null).SelectMany(aircraft => aircraft.GetComponentsInChildren<Renderer>(true)))
            if (one.sharedMaterial != null && one.sharedMaterial != skin && one.sharedMaterial.name.StartsWith(OurSkin, StringComparison.Ordinal)) Put(one.sharedMaterial, picture);
        waiting.Clear();
        Say("paint: on");
    }

    private static void Put(Material material, Texture2D picture)
    {
        foreach (string slot in slots) material.SetTexture(slot, picture);
    }

    private void Attach(Aircraft aircraft)
    {
        var shown = new List<Renderer>();
        Renderer[] all = aircraft.GetComponentsInChildren<Renderer>(true);
        Renderer hull = all.FirstOrDefault(one => one.sharedMaterial != null && (one.sharedMaterial == skin || one.sharedMaterial.name == Skin));
        string missing = hull == null ? "the hull" : shapes.Attach(aircraft, hull, shown);
        if (!said) Say(missing != null ? $"shapes: {missing} is missing, so it looks like a UC-48 with guns" : $"shapes: {shown.Count} on top of the UC-48's");
        said = true;
    }
}
