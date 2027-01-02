using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The Su-57M and the B-1R, which our plugin Plane Variants makes from two of Macmillan's aircraft: flat nozzles in place of the round ones, and
/// a dark paint. His mods paint their aircraft themselves, so ours goes on right after his, on the same surfaces.
/// </summary>
internal sealed class FlatNozzleLook : Look
{
    internal const string FelonId = "local.su57.felon";
    private const string Paint = "dark.bin", HitPoints = "_HitPoints";

    /// <summary>By the aircraft's key.</summary>
    private static readonly Dictionary<string, FlatNozzleLook> all = new Dictionary<string, FlatNozzleLook>();

    private readonly string key, shop;
    private readonly Dictionary<string, (Color Colour, float Smooth)> metals;

    /// <summary>The sheets that go with the paint, if they aren't the ones that the mod has on.</summary>
    private readonly string relief, gloss;
    private readonly Part paint, nozzles;

    private FieldInfo owner, surfaces;
    private Extras shapes;
    private Material coat;
    private bool said;

    private FlatNozzleLook(string name, string folder, string mod, string key, string shop, string about, Dictionary<string, (Color Colour, float Smooth)> metals, string relief = null, string gloss = null)
    {
        Name = name;
        Folder = folder;
        Mod = mod;
        this.key = key;
        this.shop = shop;
        this.metals = metals;
        this.relief = relief;
        this.gloss = gloss;
        Switches = new[] { new Switch(Switch.Aircraft, name, about) };
        paint = new Part(this, "paint");
        nozzles = new Part(this, "nozzles");
    }

    internal static FlatNozzleLook Felon() => new FlatNozzleLook("Su-57M Felon", "su57m", FelonId, "MY_Su57M", "Su57.Su57Liveries", "Flat nozzles with toothed edges, and a dark grey paint.",
        new Dictionary<string, (Color, float)>
        {
            ["hot"] = (new Color(.20f, .19f, .18f), .35f), ["inside"] = (new Color(.07f, .065f, .06f), .2f), ["tooth"] = (new Color(.25f, .25f, .25f), .35f), ["side"] = (new Color(.20f, .22f, .24f), .35f),
        });

    internal static FlatNozzleLook Lancer() => new FlatNozzleLook("B-1R Lancer", "b1r", Jets.JetLook.LancerId, "MY_B1R", "B1B.B1BLiveries", "Flat nozzles, and a dark grey paint.",
        new Dictionary<string, (Color, float)>
        {
            ["hot"] = (new Color(.27f, .255f, .24f), .35f), ["inside"] = (new Color(.06f, .055f, .05f), .2f), ["seal"] = (new Color(.13f, .125f, .12f), .3f),
        }, "../b1b/b1b_relief.bin", "../b1b/b1b_gloss.bin");

    internal override string Name { get; }
    internal override string Folder { get; }
    internal override string Mod { get; }
    internal override IReadOnlyList<Switch> Switches { get; }

    private string Shapes => Folder + ".bin";

    internal override IEnumerable<string> Files => new[] { Paint, Shapes, relief, gloss }.Where(file => file != null);

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Type liveries = Find.Type(mod, shop);
        owner = Find.Field(liveries, "aircraft");
        surfaces = Find.Field(liveries, "paintedSurfaces");
        shapes = new Extras(At(Shapes), Name, metals, Extras.On.Shapes);
        harmony.Patch(Find.Method(liveries, "Apply", new[] { typeof(int) }), postfix: Find.Own(typeof(FlatNozzleLook), nameof(AfterApply)));
        if (all.Count == 0) Plugin.Shared.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), postfix: Find.Own(typeof(FlatNozzleLook), nameof(AfterAwake)));
        all.Add(key, this);
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(key) == null ? base.Steps() : shapes.Steps();

    private static FlatNozzleLook Of(Aircraft aircraft) => aircraft != null && aircraft.definition != null && all.TryGetValue(aircraft.definition.jsonKey, out FlatNozzleLook look) ? look : null;

    private static void AfterAwake(Aircraft __instance)
    {
        FlatNozzleLook look = Of(__instance);
        look?.nozzles.Do(() => look.Attach(__instance));
    }

    private void Attach(Aircraft aircraft)
    {
        Renderer[] round = aircraft.GetComponentsInChildren<Renderer>(true).Where(one => one.name.StartsWith("nozzle_", StringComparison.Ordinal)).ToArray();
        string missing = round.Length == 0 ? "the nozzles" : shapes.Attach(aircraft, round[0], new List<Renderer>());
        if (missing == null)
            foreach (Renderer one in round) one.forceRenderingOff = true; // the game switches them on and off itself
        if (!said) Say(missing != null ? $"nozzles: {missing} is missing, so the round ones stay" : $"nozzles: {round.Length} flat ones");
        said = true;
    }

    /// <summary>His paint is on. It is the same component on his own aircraft, which keep theirs.</summary>
    private static void AfterApply(Component __instance)
    {
        foreach (FlatNozzleLook look in all.Values)
        {
            if (look.owner.DeclaringType != __instance.GetType() || Of((Aircraft)look.owner.GetValue(__instance)) != look) continue;
            look.paint.Do(() => look.Repaint(__instance));
            return;
        }
    }

    private void Repaint(Component wearer)
    {
        var needed = new List<Pictures.Source> { new Pictures.Source(At(Paint), linear: false) };
        if (relief != null) needed.Add(new Pictures.Source(At(relief), linear: true));
        if (gloss != null) needed.Add(new Pictures.Source(At(gloss), linear: true));
        Pictures.Want(wearer, needed.ToArray(), () =>
        {
            if (wearer == null || surfaces.GetValue(wearer) is not Renderer[] painted) return;
            foreach (Renderer surface in painted)
                if (surface != null && surface.sharedMaterial != null) Wear(surface);
        }, paint.Stop);
    }

    private void Wear(Renderer surface)
    {
        Material his = surface.sharedMaterial;
        if (coat == null)
        {
            coat = new Material(his) { name = "Looks " + Name };
            Set(At(Paint), "_Basecolor", "_Livery", "_BaseMap");
            if (relief != null) Set(At(relief), "_Normal", "_BumpMap");
            if (gloss != null) Set(At(gloss), "_Metallic", "_MetallicGlossMap");
            if (coat.HasProperty(HitPoints)) coat.SetFloat(HitPoints, 100f);
            Say("paint: on");
        }
        // A part that was hit shows it by a number in a material of its own.
        float left = his.HasProperty(HitPoints) ? his.GetFloat(HitPoints) : 100f;
        surface.sharedMaterial = coat;
        if (left < 99.9f && coat.HasProperty(HitPoints)) surface.material.SetFloat(HitPoints, left);
    }

    private void Set(string file, params string[] names)
    {
        Texture2D picture = Pictures.Get(file);
        foreach (string name in names)
            if (coat.HasTexture(name)) coat.SetTexture(name, picture);
    }
}
