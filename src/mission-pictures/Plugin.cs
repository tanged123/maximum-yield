using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace MissionPictures;

/// <summary>
/// Shows a briefing map for every mission in the mission lists (<see cref="Previews"/>), keeps the missions of single mods off
/// them (<see cref="MissionList"/>), and can photograph a mission's units while it is played (<see cref="Photographer"/>).
/// </summary>
[BepInPlugin("tanged123.missionpictures", "Mission Pictures", "1.2.0")]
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
        ConfigEntry<bool> leaveOut = Config.Bind("Mission List", "Leave Out Missions Of Single Mods", true,
            "Keep the practice and demo missions that single mods add off the mission lists. The game's own missions, those in " +
            "your missions folder and the Workshop's stay. The mods' files are not touched. Counts from the next time a list opens.");
        var harmony = new Harmony(Info.Metadata.GUID);
        MissionList.Install(harmony, () => leaveOut.Value, MissionList.FromGame);
        Previews.Install(harmony, Path.Combine(Path.GetDirectoryName(Info.Location), "pictures"), () => drawn.Value);
        StartCoroutine(new Photographer(Path.Combine(Paths.BepInExRootPath, "MissionPictures"), () => photos.Value).Run());
    }
}
