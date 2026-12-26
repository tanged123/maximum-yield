using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BomberLooks;

/// <summary>
/// Our pictures. Each is unpacked in the background when an aircraft first wants it, handed to the graphics card one a frame,
/// and then kept for as long as the game runs.
/// </summary>
internal static class Pictures
{
    private static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
    private static readonly List<(object owner, Action wish)> waiting = new List<(object, Action)>();
    private static Loader loader;
    private static bool stopped;

    /// <summary>The picture, or null while it isn't there yet.</summary>
    internal static Texture2D Get(string file) => pictures.TryGetValue(file, out Picture picture) ? picture.Texture : null;

    /// <summary>Asks for a picture and says whether it is there.</summary>
    internal static bool Ready(string file, bool linear)
    {
        if (!pictures.TryGetValue(file, out Picture picture)) pictures.Add(file, picture = new Picture(file, linear));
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
                pictures.Values.FirstOrDefault(p => p.Texture == null && p.Unpacked)?.Upload();
                return true;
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

    private sealed class Picture
    {
        private readonly string file;
        private readonly bool linear;
        private Task<byte[]> unpacking;

        internal Texture2D Texture;

        internal Picture(string file, bool linear)
        {
            this.file = file;
            this.linear = linear;
            unpacking = Task.Run(() => Data.Unpack(file));
        }

        internal bool Unpacked => unpacking != null && unpacking.IsCompleted;

        internal void Upload()
        {
            Texture = Data.Texture(unpacking.GetAwaiter().GetResult(), "Bomber Looks " + file, linear);
            unpacking = null;
        }
    }

    private sealed class Loader : MonoBehaviour
    {
        internal static Loader Create()
        {
            var carrier = new GameObject("Bomber Looks") { hideFlags = HideFlags.HideAndDontSave };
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
