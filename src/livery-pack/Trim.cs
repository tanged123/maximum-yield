using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LiveryPack;

/// <summary>
/// Gives parts of an aircraft that have a grey picture of their own, such as the AC-75's engines and the KC-75's refuelling pods,
/// the main colour of the livery. Without it they stay light grey under a black one. Weapons keep their paint.
/// </summary>
internal static class Trim
{
    private const string Tint = "_BaseColor";

    /// <summary>
    /// The start of a material's name, and how bright its picture is on average, from 0 to 1 in linear light. The tint has to make
    /// up for that.
    /// </summary>
    private static readonly Dictionary<string, float> greys = new Dictionary<string, float>
    {
        ["AC-75 engine panels"] = 0.67f, ["AC-75 service covers"] = 0.68f, ["AC-75 satin paint"] = 0.71f,
        ["C75V upper skin"] = 0.8f, ["C75V service panels"] = 0.8f,
    };

    /// <summary>Every aircraft that has such parts comes from one mod, and its names start like this.</summary>
    private static readonly string[] family = { "JP_AC75", "JP_KC75", "JP_C75", "JP_B75" };

    /// <summary>The main colour of each aircraft's livery.</summary>
    private static readonly ConditionalWeakTable<Aircraft, object> worn = new ConditionalWeakTable<Aircraft, object>();
    private static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

    internal static void Match(Aircraft aircraft, LiveryData livery)
    {
        string kind = aircraft != null && aircraft.definition != null ? aircraft.definition.jsonKey : null;
        if (kind == null || !family.Any(name => kind.StartsWith(name, StringComparison.Ordinal))) return;
        if (livery == null || livery.Colors == null || livery.Colors.Length == 0) return;
        Paint(aircraft, livery.Colors[0].Color);
    }

    /// <summary>The game makes everything on the pylons anew when the loadout changes.</summary>
    internal static void Refitted(Aircraft aircraft)
    {
        if (aircraft != null && worn.TryGetValue(aircraft, out object main)) Paint(aircraft, (Color)main);
    }

    private static void Paint(Aircraft aircraft, Color colour)
    {
        worn.Remove(aircraft);
        worn.Add(aircraft, colour);
        Color main = colour.linear;
        foreach (Renderer surface in Everything(aircraft))
        {
            Material[] materials = surface.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                if (materials[slot] == null || !Grey(materials[slot].name, out float brightness)) continue;
                surface.GetPropertyBlock(block, slot);
                block.SetColor(Tint, new Color(main.r / brightness, main.g / brightness, main.b / brightness).gamma);
                surface.SetPropertyBlock(block, slot);
            }
        }
    }

    internal static bool Grey(string material, out float brightness)
    {
        foreach (KeyValuePair<string, float> grey in greys)
            if (material.StartsWith(grey.Key, StringComparison.Ordinal))
            {
                brightness = grey.Value;
                return true;
            }
        brightness = 0f;
        return false;
    }

    /// <summary>Of the aircraft and of its parts, which the game takes out of it when they are close to the camera.</summary>
    private static IEnumerable<Renderer> Everything(Aircraft aircraft) => aircraft.GetComponentsInChildren<Renderer>(true)
        .Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Renderer>(true))).Distinct();
}
