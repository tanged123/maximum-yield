using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MissionPictures;

/// <summary>
/// Shows a briefing map for every mission in the mission lists (<see cref="Previews"/>), and can photograph a mission's units
/// while it is played (<see cref="Photographer"/>).
/// </summary>
[BepInPlugin("tanged123.missionpictures", "Mission Pictures", "1.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> photos = Config.Bind("Photos", "Photograph Missions", false,
            "While you play a mission whose folder has a " + ShotList.FileName + ", take the pictures it lists, once each, " +
            "into BepInEx\\MissionPictures. Missions without that file are left alone. Each picture draws the scene a second time " +
            "for two frames, which can cause a short hitch, so this is off unless you want new pictures.");
        ConfigEntry<bool> drawn = Config.Bind("Pictures", "Briefing Maps", true,
            "Show a briefing map for the game's own missions, in place of the game's pictures of them.");
        Previews.Install(new Harmony(Info.Metadata.GUID), Path.Combine(Path.GetDirectoryName(Info.Location), "pictures"), () => drawn.Value);
        StartCoroutine(new Photographer(Path.Combine(Paths.BepInExRootPath, "MissionPictures"), () => photos.Value).Run());
    }
}
