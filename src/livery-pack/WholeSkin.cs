using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace LiveryPack;

/// <summary>
/// Makes a livery cover a modded aircraft and nothing else. The game paints only the surfaces that each part lists. Some mods
/// forgot a few, such as the whole middle of the J-36, which then keep the standard paint under every livery. The J-20A's lists
/// its nozzles, which have a picture of their own, and there the livery lands in the wrong places.
/// </summary>
internal sealed class WholeSkin : MonoBehaviour
{
    private const string Livery = "_Livery", Colour = "_Basecolor", Gloss = "_Glossiness";
    private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage = AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");

    /// <summary>
    /// Aircraft that list surfaces with a picture of their own. This can't be told from the pictures: a jet with a sheet for the
    /// body and one for the wings, such as the KRB-67A, looks just the same, and its body has to wear the livery.
    /// </summary>
    private static readonly HashSet<string> listsTooMany = new HashSet<string> { "J20_NativeMinimum", "MY_J20S" };

    /// <summary>Kinds of aircraft whose lists are right, or that paint themselves.</summary>
    private static readonly HashSet<AircraftDefinition> right = new HashSet<AircraftDefinition>();
    private static readonly HashSet<AircraftDefinition> reported = new HashSet<AircraftDefinition>();

    /// <summary>Surfaces of the skin that no part lists.</summary>
    private Renderer[] forgotten;
    /// <summary>Listed surfaces that the livery wasn't drawn for, with the picture and gloss they came with.</summary>
    private (Renderer Surface, Texture Picture, float Gloss)[] apart;
    /// <summary>A listed surface of the skin. It tells what the aircraft really wears.</summary>
    private Renderer guide;
    private readonly Dictionary<Renderer, Material> made = new Dictionary<Renderer, Material>();

    /// <summary>Has to look before the game paints, because afterwards every listed surface shows the livery.</summary>
    internal static void Before(Aircraft aircraft)
    {
        AircraftDefinition kind = aircraft != null ? aircraft.definition : null;
        if (kind == null || right.Contains(kind) || aircraft.GetComponent<WholeSkin>() != null) return;
        if (UnitTables.VanillaAircraft.Contains(kind.jsonKey ?? "") || Coating.For(kind.jsonKey) != null)
        {
            right.Add(kind);
            return;
        }

        UnitPart[] parts = aircraft.partLookup.Where(part => part != null).ToArray();
        Renderer[] listed = parts.SelectMany(part => Damage(part)?.renderers ?? new List<Renderer>()).Where(surface => surface != null).Distinct().ToArray();
        Texture sheet = listed.Select(surface => Picture(surface, Livery)).Where(picture => picture != null)
            .GroupBy(picture => picture).OrderByDescending(same => same.Count()).FirstOrDefault()?.Key;
        // Some mods put their skin on only later, so there may be more to see next time.
        if (sheet == null) return;
        // The game takes parts out of the aircraft when they are close to the camera, so each is searched too.
        Renderer[] forgotten = aircraft.GetComponentsInChildren<Renderer>(true)
            .Concat(parts.SelectMany(part => part.GetComponentsInChildren<Renderer>(true))).Distinct().Except(listed)
            .Where(surface => Picture(surface, Livery) == sheet).ToArray();
        // Only one whose livery is its own basic picture was unwrapped for that. Any other may just wear another paint.
        Renderer[] apart = !listsTooMany.Contains(kind.jsonKey) ? new Renderer[0] : listed.Where(surface => Picture(surface, Livery) is Texture own && own != null && own != sheet && own == Picture(surface, Colour)).ToArray();
        if (forgotten.Length == 0 && apart.Length == 0)
        {
            right.Add(kind);
            return;
        }

        WholeSkin skin = aircraft.gameObject.AddComponent<WholeSkin>();
        skin.forgotten = forgotten;
        skin.guide = listed.First(surface => Picture(surface, Livery) == sheet);
        skin.apart = apart.Select(surface => (surface, Picture(surface, Livery), surface.sharedMaterial.HasProperty(Gloss) ? surface.sharedMaterial.GetFloat(Gloss) : 0f)).ToArray();
        if (reported.Add(kind))
            Plugin.Log.LogInfo($"{kind.unitName}: liveries now cover {forgotten.Length} surfaces that its mod left out, and spare {apart.Length} that have a picture of their own.");
    }

    internal static void After(Aircraft aircraft, LiveryData livery)
    {
        WholeSkin skin = aircraft != null ? aircraft.GetComponent<WholeSkin>() : null;
        if (skin == null || livery == null) return;
        // An ace in paint of its own: NO Aces High has already put that on every surface.
        if (skin.guide != null && Picture(skin.guide, Livery) != livery.Texture) return;
        foreach (Renderer surface in skin.forgotten)
            if (surface != null) skin.made[surface] = Paint(surface, livery.Texture, livery.Glossiness);
        foreach ((Renderer surface, Texture picture, float gloss) in skin.apart)
            if (surface != null) Paint(surface, picture, gloss);
    }

    /// <summary>The game paints a surface's first material only, and so does this.</summary>
    private static Material Paint(Renderer surface, Texture picture, float gloss)
    {
        Material material = surface.material;
        material.SetTexture(Livery, picture);
        material.SetFloat(Gloss, gloss);
        return material;
    }

    private static Texture Picture(Renderer surface, string slot)
    {
        Material material = surface.sharedMaterial;
        return material != null && material.HasProperty(slot) ? material.GetTexture(slot) : null;
    }

    /// <summary>Wreckage that has come off outlives the aircraft and keeps its paint.</summary>
    private void OnDestroy()
    {
        foreach (KeyValuePair<Renderer, Material> one in made)
            if (one.Value != null && (one.Key == null || one.Key.transform.IsChildOf(transform))) Destroy(one.Value);
    }
}
