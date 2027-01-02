using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace Looks;

/// <summary>
/// New liveries for an aircraft that wears the game's own kind of livery, and our relief and gloss under them. A livery is unpacked when
/// an aircraft first wears it: until then, a fraction of a second, the mod's own shows.
/// </summary>
internal class LiveryPaint
{
    /// <summary>By the name of the livery's asset.</summary>
    private static readonly Dictionary<string, LiveryPaint> all = new Dictionary<string, LiveryPaint>();

    /// <summary>The mods' own pictures in the assets that were changed since the encyclopedia was opened.</summary>
    private static readonly Dictionary<LiveryData, Texture2D> originals = new Dictionary<LiveryData, Texture2D>();

    private readonly Look look;
    private readonly Part part;
    private readonly Func<string, bool> isSkin;
    private readonly Dictionary<string, string> liveries;
    private readonly string relief, gloss;
    private bool reported;

    /// <param name="isSkin">Tells by a material's name whether it wears the livery.</param>
    /// <param name="liveries">The mod's livery assets, and the file of the picture that replaces each.</param>
    /// <param name="relief">Null, as for <paramref name="gloss"/>, if the mod's own fit the new paint.</param>
    internal LiveryPaint(Look look, Func<string, bool> isSkin, Dictionary<string, string> liveries, string relief, string gloss)
    {
        this.look = look;
        this.isSkin = isSkin;
        this.liveries = liveries;
        this.relief = relief == null ? null : look.At(relief);
        this.gloss = gloss == null ? null : look.At(gloss);
        part = new Part(look, "paint");
    }

    internal void Install()
    {
        if (all.Count == 0) Hook(Plugin.Shared);
        foreach (string livery in liveries.Keys) all.Add(livery, this);
    }

    private static void Hook(Harmony harmony) =>
        harmony.Patch(Find.Method(typeof(LiveryBehaviour), "SetLivery"), Find.Own(typeof(LiveryPaint), nameof(Before)), Find.Own(typeof(LiveryPaint), nameof(After)));

    /// <summary>What else has to be there before the aircraft can wear this livery.</summary>
    protected virtual IEnumerable<string> AlsoNeeded(string livery) => Enumerable.Empty<string>();

    /// <summary>Everything is there, and the aircraft is about to wear it.</summary>
    protected virtual void Wearing(Aircraft aircraft, string livery, Texture2D picture) { }

    private string PictureOf(string livery) => look.At(liveries[livery]);

    /// <summary>
    /// The game has loaded a livery and is about to put it on every part, and on weapons in the aircraft's colours. The same asset is used
    /// again for parts it paints later, so the picture is changed in the asset. It may be unloaded and loaded again with the mod's
    /// picture, so this looks every time.
    /// </summary>
    private static void Before(LiveryBehaviour __instance, Aircraft ___aircraft, LiveryData livery)
    {
        // Whatever this aircraft was still waiting for, it is now getting something else.
        Pictures.Forget(__instance);
        if (livery == null) return;
        string name = livery.name;
        if (all.TryGetValue(name, out LiveryPaint paint)) paint.part.Do(() => paint.Put(__instance, ___aircraft, livery, name));
    }

    private void Put(LiveryBehaviour wearer, Aircraft aircraft, LiveryData livery, string name)
    {
        string file = PictureOf(name);
        var needed = new List<Pictures.Source> { new Pictures.Source(file, linear: false) };
        if (relief != null) needed.Add(new Pictures.Source(relief, linear: true));
        if (gloss != null) needed.Add(new Pictures.Source(gloss, linear: true));
        needed.AddRange(AlsoNeeded(name).Select(path => new Pictures.Source(path, linear: false)));
        Pictures.AreLiveries(needed.Select(picture => picture.Path));
        bool now = true;
        Pictures.Want(wearer, needed.ToArray(), () =>
        {
            if (!now)
            {
                // The aircraft may be gone by now. Otherwise the game puts the livery on once more, which comes through here again.
                if (wearer != null && livery != null) SetLivery(wearer, livery);
                return;
            }
            Texture2D ours = Pictures.Get(file);
            if (EncyclopediaVisit.Inside && livery.Texture != ours) originals[livery] = livery.Texture;
            livery.Texture = ours;
            Wearing(aircraft, name, livery.Texture);
        }, part.Stop);
        now = false;
    }

    /// <summary>
    /// The player has left the encyclopedia, and its aircraft are gone. An asset that is still loaded gets the mod's picture back, or it
    /// would keep ours. The next aircraft to wear it goes through <see cref="Before"/> again.
    /// </summary>
    internal static void LetGo()
    {
        foreach (KeyValuePair<LiveryData, Texture2D> changed in originals)
            if (changed.Key != null) changed.Key.Texture = changed.Value;
        originals.Clear();
        Bombers.Borrowed.LetGoOfPairs();
    }

    private static void After(Aircraft ___aircraft, LiveryData livery)
    {
        if (livery == null || ___aircraft == null) return;
        string name = livery.name;
        if (all.TryGetValue(name, out LiveryPaint paint) && paint.relief != null && paint.gloss != null) paint.part.Do(() =>
        {
            Texture2D ours = Pictures.Get(paint.PictureOf(name));
            if (ours != null && livery.Texture == ours && Pictures.Get(paint.relief) != null && Pictures.Get(paint.gloss) != null) paint.Dress(___aircraft);
        });
    }

    /// <summary>The relief and gloss belong to the new paint.</summary>
    private void Dress(Aircraft aircraft)
    {
        Texture2D bumps = Pictures.Get(relief), shine = Pictures.Get(gloss);
        int surfaces = 0;
        foreach (Renderer renderer in Renderers(aircraft))
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || !isSkin(material.name)) continue;
                material.SetTexture("_Normal", bumps);
                material.SetTexture("_Metallic", shine);
                surfaces++;
            }
        if (!reported) look.Say($"paint: on {surfaces} surfaces");
        reported = true;
    }

    /// <summary>In flight the game detaches parts, so its own list is searched too.</summary>
    private static IEnumerable<Renderer> Renderers(Aircraft aircraft)
    {
        IEnumerable<Renderer> found = aircraft.GetComponentsInChildren<Renderer>(true);
        if (aircraft.partLookup != null) found = found.Concat(aircraft.partLookup.Where(one => one != null).SelectMany(one => one.GetComponentsInChildren<Renderer>(true)));
        return found.Distinct();
    }

    private static readonly Action<LiveryBehaviour, LiveryData> SetLivery =
        AccessTools.MethodDelegate<Action<LiveryBehaviour, LiveryData>>(AccessTools.DeclaredMethod(typeof(LiveryBehaviour), "SetLivery"));
}
