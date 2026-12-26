using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BomberLooks;

/// <summary>
/// The Praetor's nozzles, main gear legs and flap fairings are the Centurion's parts and wear the Centurion's paint sheet. The
/// mod keeps a list of materials that names the Centurion livery for each Praetor livery, and finds the entry by the Praetor's
/// picture. With our picture on the Praetor it would find nothing and paint those parts grey, so the entry has to change too.
/// </summary>
internal static class Pairs
{
    private const string Node = "livery_pairs", Prefix = "Praetor_", Pair = "Praetor_pair_";
    private static readonly Dictionary<string, Material> added = new Dictionary<string, Material>();

    /// <summary>The Centurion picture that goes with one of the Praetor's liveries, or null for another aircraft's.</summary>
    internal static string Borrowed(Look look, string livery) =>
        look == Look.Praetor ? look.Liveries[livery].Replace(look.Files, Look.Centurion.Files) : null;

    internal static void Change(Aircraft aircraft, string livery, Texture praetor, Texture centurion)
    {
        Material[] entries = Entries(aircraft);
        if (entries == null) return;
        string wanted = Pair + (livery.StartsWith(Prefix, StringComparison.Ordinal) ? livery.Substring(Prefix.Length) : livery);
        Material[] known = entries.Where(entry => entry != null && entry.name.StartsWith(wanted, StringComparison.Ordinal)).ToArray();
        // The mod has no entry for the liveries from Livery Pack.
        if (known.Length == 0) known = new[] { Add(aircraft, entries, wanted) };
        foreach (Material entry in known) Fill(entry, praetor, centurion);
    }

    /// <summary>The list belongs to this one aircraft, the new entry to all that wear the livery.</summary>
    private static Material Add(Aircraft aircraft, Material[] entries, string name)
    {
        if (!added.TryGetValue(name, out Material entry) || entry == null) added[name] = entry = new Material(entries[0]) { name = name };
        List(aircraft).sharedMaterials = entries.Append(entry).ToArray();
        return entry;
    }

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
}
