using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace LiveryPack;

/// <summary>
/// A test for whoever works on this pack, off unless it is asked for. The next time the encyclopedia opens, it shows every
/// aircraft in every livery, takes a picture of each and writes down which surfaces never change. A livery that does nothing, or
/// a part that keeps its own paint, can only be seen in the running game, and nobody should have to click through all of them.
/// </summary>
internal sealed class LiveryCheck : MonoBehaviour
{
    private const int Width = 640, Height = 400;
    /// <summary>One that nothing else uses, so that only the aircraft is in the picture.</summary>
    private const int Alone = 31;
    /// <summary>In seconds. Several mods paint a little after the game does.</summary>
    private const float Settle = 1.5f, Dry = 0.7f, Longest = 8f;
    /// <summary>From where each picture is taken: right, up and forward of the aircraft.</summary>
    private static readonly Vector3[] Views = { new Vector3(-1f, 0.7f, 1f), new Vector3(1f, 0.7f, -1f), new Vector3(-1f, 0.05f, 0f), new Vector3(0.6f, -0.9f, 0.5f) };
    /// <summary>A colour that no aircraft has, so that a program can tell where the aircraft is.</summary>
    private static readonly Color Nothing = new Color(1f, 0f, 1f, 1f);
    private static readonly AccessTools.FieldRef<EncyclopediaBrowser, List<UnitDefinition>> List = AccessTools.FieldRefAccess<EncyclopediaBrowser, List<UnitDefinition>>("browseList");

    private MaterialPropertyBlock block;
    private Action started;
    private string words;
    private EncyclopediaBrowser browser;
    private Camera eye;
    private RenderTexture film;
    private Texture2D sheet;
    private string folder;

    internal static void Watch(GameObject host, Action started) => host.AddComponent<LiveryCheck>().started = started;

    private IEnumerator Start()
    {
        while (SceneSingleton<EncyclopediaBrowser>.i == null || SceneSingleton<EncyclopediaBrowser>.i.GetSpawnedUnit() == null) yield return new WaitForSecondsRealtime(1f);
        browser = SceneSingleton<EncyclopediaBrowser>.i;
        // Off before it begins: whatever happens now, it never starts by itself again.
        started();
        block = new MaterialPropertyBlock();
        yield return All();
        // The last words stay until the encyclopedia is left.
        while (browser != null) yield return new WaitForSecondsRealtime(1f);
        Destroy(this);
    }

