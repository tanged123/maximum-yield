using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;

namespace Looks;

/// <summary>
/// The big pictures. Each is unpacked in the background when something first wants it (<see cref="PackedPicture"/>), handed to the
/// graphics card in a frame of its own, and then kept. Until then the mod's own picture shows. Only liveries that came in while the
/// player paged through the encyclopedia are let go of again, when they leave it.
/// </summary>
internal static class Pictures
{
    /// <summary>One picture's file and how to read it.</summary>
    internal readonly struct Source
    {
        internal readonly string Path;
        internal readonly bool Linear;
        internal readonly TextureFormat Other;

        /// <param name="linear">It holds numbers, such as relief or gloss, instead of colours.</param>
        /// <param name="other">The format of a file that doesn't say BC7.</param>
        internal Source(string path, bool linear, TextureFormat other = TextureFormat.DXT5)
        {
            Path = path;
            Linear = linear;
            Other = other;
        }
    }

    private sealed class Wish
    {
        internal object Owner;
        internal string[] Paths;
        internal Action Then;
        internal Action<Exception> Otherwise;
    }

    private static readonly Dictionary<string, PackedPicture> pictures = new Dictionary<string, PackedPicture>();
    private static readonly Dictionary<string, Exception> broken = new Dictionary<string, Exception>();
    private static readonly List<Wish> wishes = new List<Wish>();
    private static readonly Stopwatch clock = new Stopwatch();
    private static readonly HashSet<string> liveries = new HashSet<string>(), known = new HashSet<string>();
    private static Loader loader;
    private static double longest;

    /// <summary>The picture, or null while it isn't there.</summary>
    internal static Texture2D Get(string path) => pictures.TryGetValue(path, out PackedPicture picture) ? picture.Texture : null;

    /// <summary>
    /// Does something with a group of pictures once all of them are there: right away if they are, otherwise in a later frame.
    /// Only the last wish of an owner counts, so whoever changes its mind doesn't get the old picture afterwards.
    /// </summary>
    /// <param name="otherwise">Called instead if a picture can't be read, or if <paramref name="then"/> fails.</param>
    internal static void Want(object owner, Source[] sources, Action then, Action<Exception> otherwise)
    {
        Forget(owner);
        var wish = new Wish { Owner = owner, Paths = Array.ConvertAll(sources, source => source.Path), Then = then, Otherwise = otherwise };
        foreach (Source source in sources)
            if (!pictures.ContainsKey(source.Path)) pictures.Add(source.Path, new PackedPicture(source.Path, "Looks " + Path.GetFileNameWithoutExtension(source.Path), source.Linear, source.Other));
        if (Settled(wish))
        {
            Grant(wish);
            return;
        }
        wishes.Add(wish);
        if (loader == null) loader = Loader.Create();
    }

    internal static void Forget(object owner) => wishes.RemoveAll(wish => ReferenceEquals(wish.Owner, owner));

    /// <summary>These pictures are wanted anew for every aircraft that wears them, so they needn't stay.</summary>
    internal static void AreLiveries(IEnumerable<string> paths) => liveries.UnionWith(paths);

    /// <summary>The player opens the encyclopedia. What is there already stays afterwards.</summary>
    internal static void Remember()
    {
        known.Clear();
        known.UnionWith(pictures.Keys);
    }

    /// <summary>
    /// Forgets the liveries that came in since, except those still on their way to someone. The game frees them if nothing wears them.
    /// Returns how many that were.
    /// </summary>
    internal static int LetGo()
    {
        string[] leaving = liveries.Where(path => !known.Contains(path) && Get(path) != null && !wishes.Any(wish => wish.Paths.Contains(path))).ToArray();
        foreach (string path in leaving) pictures.Remove(path);
        return leaving.Length;
    }

    internal static int Count => pictures.Count - broken.Count;

    private static bool Settled(Wish wish) => wish.Paths.Any(broken.ContainsKey) || wish.Paths.All(path => pictures[path].Texture != null);

    private static void Grant(Wish wish)
    {
        string missing = wish.Paths.FirstOrDefault(broken.ContainsKey);
        if (missing != null)
        {
            wish.Otherwise(broken[missing]);
            return;
        }
        try
        {
            wish.Then();
        }
        catch (Exception problem)
        {
            wish.Otherwise(problem);
        }
    }

    /// <summary>
    /// One frame's work while pictures are on their way: one step of one picture, or, in a frame without one, the wishes that can be
    /// granted. Returns false when nothing is left to do.
    /// </summary>
    internal static bool Continue()
    {
        KeyValuePair<string, PackedPicture>[] coming = pictures.Where(p => p.Value.Texture == null && !broken.ContainsKey(p.Key)).ToArray();
        foreach (KeyValuePair<string, PackedPicture> next in coming)
        {
            if (!next.Value.Waiting) continue;
            clock.Restart();
            try
            {
                next.Value.Step();
            }
            catch (Exception problem)
            {
                broken.Add(next.Key, problem);
            }
            longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds);
            return true;
        }
        if (coming.Length == 0 && longest > 0)
        {
            Plugin.Log.LogInfo($"Pictures: {Count} on the graphics card, the new ones held up a frame for at most {longest:F1} ms");
            longest = 0;
        }
        // Whoever gets a wish granted may have another one.
        Wish[] ready = wishes.Where(Settled).ToArray();
        wishes.RemoveAll(ready.Contains);
        foreach (Wish wish in ready) Grant(wish);
        return coming.Length > 0 || wishes.Count > 0;
    }

    private sealed class Loader : MonoBehaviour
    {
        internal static Loader Create()
        {
            var carrier = new GameObject("Looks") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(carrier);
            return carrier.AddComponent<Loader>();
        }

        private void Update()
        {
            bool more = false;
            try
            {
                more = Continue();
            }
            catch (Exception problem)
            {
                Plugin.Log.LogWarning($"Pictures stopped, what doesn't have ours yet keeps the mod's own: {problem}");
                wishes.Clear();
            }
            if (more) return;
            loader = null;
            Destroy(gameObject);
        }
    }
}
