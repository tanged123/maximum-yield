using System;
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

    /// <summary>The Centurion picture that goes with one of the Praetor's liveries, or null for another aircraft's.</summary>
    internal static string Borrowed(Look look, string livery) =>
        look == Look.Praetor ? Look.Centurion.Liveries["centurion_" + livery.Substring(Prefix.Length)] : null;

    internal static void Change(Aircraft aircraft, string livery, Texture praetor, Texture centurion)
    {
        Material[] entries = aircraft == null ? null : Entries(aircraft);
        if (entries == null) return;
        string wanted = Pair + livery.Substring(Prefix.Length);
        foreach (Material entry in entries)
        {
            if (entry == null || !entry.name.StartsWith(wanted, StringComparison.Ordinal)) continue;
            entry.SetTexture("_Basecolor", praetor);
            entry.SetTexture("_Livery", centurion);
        }
    }

    private static Material[] Entries(Aircraft aircraft)
    {
        Transform node = aircraft.transform.Find(Node);
        return node != null && node.TryGetComponent(out Renderer list) ? list.sharedMaterials : null;
    }
}