    /// <summary>Whoever watches has to know that this is meant to happen, how to stop it and when it is over.</summary>
    private void OnGUI()
    {
        if (browser == null || words == null) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(14, Screen.height / 50), alignment = TextAnchor.MiddleCenter, wordWrap = true };
        float wide = Screen.width * 0.4f, high = style.fontSize * 3.2f;
        GUI.Box(new Rect((Screen.width - wide) / 2f, Screen.height * 0.02f, wide, high), words, style);
    }

    private IEnumerator All()
    {
        folder = Path.Combine(Paths.BepInExRootPath, "LiveryCheck");
        Directory.CreateDirectory(folder);
        eye = new GameObject("Livery check").AddComponent<Camera>();
        eye.enabled = false;
        eye.cullingMask = 1 << Alone;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = Nothing;
        eye.fieldOfView = 30f;
        eye.nearClipPlane = 0.5f;
        film = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        eye.targetTexture = film;
        sheet = new Texture2D(Width * 2, Height * 2, TextureFormat.RGB24, false);
        string list = Path.Combine(folder, "liveries.txt"), still = Path.Combine(folder, "unchanged.txt");
        if (!File.Exists(list)) File.WriteAllText(list, "aircraft\tname\tnumber\tlivery\tkind\tfile\n");
        if (!File.Exists(still)) File.WriteAllText(still, "aircraft\tshare\tsurface\tmaterials\n");
        // An aircraft gets into the list once all its pictures are taken, so a run that was stopped goes on where it was.
        var done = new HashSet<string>(File.ReadAllLines(list).Skip(1).Select(line => line.Split('\t')[0]));

        browser.SelectAircraft();
        int count = List(browser).Count;
        Plugin.Log.LogInfo($"Livery check: {count} aircraft, {done.Count} of them done before. It stops when the encyclopedia is left.");
        for (int i = 0; i < count && browser != null; i++)
        {
            words = $"Checking every livery: aircraft {i + 1} of {count}. Leave the encyclopedia to stop, the pictures so far are kept.";
            yield return null;
            if (browser == null) break;
            if (browser.GetSpawnedUnit() is Aircraft aircraft && aircraft != null && !done.Contains(aircraft.definition.jsonKey))
            {
                yield return new WaitForSecondsRealtime(Settle);
                if (aircraft != null) yield return One(aircraft, list, still);
            }
            // The last picture was taken at the end of a frame. Going on from there would leave the old aircraft in place for one more
            // step of the physics, and the new one would arrive inside it, broken and on fire.
            yield return null;
            if (browser != null && i + 1 < count) browser.NextUnit(false);
        }
        if (eye != null) Destroy(eye.gameObject);
        Destroy(film);
        Destroy(sheet);
        if (browser == null)
        {
            Plugin.Log.LogInfo("Livery check: stopped, because the encyclopedia was left. Its pictures are kept in " + folder);
            yield break;
        }
        words = "Every livery is checked. You can leave the encyclopedia now.";
        Plugin.Log.LogInfo("Livery check: done. The pictures are in " + folder);
    }

    private IEnumerator One(Aircraft aircraft, string list, string still)
    {
        AircraftDefinition kind = aircraft.definition;
        var options = new List<(LiveryKey key, string label)>();
        Try(kind, () => LoadoutSelector.GetLiveryOptions(options, kind, null, true));
        var first = new Dictionary<Renderer, string>();
        var changed = new HashSet<Renderer>();
        var lines = new StringBuilder();
        for (int n = 0; n < options.Count; n++)
        {
            Try(kind, () => aircraft.SetLiveryKey(options[n].key, true));
            float until = Time.realtimeSinceStartup + Longest;
            yield return null;
            while (aircraft != null && aircraft.GetLiveryBehaviour().IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(Dry);
            yield return new WaitForEndOfFrame();
            if (aircraft == null) yield break;
            string file = $"{kind.jsonKey}-{n:00}.jpg";
            Try(kind, () =>
            {
                Renderer[] shown = Shown(aircraft);
                foreach (Renderer surface in shown)
                {
                    string look = Look(surface);
                    if (!first.TryGetValue(surface, out string before)) first.Add(surface, look);
                    else if (look != before) changed.Add(surface);
                }
                Photograph(aircraft.transform, shown);
                File.WriteAllBytes(Path.Combine(folder, file), sheet.EncodeToJPG(88));
                lines.Append($"{kind.jsonKey}\t{kind.unitName}\t{n}\t{options[n].label}\t{options[n].key.Type} {options[n].key.AppDataName}\t{file}\n");
            });
        }
        if (options.Count > 1) Try(kind, () => Unchanged(kind, first, changed, still));
        Try(kind, () => File.AppendAllText(list, lines.ToString()));
    }

    /// <summary>Everything that is drawn now, without glass, whose colour a livery doesn't touch.</summary>
    private static Renderer[] Shown(Aircraft aircraft) => aircraft.GetComponentsInChildren<Renderer>()
        .Concat(aircraft.partLookup.Where(part => part != null).SelectMany(part => part.GetComponentsInChildren<Renderer>())).Distinct()
        .Where(surface => (surface is MeshRenderer || surface is SkinnedMeshRenderer) && surface.enabled && !surface.forceRenderingOff && surface.sharedMaterial != null).ToArray();

    /// <summary>A material still says yes to a property that it kept from an earlier shader, and reading that logs an error.</summary>
    private static bool Has(Material material, string property) => material.shader.FindPropertyIndex(property) >= 0;

    /// <summary>What a surface wears, as text: for each material its pictures and colour, with what its mod laid over them.</summary>
    private string Look(Renderer surface)
    {
        var text = new StringBuilder();
        Material[] materials = surface.sharedMaterials;
        for (int slot = 0; slot < materials.Length; slot++)
        {
            Material material = materials[slot];
            if (material == null) continue;
            surface.GetPropertyBlock(block, slot);
            if (block.isEmpty) surface.GetPropertyBlock(block);
            text.Append(material.name.Replace(" (Instance)", "")).Append(" [").Append(material.shader.name).Append(']');
            foreach (string picture in new[] { "_Livery", "_Basecolor", "_BaseMap", "_MainTex" })
            {
                if (!Has(material, picture)) continue;
                Texture worn = block.GetTexture(picture);
                if (worn == null) worn = material.GetTexture(picture);
                text.Append(' ').Append(picture).Append('=').Append(worn == null ? "none" : worn.name + "#" + worn.GetInstanceID());
            }
            foreach (string colour in new[] { "_BaseColor", "_Color" })
                if (Has(material, colour)) text.Append(' ').Append(colour).Append('=').Append(ColorUtility.ToHtmlStringRGB(block.HasColor(colour) ? block.GetColor(colour) : material.GetColor(colour)));
            text.Append("; ");
        }
        return text.ToString();
    }

    private static void Unchanged(AircraftDefinition kind, Dictionary<Renderer, string> first, HashSet<Renderer> changed, string file)
    {
        float Extent(Renderer surface) => surface.bounds.size.sqrMagnitude;
        KeyValuePair<Renderer, string>[] left = first.Where(one => one.Key != null).ToArray();
        float all = left.Sum(one => Extent(one.Key));
        foreach (KeyValuePair<Renderer, string> one in left.Where(one => !changed.Contains(one.Key)).OrderByDescending(one => Extent(one.Key)).Take(40))
            File.AppendAllText(file, $"{kind.jsonKey}\t{Extent(one.Key) / all:0.0000}\t{one.Key.transform.parent?.name}/{one.Key.name}\t{one.Value}\n");
    }

    private void Photograph(Transform aircraft, Renderer[] shown)
    {
        Bounds all = shown[0].bounds;
        foreach (Renderer surface in shown) all.Encapsulate(surface.bounds);
        float away = all.extents.magnitude / Mathf.Sin(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.85f;
        // The Courier and the Bastion are so large that a fixed limit left their pictures empty.
        eye.farClipPlane = away * 2f;
        int[] layers = shown.Select(surface => surface.gameObject.layer).ToArray();
        RenderTexture before = RenderTexture.active;
        try
        {
            foreach (Renderer surface in shown) surface.gameObject.layer = Alone;
            for (int i = 0; i < Views.Length; i++)
            {
                eye.transform.position = all.center + aircraft.rotation * Views[i].normalized * away;
                eye.transform.LookAt(all.center, aircraft.up);
                eye.Render();
                RenderTexture.active = film;
                sheet.ReadPixels(new Rect(0f, 0f, Width, Height), i % 2 * Width, (1 - i / 2) * Height, false);
            }
        }
        finally
        {
            RenderTexture.active = before;
            for (int i = 0; i < shown.Length; i++) shown[i].gameObject.layer = layers[i];
        }
        sheet.Apply(false);
    }

    private static void Try(AircraftDefinition kind, Action work)
    {
        try { work(); }
        catch (Exception problem) { Plugin.Log.LogWarning($"Livery check: {kind.unitName}: {problem}"); }
    }
}
