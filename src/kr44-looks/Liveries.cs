using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace Kr44Looks;

/// <summary>
/// Our colours for the mod's other two liveries. The mod asks for them when an aircraft first wears one, which can be in the middle
/// of a battle, and wants all five sheets at once. So it gets the colours of its first livery, which are there already, and the
/// right ones follow a moment later, unpacked in the background (<see cref="PackedPicture"/>).
/// </summary>
internal static class Liveries
{
    /// <summary>In the mod's order.</summary>
    internal static readonly string[] Names = { "original", "breakwater", "nocturne" };

    private sealed class Wanted
    {
        internal int Index, Sheet;
        internal PackedPicture Picture;
        internal readonly List<Material> Wearing = new List<Material>();
    }

    private static readonly List<Wanted> waiting = new List<Wanted>();
    /// <summary>The first livery's sheets. Without them the mod uses its own colours for the others as well.</summary>
    private static readonly Dictionary<int, Texture2D> first = new Dictionary<int, Texture2D>();
    private static Func<int, int, Texture2D> loadTheirs;
    private static string folder;
    private static bool theirs;
    private static Loader loader;

    internal static void Install(Harmony harmony, string from)
    {
        folder = from;
        var load = AccessTools.Method("Pala144.Paint:Load");
        loadTheirs = (Func<int, int, Texture2D>)Delegate.CreateDelegate(typeof(Func<int, int, Texture2D>), load);
        harmony.Patch(load, prefix: new HarmonyMethod(typeof(Liveries), nameof(BeforeLoad)));
        harmony.Patch(AccessTools.Method("Pala144.Paint:Resolve"), postfix: new HarmonyMethod(typeof(Liveries), nameof(AfterResolve)));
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
            Wanted wanted = waiting.FirstOrDefault(w => w.Index == index && w.Sheet == sheet.Key);
            if (wanted == null)
            {
                string name = $"{Names[index]}_{sheet.Key}";
                wanted = new Wanted { Index = index, Sheet = sheet.Key, Picture = new PackedPicture(Path.Combine(folder, name + ".bin"), "KR-44 Looks " + name, false, TextureFormat.BC5) };
                waiting.Add(wanted);
            }
            if (!wanted.Wearing.Contains(__result)) wanted.Wearing.Add(__result);
            if (loader == null) loader = Loader.Create();
            return;
        }
    }

    /// <summary>One short piece of work, called every frame while colours are on their way. Returns false when nothing is left to do.</summary>
    internal static bool Continue()
    {
        Wanted next = waiting.FirstOrDefault(w => w.Picture.Waiting);
        if (next == null) return waiting.Count > 0;
        try
        {
            next.Picture.Step();
            if (next.Picture.Texture == null) return true;
            next.Picture.Texture.wrapMode = TextureWrapMode.Clamp;
            Wear(next, next.Picture.Texture);
        }
        catch (Exception problem)
        {
            Plugin.Report("livery", problem);
            waiting.Remove(next);
            Wear(next, Theirs(next));
        }
        return waiting.Count > 0;
    }

    private static void Wear(Wanted wanted, Texture2D colour)
    {
        waiting.Remove(wanted);
        foreach (Material material in wanted.Wearing)
            if (material != null && colour != null) material.SetTexture("_BaseMap", colour);
    }

    /// <summary>The mod's own colours, or null if they can't be read either.</summary>
    private static Texture2D Theirs(Wanted wanted)
    {
        theirs = true;
        try
        {
            return loadTheirs(wanted.Index, wanted.Sheet);
        }
        catch (Exception problem)
        {
            Plugin.Report("livery", problem);
            return null;
        }
        finally
        {
            theirs = false;
        }
    }

    private sealed class Loader : MonoBehaviour
    {
        internal static Loader Create()
        {
            var carrier = new GameObject("KR-44 Looks") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(carrier);
            return carrier.AddComponent<Loader>();
        }

        private void Update()
        {
            if (Continue()) return;
            loader = null;
            Destroy(gameObject);
        }
    }
}
