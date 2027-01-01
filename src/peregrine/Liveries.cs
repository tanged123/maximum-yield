using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MaximumYield.Shared;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The FR-88's paints. The game's own way gives an aircraft one picture, and ours needs two: the Huntsman's hull has its places in one,
/// our shapes in the other. Like the game, this loads a paint's pictures when an aircraft first wears it, and keeps them.
/// </summary>
internal static class Liveries
{
    /// <summary>One paint. File is the start of its two files' names under liveries, Far its colour from far away.</summary>
    private sealed class Livery
    {
        internal string Name, File;
        internal Color32 Far;
        internal Task<(NativeBytes Hull, NativeBytes Parts)> Loading;
        internal Paint.Coat Worn;
        internal bool Broken;
    }

    /// <summary>The first is the standard paint, which is on from the start. Squadron files name these, so their names must stay.</summary>
    private static readonly Livery[] All =
    {
        new Livery { Name = "Prototype White" },
        new Livery { Name = "Archer", File = "archer", Far = new Color32(38, 50, 45, 255) },
        new Livery { Name = "Black Arrow", File = "black_arrow", Far = new Color32(43, 45, 49, 255) },
        new Livery { Name = "Winter Splinter", File = "winter_splinter", Far = new Color32(163, 173, 182, 255) },
        new Livery { Name = "Midnight Gold", File = "midnight_gold", Far = new Color32(27, 43, 75, 255) },
        new Livery { Name = "BDF Grey", File = "bdf_grey", Far = new Color32(92, 101, 109, 255) },
        new Livery { Name = "PALA Navy Splinter", File = "pala_navy_splinter", Far = new Color32(79, 94, 106, 255) },
    };

    private static Paint paint;
    private static string folder;

    internal static IEnumerable<string> Names => All.Select(livery => livery.Name);

    internal static void Prepare(Paint standard, string from)
    {
        paint = standard;
        folder = Path.Combine(from, "liveries");
        All[0].Worn = standard.Standard;
    }

    /// <summary>The materials of this paint, or null while its files are being unpacked on another thread.</summary>
    internal static Paint.Coat Get(int index)
    {
        Livery livery = All[index >= 0 && index < All.Length ? index : 0];
        if (livery.Worn != null) return livery.Worn;
        if (livery.Broken) return All[0].Worn;
        try
        {
            livery.Loading ??= Task.Run(() => (Unpack("_hull"), Unpack("_parts")));
            if (!livery.Loading.IsCompleted) return null;
            (NativeBytes hull, NativeBytes parts) = livery.Loading.GetAwaiter().GetResult();
            using (hull)
            using (parts) livery.Worn = paint.Repainted(livery.Name, hull, parts, livery.Far);
        }
        catch (Exception problem)
        {
            livery.Broken = true;
            Plugin.Log.LogWarning($"The livery {livery.Name} can't be used, so the FR-88 stays white: {problem.Message}");
        }
        livery.Loading = null;
        return livery.Worn ?? All[0].Worn;

        NativeBytes Unpack(string kind) => NativeBytes.Unpack(Path.Combine(folder, livery.File + kind + ".bin"));
    }

    /// <summary>The game would look for our paints in its own files, where they aren't.</summary>
    internal static bool BeforeSetLivery(Aircraft __instance, LiveryKey liveryKey)
    {
        if (liveryKey.Type != LiveryKey.KeyType.Builtin || ((Unit)__instance).definition?.jsonKey != Superplane.Key) return true;
        __instance.NetworkLiveryKey = liveryKey;
        if (__instance.TryGetComponent(out Outfit outfit)) outfit.Wear(liveryKey.Index);
        return false;
    }
}
