using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace MissionPictures;

/// <summary>
/// Answers the game when it asks for a mission's picture, which it and NOWT do when a mission is selected, so nothing is
/// read before that. A mission of the game's own gets the briefing map in pictures/missions beside this plugin. A mission in
/// the player's folder, for which the game always answers "none", gets the preview.jpg or preview.png beside its file, or
/// else the plain map it is played on, from pictures/maps. Workshop missions keep their own pictures.
/// </summary>
internal static class Previews
{
    internal static readonly string[] FileNames = { "preview.jpg", "preview.png" };

    // What a mission's file calls its map -> the picture of that map. Older files don't name the first one.
    private static readonly Dictionary<string, string> maps = new(StringComparer.OrdinalIgnoreCase)
    {
        [""] = "heartland", ["Terrain1"] = "heartland", ["Terrain_naval"] = "ignus", ["Inland"] = "inverno", ["Terrain_inland1"] = "inverno",
    };

    private static readonly Dictionary<string, (DateTime Written, Sprite Picture)> loaded = new();
    private static string pictures;
    private static Func<bool> briefingMaps;

    /// <param name="folder">The plugin's folder of pictures.</param>
    /// <param name="drawn">Whether the game's own missions show their briefing map instead of the game's picture.</param>
    internal static void Install(Harmony harmony, string folder, Func<bool> drawn)
    {
        pictures = folder;
        briefingMaps = drawn;
        Patch(harmony, typeof(MissionGroup.ResourceGroup), nameof(AnswerBuiltIn));
        Patch(harmony, typeof(MissionGroup.UserGroup), nameof(AnswerUser));
    }

    private static void Patch(Harmony harmony, Type group, string answer) =>
        harmony.Patch(AccessTools.DeclaredMethod(group, nameof(MissionGroup.GetPreview), new[] { typeof(string), typeof(CancellationToken) }),
            prefix: new HarmonyMethod(typeof(Previews), answer));

    /// <summary>Leaves the question to the game when there is no briefing map, or it can't be read.</summary>
    internal static bool AnswerBuiltIn(string key, ref UniTask<Sprite> __result)
    {
        Sprite picture = briefingMaps() ? TryLoad(key, () => BriefingMap(key)) : null;
        if (picture == null) return true;
        __result = UniTask.FromResult(picture);
        return false;
    }

    private static bool AnswerUser(MissionGroup __instance, string key, ref UniTask<Sprite> __result)
    {
        Sprite picture = TryLoad(key, () => Find(MissionGroup.UserGroup.GetFolder(key)));
        if (picture == null) picture = TryLoad(key, () => PlainMap(MapOf(key, __instance)));
        __result = UniTask.FromResult(picture);
        return false;
    }

    private static Sprite TryLoad(string mission, Func<string> find)
    {
        try
        {
            string file = find();
            return file == null ? null : Load(file);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"No picture for the mission {mission}: {e.Message}");
            return null;
        }
    }

    /// <summary>The briefing map of one of the game's own missions, or null when there is none.</summary>
    internal static string BriefingMap(string mission) => IfThere(Path.Combine(pictures, "missions", mission + ".jpg"));

    /// <summary>The picture of a whole map, by the name mission files use, or null for a map this plugin doesn't know.</summary>
    internal static string PlainMap(string map) =>
        map != null && maps.TryGetValue(map, out string name) ? IfThere(Path.Combine(pictures, "maps", name + ".jpg")) : null;

    /// <summary>The name of the map a mission of the player's is on, "" when its file doesn't say, or null when it can't be read.</summary>
    private static string MapOf(string mission, MissionGroup group) =>
        new MissionKey(mission, group).TryQuickLoad(out MissionQuickLoad quick) ? quick.MapKey.Path ?? "" : null;

    private static string IfThere(string file) => File.Exists(file) ? file : null;

    /// <summary>The picture in a mission's folder, or null when it has none.</summary>
    internal static string Find(string folder)
    {
        foreach (string name in FileNames)
        {
            string file = Path.Combine(folder, name);
            if (File.Exists(file)) return file;
        }
        return null;
    }

    /// <summary>Reads a picture once, and again only when its file has changed.</summary>
    private static Sprite Load(string file)
    {
        DateTime written = File.GetLastWriteTimeUtc(file);
        bool known = loaded.TryGetValue(file, out var old);
        if (known && old.Picture != null && old.Written == written) return old.Picture;

        var texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = file, wrapMode = TextureWrapMode.Clamp };
        if (!texture.LoadImage(File.ReadAllBytes(file), true))
        {
            UnityEngine.Object.Destroy(texture);
            throw new InvalidDataException(Path.GetFileName(file) + " is not a picture");
        }
        if (known && old.Picture != null)
        {
            UnityEngine.Object.Destroy(old.Picture.texture);
            UnityEngine.Object.Destroy(old.Picture);
        }
        Sprite picture = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        picture.name = texture.name;
        loaded[file] = (written, picture);
        return picture;
    }
}
