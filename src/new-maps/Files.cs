using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NewMaps;

/// <summary>The map files that lie in "data" beside the plugin.</summary>
internal static class AssetStore
{
    private static readonly Dictionary<string, AssetBundle> bundles = new Dictionary<string, AssetBundle>(StringComparer.Ordinal);
    private static string folder;
    private static string[] names = Array.Empty<string>();

    /// <summary>Looks through the folder once. Without it the plugin simply has no maps to offer.</summary>
    internal static int Mount(string directory)
    {
        folder = directory;
        names = Directory.Exists(directory)
            ? Directory.GetFiles(directory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
        return names.Length;
    }

    internal static IReadOnlyList<string> Names => names;

    internal static bool Has(string name) => Array.BinarySearch(names, name, StringComparer.Ordinal) >= 0;

    internal static long StreamBytes(string name) => Has(name) ? new FileInfo(PathOf(name)).Length : 0;

    internal static byte[] Bytes(string name, int maxBytes = 16 * 1024 * 1024)
    {
        long size = StreamBytes(name);
        return size > 0 && size <= maxBytes ? File.ReadAllBytes(PathOf(name)) : null;
    }

    /// <summary>Opens a bundle straight from its file, so Unity reads only what is asked for. The caller closes it.</summary>
    internal static AssetBundle OpenBundle(string name, long maxBytes)
    {
        long size = StreamBytes(name);
        return size > 0 && size <= maxBytes ? AssetBundle.LoadFromFile(PathOf(name)) : null;
    }

    /// <summary>Opens a bundle once and keeps it until <see cref="ReleaseBundle"/>; a failure is remembered too.</summary>
    internal static AssetBundle Bundle(string name, int maxBytes = 64 * 1024 * 1024)
    {
        if (bundles.TryGetValue(name, out AssetBundle kept) && (kept != null || ReferenceEquals(kept, null))) return kept;
        return bundles[name] = OpenBundle(name, maxBytes);
    }

    internal static void ReleaseBundle(string name)
    {
        if (!bundles.TryGetValue(name, out AssetBundle bundle)) return;
        bundles.Remove(name);
        if (bundle != null) bundle.Unload(true);
    }

    private static string PathOf(string name) => Path.Combine(folder, name);
}
