using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;

namespace B52Looks;

/// <summary>
/// Puts our pictures in place of the mod's six liveries, and our relief and gloss under all of them. A livery is unpacked
/// when an aircraft first wears it, in the background: until then, a fraction of a second, the mod's own shows.
/// </summary>
internal static class Paint
{
    /// <summary>The mod's livery assets and the picture that replaces each.</summary>
    internal static readonly Dictionary<string, string> Files = new Dictionary<string, string>
    {
        ["B52_USAF_livery"] = "std.bin", ["B52_USAF_clean_livery"] = "clean.bin", ["B52_Boscali_livery"] = "boscali.bin",
        ["B52_SIOP_livery"] = "siop.bin", ["B52_SEA_livery"] = "sea.bin", ["B52_Primeva_livery"] = "primeva.bin",
    };

    /// <summary>Part of the names of both skin materials, B52_Skin and B52_B52_Skin.</summary>
    private const string Skin = "B52_Skin", Relief = "relief.bin", Gloss = "gloss.bin";

    private static readonly Dictionary<string, PackedPicture> pictures = new Dictionary<string, PackedPicture>();
    private static readonly List<(LiveryBehaviour wearer, LiveryData livery)> waiting = new List<(LiveryBehaviour, LiveryData)>();
    private static readonly Stopwatch clock = new Stopwatch();
    private static Loader loader;
    private static double longest;
    private static bool stopped;

    /// <summary>
    /// The game has loaded a livery and is about to put it on every part, and on weapons in the aircraft's colours. The same
    /// asset is used again for parts it paints later, so the picture is changed in the asset. It may be unloaded and loaded
    /// again with the mod's picture, so this looks every time.
    /// </summary>
    [HarmonyPatch(typeof(LiveryBehaviour), "SetLivery")]
    [HarmonyPrefix]
    private static void Before(LiveryBehaviour __instance, LiveryData livery)
    {
        if (stopped || livery == null || !Files.TryGetValue(livery.name, out string file)) return;
        try
        {
            if (Ready(file, linear: false) & Ready(Relief, linear: true) & Ready(Gloss, linear: true)) livery.Texture = pictures[file].Texture;
            else
            {
                waiting.RemoveAll(w => w.wearer == __instance);
                waiting.Add((__instance, livery));
                if (loader == null) loader = Loader.Create();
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
        if (stopped || livery == null || ___aircraft == null || !Files.TryGetValue(livery.name, out string file)) return;
        try
        {
            if (pictures.TryGetValue(file, out PackedPicture picture) && picture.Texture != null && livery.Texture == picture.Texture) Dress(___aircraft);
        }
        catch (Exception problem)
        {
            Stop(problem);
        }
    }

    /// <summary>The relief and gloss belong to the new paint. In flight the game detaches parts, so its own list is searched too.</summary>
    private static void Dress(Aircraft aircraft)
    {
        Texture2D relief = pictures[Relief].Texture, gloss = pictures[Gloss].Texture;
        int surfaces = 0;
        foreach (Renderer renderer in Renderers(aircraft))
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || !material.name.Contains(Skin)) continue;
                material.SetTexture("_Normal", relief);
                material.SetTexture("_Metallic", gloss);
                surfaces++;
            }
        if (!reported) Plugin.Log.LogInfo($"B-52J paint: on {surfaces} surfaces");
        reported = true;
    }

    private static bool reported;

    private static IEnumerable<Renderer> Renderers(Aircraft aircraft)
    {
        IEnumerable<Renderer> all = aircraft.GetComponentsInChildren<Renderer>(true);
        if (aircraft.partLookup != null) all = all.Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Renderer>(true)));
        return all.Distinct();
    }

    private static bool Ready(string file, bool linear)
    {
        if (!pictures.TryGetValue(file, out PackedPicture picture)) pictures.Add(file, picture = new PackedPicture(Path.Combine(Data.Folder, file), "B52 Looks " + file, linear));
        return picture.Texture != null;
    }

    private static void Stop(Exception problem)
    {
        stopped = true;
        waiting.Clear();
        Plugin.Report("paint", problem);
    }

    /// <summary>Called every frame while a picture is on its way. Does one step of one picture a frame; returns false when nothing is left to do.</summary>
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
                Plugin.Log.LogInfo($"B-52J pictures: {pictures.Count} on the graphics card, the new ones held up a frame for at most {longest:F1} ms");
                longest = 0;
            }
            foreach ((LiveryBehaviour wearer, LiveryData livery) in waiting.ToArray())
                if (wearer != null && livery != null) SetLivery(wearer, livery);
            waiting.Clear();
            return false;
        }
        catch (Exception problem)
        {
            Stop(problem);
            return false;
        }
    }

    private static readonly Action<LiveryBehaviour, LiveryData> SetLivery =
        AccessTools.MethodDelegate<Action<LiveryBehaviour, LiveryData>>(AccessTools.DeclaredMethod(typeof(LiveryBehaviour), "SetLivery"));

    private sealed class Loader : MonoBehaviour
    {
        internal static Loader Create()
        {
            var carrier = new GameObject("B52 Looks") { hideFlags = HideFlags.HideAndDontSave };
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
