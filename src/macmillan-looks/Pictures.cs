using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MaximumYield.Shared;
using UnityEngine;

namespace MacmillanLooks;

/// <summary>
/// Our pictures. Each is unpacked in the background when an aircraft first wants it (<see cref="PackedPicture"/>), handed to the
/// graphics card in a frame of its own, and then kept for as long as the game runs.
/// </summary>
internal static class Pictures
{
    private static readonly Dictionary<string, PackedPicture> pictures = new Dictionary<string, PackedPicture>();
    private static readonly List<(object owner, Action wish)> waiting = new List<(object, Action)>();
    private static Loader loader;
    private static readonly Stopwatch clock = new Stopwatch();
    private static double longest;
    private static bool stopped;

    /// <summary>The picture, or null while it isn't there yet.</summary>
    internal static Texture2D Get(string file) => pictures.TryGetValue(file, out PackedPicture picture) ? picture.Texture : null;

    /// <summary>Asks for a picture and says whether it is there.</summary>
    internal static bool Ready(string file, bool linear)
    {
        if (!pictures.TryGetValue(file, out PackedPicture picture)) pictures.Add(file, picture = new PackedPicture(Path.Combine(Plugin.Folder, file), "Macmillan Looks " + file, linear));
        return picture.Texture != null;
    }

    /// <summary>Does something once every picture asked for is there. Only the last wish of each owner counts.</summary>
    internal static void Then(object owner, Action wish)
    {
        if (stopped) return;
        waiting.RemoveAll(w => ReferenceEquals(w.owner, owner));
        waiting.Add((owner, wish));
        if (loader == null) loader = Loader.Create();
    }

    /// <summary>Called every frame while a picture is on its way. Returns false when nothing is left to do.</summary>
    internal static bool Continue()
    {
        if (stopped) return false;
        try
        {
            if (pictures.Values.Any(p => p.Texture == null))
            {
                PackedPicture next = pictures.Values.FirstOrDefault(p => p.Waiting);
                if (next == null) return true;
                clock.Restart();
                next.Step();
                longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds);
                return true;
            }
            if (longest > 0)
            {
                Plugin.Log.LogInfo($"pictures: {pictures.Count} on the graphics card, the new ones held up a frame for at most {longest:F1} ms");
                longest = 0;
            }
            (object owner, Action wish)[] ready = waiting.ToArray();
            waiting.Clear();
            foreach ((_, Action wish) in ready) wish();
            return waiting.Count > 0;
        }
        catch (Exception problem)
        {
            stopped = true;
            waiting.Clear();
            Plugin.Report("Pictures", problem);
            return false;
        }
    }

    private sealed class Loader : MonoBehaviour
    {
        internal static Loader Create()
        {
            var carrier = new GameObject("Macmillan Looks") { hideFlags = HideFlags.HideAndDontSave };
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
