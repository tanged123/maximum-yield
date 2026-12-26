using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace BomberLooks;

/// <summary>
/// Puts our pictures in place of the mods' liveries, and our relief and gloss under them. A livery is unpacked when an
/// aircraft first wears it, in the background: until then, a fraction of a second, the mod's own shows.
/// </summary>
internal static class Paint
{
    private static readonly HashSet<string> reported = new HashSet<string>();
    private static bool stopped;

    /// <summary>
    /// The game has loaded a livery and is about to put it on every part, and on weapons in the aircraft's colours. The same
    /// asset is used again for parts it paints later, so the picture is changed in the asset. It may be unloaded and loaded
    /// again with the mod's picture, so this looks every time.
    /// </summary>
    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery")]
    [HarmonyPrefix]
    private static void Before(LiveryBehaviour __instance, Aircraft ___aircraft, LiveryData livery)
    {
        if (stopped || livery == null) return;
        try
        {
            string name = livery.name;
            Look look = Look.Wearing(name);
            if (look == null) return;
            string borrowed = Pairs.Borrowed(look, name);
            bool ready = Pictures.Ready(look.Liveries[name], linear: false) & Pictures.Ready(look.Relief, linear: true) & Pictures.Ready(look.Gloss, linear: true);
            if (borrowed != null) ready &= Pictures.Ready(borrowed, linear: false);
            if (ready)
            {
                livery.Texture = Pictures.Get(look.Liveries[name]);
                if (borrowed != null) Pairs.Change(___aircraft, name, livery.Texture, Pictures.Get(borrowed));
            }
            else
            {
                Pictures.Then(__instance, () =>
                {
                    if (!stopped && __instance != null && livery != null) SetLivery(__instance, livery);
                });
            }
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery")]
    [HarmonyPostfix]
    private static void After(Aircraft ___aircraft, LiveryData livery)
    {
        if (stopped || livery == null || ___aircraft == null) return;
        try
        {
            string name = livery.name;
            Look look = Look.Wearing(name);
            if (look != null && livery.Texture != null && livery.Texture == Pictures.Get(look.Liveries[name]))
                Dress(___aircraft, look);
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    /// <summary>The relief and gloss belong to the new paint. In flight the game detaches parts, so its own list is searched too.</summary>
    private static void Dress(Aircraft aircraft, Look look)
    {
        Texture2D relief = Pictures.Get(look.Relief), gloss = Pictures.Get(look.Gloss);
        int surfaces = 0;
        foreach (Renderer renderer in Renderers(aircraft))
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || !material.name.StartsWith(look.Skin, StringComparison.Ordinal)) continue;
                material.SetTexture("_Normal", relief);
                material.SetTexture("_Metallic", gloss);
                surfaces++;
            }
        if (reported.Add(look.Key)) Plugin.Log.LogInfo($"{look.Files} paint: on {surfaces} surfaces");
    }

    private static IEnumerable<Renderer> Renderers(Aircraft aircraft)
    {
        IEnumerable<Renderer> all = aircraft.GetComponentsInChildren<Renderer>(true);
        if (aircraft.partLookup != null) all = all.Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Renderer>(true)));
        return all.Distinct();
    }

    private static void Stop(Exception problem)
    {
        stopped = true;
        Plugin.Report("Paint", problem);
    }

    private static readonly Action<LiveryBehaviour, LiveryData> SetLivery =
        AccessTools.MethodDelegate<Action<LiveryBehaviour, LiveryData>>(AccessTools.DeclaredMethod(typeof(LiveryBehaviour), "SetLivery"));
}
