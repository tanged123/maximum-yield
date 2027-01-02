using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Looks.P220;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// What sets the P-220M apart from the P-220 Primrose, which our plugin Plane Variants makes it from: a sea radar and a camera under the belly,
/// tubes for sonobuoys, a boom on the tail, feelers and a naval paint. The Primrose's finer shapes, relief and gloss are on it too.
/// </summary>
internal sealed class SubHunterLook : Look
{
    private const string Key = PrimroseLook.Key + "M", Shared = "P220_livery_plink", Paint = "naval.bin", Shapes = "p220m.bin";

    /// <summary>The Primrose's sheets, which lie in its own folder.</summary>
    private const string Relief = "../p220/relief.bin", Gloss = "../p220/gloss.bin";

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)>
    {
        ["dark"] = (new Color(.17f, .19f, .205f), .4f), ["black"] = (new Color(.04f, .045f, .05f), .8f)
    };

    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");

    private static SubHunterLook look;
    private readonly Part part;
    private Extras shapes;
    private bool said;

    internal SubHunterLook() => part = new Part(this, "shapes");

    internal override string Name => "P-220M";
    internal override string Folder => "p220m";
    internal override IEnumerable<string> Files => new[] { Paint, Shapes, Relief, Gloss };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "P-220M Petunia", "A naval grey paint, a sea radar, a camera and sonobuoy tubes under the belly, and a submarine detector on the tail."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        shapes = new Extras(At(Shapes), Name, paints);
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(SubHunterLook), nameof(AfterAwake)));
        new LiveryPaint(this, IsSkin, new Dictionary<string, string> { [OwnPaint.Install(Key, Shared)] = Paint }, Relief, Gloss).Install();
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : shapes.Steps();

    private static bool IsSkin(string material) => material.StartsWith("P220_skin", StringComparison.Ordinal);

    private static void AfterAwake(Aircraft __instance)
    {
        if (__instance.definition != null && __instance.definition.jsonKey == Key) look.part.Do(() => look.Attach(__instance));
    }

    private void Attach(Aircraft aircraft)
    {
        MeshRenderer hull = aircraft.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(renderer => renderer.sharedMaterials.Length == 1 && renderer.sharedMaterial != null && IsSkin(renderer.sharedMaterial.name));
        var shown = new List<Renderer>();
        string missing = hull == null ? "the hull" : shapes.Attach(aircraft, hull, shown);
        // What wears the skin goes on the game's list for its part, so that liveries and damage show on it.
        foreach (Renderer piece in shown.Where(one => one.name.StartsWith(Extras.Livery, StringComparison.Ordinal))) Enlist(piece);
        if (!said) Say(missing != null ? $"shapes: {missing} is missing, so it looks like a P-220" : $"shapes: {shown.Count} on top of the P-220's");
        said = true;
    }

    private static void Enlist(Renderer piece)
    {
        var owner = piece.GetComponentInParent<AeroPart>(true);
        if (owner == null) return;
        DamageMaterial list = damage(owner) ??= new DamageMaterial();
        // The game enters a part's own surface only if the list is still empty when the part wakes up.
        if (list.renderers.Count == 0 && owner.TryGetComponent(out Renderer own)) list.renderers.Add(own);
        list.renderers.Add(piece);
    }
}
