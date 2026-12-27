using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace UndertowModels;

/// <summary>
/// Undertow builds the inside of its two aircraft in flight: it reads the shapes and paint when the first one appears, about 190 ms, and
/// then searches every new aircraft up to eight times for the parts to replace. The reading now happens while the mission loads, and
/// an aircraft is searched only once its cockpit is looked at, so those flown by the computer cost nothing.
/// </summary>
internal static class Cockpits
{
    private static readonly string[] Ids = { "ut_angler_cockpit", "ut_skua_cockpit" };
    private const float Wait = .5f;     // as long as Undertow waits between two searches

    private static readonly Dictionary<string, object> prepared = new Dictionary<string, object>();
    private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> cockpitRenderers = AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
    private static Type skinType, modelType;
    private static MethodInfo load, look;
    private static FieldInfo id, assets, models, aircraftOf, nextLook, searching, skinRoot, broken;

    internal static void Install(Harmony harmony, Assembly undertow)
    {
        skinType = Patching.Type(undertow, "Undertow.Content.CockpitInteriorSkin");
        modelType = Patching.Type(undertow, "Undertow.Content.CockpitInteriorSkin+CockpitModel");
        load = Patching.Method(skinType, "LoadModel");
        look = Patching.Method(skinType, "Look");
        id = Patching.Field(modelType, "Id");
        assets = Patching.Field(modelType, "Assets");
        models = Patching.Field(skinType, "models");
        aircraftOf = Patching.Field(skinType, "aircraft");
        nextLook = Patching.Field(skinType, "nextLook");
        searching = Patching.Field(skinType, "searching");
        skinRoot = Patching.Field(skinType, "skinRoot");
        broken = Patching.Field(skinType, "broken");

        harmony.Patch(load, prefix: Patching.Own(typeof(Cockpits), nameof(HandOver)));
        harmony.Patch(look, prefix: Patching.Own(typeof(Cockpits), nameof(OnlyWhenSeen)));
        // Before Undertow's own postfix, which shows the new cockpit if it is there by then.
        HarmonyMethod entered = Patching.Own(typeof(Cockpits), nameof(Entered));
        entered.priority = Priority.First;
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Aircraft), nameof(Aircraft.SetCockpitRenderers)), postfix: entered);
        MissionLoading.Prepare(harmony, Steps(),
            line => Plugin.Log.LogInfo("Undertow's cockpits " + line),
            problem => Plugin.Log.LogWarning($"Undertow's cockpits couldn't be prepared, the first one takes longer: {problem}"));
    }

    /// <summary>Reads each cockpit with Undertow's own code. Its material needs an aircraft, so Undertow still makes that itself.</summary>
    internal static IEnumerable<bool> Steps()
    {
        foreach (string cockpit in Ids)
        {
            if (((IDictionary)models.GetValue(null)).Contains(cockpit)) continue;
            object model = Activator.CreateInstance(modelType, true);
            id.SetValue(model, cockpit);
            try
            {
                load.Invoke(null, new[] { model });
            }
            catch
            {
                foreach (UnityEngine.Object made in (IEnumerable)assets.GetValue(model)) UnityEngine.Object.Destroy(made);
                throw;
            }
            prepared[cockpit] = model;
            yield return true;
        }
    }

    /// <summary>Gives Undertow's new, empty model everything that the prepared one holds.</summary>
    private static bool HandOver(object model)
    {
        var cockpit = (string)id.GetValue(model);
        if (cockpit == null || !prepared.TryGetValue(cockpit, out object ready)) return true;
        prepared.Remove(cockpit);
        foreach (FieldInfo field in modelType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            field.SetValue(model, field.GetValue(ready));
        return false;
    }

    /// <summary>Puts the search off while nobody sits in this aircraft.</summary>
    private static bool OnlyWhenSeen(object __instance)
    {
        var aircraft = (Aircraft)aircraftOf.GetValue(__instance);
        if (Seen(cockpitRenderers(aircraft))) return true;
        nextLook.SetValue(__instance, Time.time + Wait);
        return false;
    }

    /// <summary>The game switches all of a cockpit's parts together, so the first one tells. Without any, Undertow searches as before.</summary>
    private static bool Seen(Renderer[] parts)
    {
        if (parts == null) return true;
        foreach (Renderer part in parts)
            if (part) return part.enabled;
        return true;
    }

    /// <summary>Builds the new cockpit in the frame in which the view changes to it, so the old one never shows.</summary>
    private static void Entered(Aircraft __instance, bool enabled)
    {
        if (!enabled) return;
        Component skin = __instance.GetComponent(skinType);
        if (!skin || (bool)broken.GetValue(skin) || !(bool)searching.GetValue(skin) || (GameObject)skinRoot.GetValue(skin)) return;
        try
        {
            look.Invoke(skin, null);
        }
        catch (Exception problem)
        {
            Plugin.Once("Undertow's cockpit wasn't ready when the view changed, it follows a moment later: " + (problem.InnerException ?? problem));
        }
    }
}
