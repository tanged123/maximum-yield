using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Looks.Bombers;

/// <summary>
/// The Praetor's nozzles, main gear legs and flap fairings are the Centurion's parts and wear the Centurion's paint sheet. The
/// mod keeps a list of materials that names the Centurion livery for each Praetor livery, and finds the entry by the Praetor's
/// picture. With our picture on the Praetor it would find nothing and paint those parts grey, so the entry has to change too.
/// </summary>
internal sealed class Borrowed : LiveryPaint
{
    private const string Node = "livery_pairs", Prefix = "Praetor_", Pair = "Praetor_pair_", Skin = "Praetor_skin";
    private static readonly Dictionary<string, Material> added = new Dictionary<string, Material>();
    private readonly Func<string, string> lenders;

    /// <param name="lenders">The path of the Centurion picture that goes with one of the Praetor's liveries.</param>
    internal Borrowed(Look look, Func<string, bool> isSkin, Dictionary<string, string> liveries, string relief, string gloss, Func<string, string> lenders)
        : base(look, isSkin, liveries, relief, gloss) => this.lenders = lenders;

    protected override IEnumerable<string> AlsoNeeded(string livery) => new[] { lenders(livery) };

    protected override void Wearing(Aircraft aircraft, string livery, Texture2D picture)
    {
        Material[] entries = Entries(aircraft);
        if (entries == null) return;
        string wanted = Pair + (livery.StartsWith(Prefix, StringComparison.Ordinal) ? livery.Substring(Prefix.Length) : livery);
        Material[] known = entries.Where(entry => entry != null && entry.name.StartsWith(wanted, StringComparison.Ordinal)).ToArray();
        // The mod has no entry for the liveries from Livery Pack.
        if (known.Length == 0) known = new[] { Add(aircraft, entries, wanted) };
        foreach (Material entry in known) Fill(entry, picture, Pictures.Get(lenders(livery)));
    }

    /// <summary>The list belongs to this one aircraft, the new entry to all that wear the livery.</summary>
    private static Material Add(Aircraft aircraft, Material[] entries, string name)
    {
        if (!added.TryGetValue(name, out Material entry) || entry == null) added[name] = entry = new Material(entries[0]) { name = name };
        List(aircraft).sharedMaterials = entries.Append(entry).ToArray();
        return entry;
    }

    /// <summary>The lists of aircraft that are still there keep their entries.</summary>
    internal static void LetGoOfPairs() => added.Clear();

    private static void Fill(Material entry, Texture praetor, Texture centurion)
    {
        entry.SetTexture("_Basecolor", praetor);
        entry.SetTexture("_Livery", centurion);
    }

    private static Material[] Entries(Aircraft aircraft)
    {
        Renderer list = List(aircraft);
        return list == null ? null : list.sharedMaterials;
    }

    private static Renderer List(Aircraft aircraft)
    {
        Transform node = aircraft == null ? null : aircraft.transform.Find(Node);
        return node != null && node.TryGetComponent(out Renderer list) ? list : null;
    }

    /// <summary>
    /// The Praetor's nose gear leg is the Centurion's, but wears the Praetor's hull paint, which puts random bits of panel
    /// on it. The wheel beside it has the right material.
    /// </summary>
    internal static void NoseLeg(Transform root)
    {
        const string gear = "fuselage_F/cockpit/gearhinge_F/gear_F/";
        Transform leg = root.Find(gear + "gear_F_mesh"), wheel = root.Find(gear + "gear_unsprung_F/wheel_F/wheel_F_mesh");
        if (leg == null || wheel == null || !leg.TryGetComponent(out Renderer wrong) || !wheel.TryGetComponent(out Renderer right)) return;
        Material[] materials = wrong.sharedMaterials;
        if (materials.Length == 0 || materials[0] == null || !materials[0].name.StartsWith(Skin, StringComparison.Ordinal)) return;
        materials[0] = right.sharedMaterial;
        wrong.sharedMaterials = materials;
    }
}
