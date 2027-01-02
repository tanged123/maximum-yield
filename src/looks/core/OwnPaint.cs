using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Looks;

/// <summary>
/// A paint of its own for an aircraft that our plugin Plane Variants makes from another. Its only built-in livery points to the original's
/// asset, which both would share, so here it gets a copy of that asset, which <see cref="LiveryPaint"/> then gives our picture.
/// </summary>
internal static class OwnPaint
{
    private sealed class Coat
    {
        internal string Shared, Name;
        internal LiveryData Livery;
    }

    private static readonly Dictionary<string, Coat> all = new Dictionary<string, Coat>();

    /// <param name="key">The variant's key in the game's encyclopedia.</param>
    /// <param name="shared">The original's asset that it lists.</param>
    /// <returns>The name that the copy has.</returns>
    internal static string Install(string key, string shared)
    {
        if (all.Count == 0)
        {
            // Before LiveryPaint, which looks at the asset's name.
            HarmonyMethod before = Find.Own(typeof(OwnPaint), nameof(Before));
            before.priority = Priority.First;
            Plugin.Shared.Patch(Find.Method(typeof(LiveryBehaviour), "SetLivery"), prefix: before);
        }
        var coat = new Coat { Shared = shared, Name = "Looks " + key };
        all.Add(key, coat);
        return coat.Name;
    }

    private static void Before(Aircraft ___aircraft, ref LiveryData livery)
    {
        if (livery == null || ___aircraft == null || ___aircraft.definition == null || !all.TryGetValue(___aircraft.definition.jsonKey, out Coat coat) || livery.name != coat.Shared) return;
        if (coat.Livery == null)
        {
            coat.Livery = ScriptableObject.CreateInstance<LiveryData>();
            coat.Livery.name = coat.Name;
            (coat.Livery.Texture, coat.Livery.Glossiness, coat.Livery.Colors) = (livery.Texture, livery.Glossiness, livery.Colors);
        }
        livery = coat.Livery;
    }
}
