using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Kr44;

/// <summary>
/// Our colours for the mod's other two liveries. The mod asks for them when an aircraft first wears one, which can be in the middle
/// of a battle, and wants all five sheets at once. So it gets the colours of its first livery, which are there already, and the
/// right ones follow a moment later (<see cref="Pictures"/>).
/// </summary>
internal static class Liveries
{
    /// <summary>In the mod's order.</summary>
    internal static readonly string[] Names = { Paint.Colour, "breakwater", "nocturne" };

    /// <summary>The first livery's sheets. Without them the mod uses its own colours for the others as well.</summary>
    private static readonly Dictionary<int, Texture2D> first = new Dictionary<int, Texture2D>();
    private static Func<int, int, Texture2D> loadTheirs;
    private static Look look;
    private static bool theirs;

    internal static void Install(Harmony harmony, Assembly mod, Look owner)
    {
        look = owner;
        MethodInfo load = Find.Method(mod, "Pala144.Paint", "Load"), resolve = Find.Method(mod, "Pala144.Paint", "Resolve");
        loadTheirs = (Func<int, int, Texture2D>)Delegate.CreateDelegate(typeof(Func<int, int, Texture2D>), load);
        harmony.Patch(load, prefix: Find.Own(typeof(Liveries), nameof(BeforeLoad)));
        harmony.Patch(resolve, postfix: Find.Own(typeof(Liveries), nameof(AfterResolve)));
    }

    /// <summary>The paint of the first livery is in place.</summary>
    internal static void Begin(Dictionary<int, Texture2D> colours)
    {
        foreach (KeyValuePair<int, Texture2D> sheet in colours) first[sheet.Key] = sheet.Value;
    }

    private static bool BeforeLoad(int index, int tile, ref Texture2D __result)
    {
        if (theirs || index < 1 || index >= Names.Length || !first.TryGetValue(tile, out Texture2D colour)) return true;
        __result = colour;
        return false;
    }

    /// <summary>The mod keeps the material it makes for a livery, so this finds the first livery's colours on a new one only.</summary>
    private static void AfterResolve(int index, Material __result)
    {
        if (index < 1 || index >= Names.Length || __result == null || first.Count == 0) return;
        Texture worn = __result.GetTexture("_BaseMap");
        foreach (KeyValuePair<int, Texture2D> sheet in first)
        {
            if (!ReferenceEquals(sheet.Value, worn)) continue;
            // If the mod asks again while they are on their way, this takes the place of the older wish.
            string file = look.At(Paint.File(Names[index], sheet.Key));
            Pictures.Want(__result, new[] { new Pictures.Source(file, linear: false, TextureFormat.BC5) }, () =>
            {
                Texture2D colour = Pictures.Get(file);
                colour.wrapMode = TextureWrapMode.Clamp;
                Wear(__result, colour);
            }, problem =>
            {
                look.Warn($"livery: {Names[index]} gets the mod's own colours: {problem}");
                Wear(__result, Theirs(index, sheet.Key));
            });
            return;
        }
    }

    private static void Wear(Material material, Texture2D colour)
    {
        if (material != null && colour != null) material.SetTexture("_BaseMap", colour);
    }

    /// <summary>The mod's own colours, or null if they can't be read either.</summary>
    private static Texture2D Theirs(int index, int sheet)
    {
        theirs = true;
        try
        {
            return loadTheirs(index, sheet);
        }
        catch (Exception problem)
        {
            look.Warn($"livery: {problem}");
            return null;
        }
        finally
        {
            theirs = false;
        }
    }
}
