// Runs the plugin against the game's own code outside the game. run.sh stubs Unity's native calls first, so pictures
// can't be loaded or taken out here: this checks the shot list, the camera's place and that the game asks the plugin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using MissionPictures;
using NuclearOption.SavedMission;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        AccessTools.PropertySetter(typeof(Plugin), "Log").Invoke(null, new object[] { new BepInEx.Logging.ManualLogSource("check") });
        Shots();
        Pictures();
        Lists();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Shots()
    {
        var bad = new List<string>();
        var shots = ShotList.Parse(new[] { "# note", "", "PNS Yamato | 330 | 7 | 1.3", "no numbers | a | b | c", "too | 1 | 2", "zero | 1 | 2 | 0" }, bad.Add);
        That(shots.Count == 1 && shots[0].Unit == "PNS Yamato" && shots[0].Bearing == 330f && shots[0].Distance == 1.3f, "it reads a shot");
        That(bad.Count == 3, "and names the lines it can't read");

        Vector3 ahead = Photographer.Offset(new Vector3(0f, 0f, 1f), new ShotList.Shot("x", 0f, 0f, 2f), 100f);
        That(Near(ahead, 0f, 0f, 200f), "bearing 0 is ahead of the nose, two lengths away");
        That(Near(Photographer.Offset(new Vector3(0f, 0f, 1f), new ShotList.Shot("x", 90f, 0f, 1f), 100f), 100f, 0f, 0f), "bearing 90 is to its right");
        That(Near(Photographer.Offset(new Vector3(1f, 0f, 0f), new ShotList.Shot("x", 90f, 0f, 1f), 100f), 0f, 0f, -100f), "also when it heads east");
        That(Photographer.Offset(new Vector3(0f, 0f, 1f), new ShotList.Shot("x", 0f, 30f, 1f), 100f).y > 49f, "height raises the camera");
        That(Photographer.FileName(0, "a/b", true) == "01 a_b near.jpg", "a unit's name can't leave the folder");
    }

    // A game of two missions, to which a mod has added two: one of them under a name of the game's.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Lists()
    {
        bool leaveOut = true;
        string asked = null;
        string[] game = { "05. Furball", "Carrier Duel" };
        MissionList.Install(new Harmony("check lists"), () => leaveOut, folder => { asked = folder; return folder == "Broken" ? throw new IOException("gone") : folder == "Empty" ? new string[0] : game; });

        MissionGroup.ResourceGroup missions = Group("Missions", "05. Furball", "Carrier Duel", "Star Front Practice 7", "Carrier Duel");
        That(Names(missions) == "05. Furball|Carrier Duel" && asked == "Missions", "only the game's own missions are on the list");
        That(missions.GetMissions().All(key => key.Group == missions), "and they belong to their group");
        That(missions.ContainsMission("Carrier Duel") && !missions.ContainsMission("Star Front Practice 7"), "the game doesn't find a mod's among them");
        Names(Group("Free Flight", "05. Furball"));
        That(asked == "DefaultMission", "free flight is read from the folder where the game keeps it");
        That(Names(Group("Empty", "A", "B")) == "A|B" && Names(Group("Broken", "A", "B")) == "A|B", "a list stays whole when the game's own missions can't be read");

        var recent = new List<MissionKey> { new MissionKey("Star Front Practice 7", missions), new MissionKey("Carrier Duel", missions), new MissionKey("Star Front Practice 7", new MissionGroup.UserGroup()) };
        That(Recent(recent) == 2, "under Recent a mod's mission is left out, and one of the player's with its name stays");
        leaveOut = false;
        That(Names(missions).Split('|').Length == 4 && Recent(recent) == 3, "with the setting off everything is back");
        That(Harmony.GetPatchInfo(AccessTools.DeclaredMethod(typeof(RecentGroup), "GetMissions"))?.Postfixes.Count == 1, "the game asks the plugin about Recent");
    }

    private static string Names(MissionGroup group) => string.Join("|", group.GetMissions().Select(key => key.Name));

    private static int Recent(IEnumerable<MissionKey> keys)
    {
        object[] asked = { keys };
        AccessTools.Method(typeof(MissionList), "KeepRecent").Invoke(null, asked);
        return ((IEnumerable<MissionKey>)asked[0]).Count();
    }

    private static MissionGroup.ResourceGroup Group(string name, params string[] missions)
    {
        var group = (MissionGroup.ResourceGroup)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MissionGroup.ResourceGroup));
        AccessTools.Field(typeof(MissionGroup), "Name").SetValue(group, name);
        AccessTools.Field(typeof(MissionGroup.ResourceGroup), "names").SetValue(group, missions.Select(mission => new MissionKey(mission, group)).ToArray());
        return group;
    }

    private static bool Near(Vector3 v, float x, float y, float z) => Math.Abs(v.x - x) + Math.Abs(v.y - y) + Math.Abs(v.z - z) < 0.01f;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Pictures()
    {
        Cysharp.Threading.Tasks.UniTask<Sprite> none = default;
        string pictures = Environment.GetEnvironmentVariable("PICTURES");
        bool drawn = true;
        Previews.Install(new Harmony("check"), pictures, () => drawn);
        foreach (Type group in new[] { typeof(MissionGroup.UserGroup), typeof(MissionGroup.ResourceGroup) })
        {
            MethodInfo ask = AccessTools.DeclaredMethod(group, "GetPreview", new[] { typeof(string), typeof(CancellationToken) });
            That(Harmony.GetPatchInfo(ask)?.Prefixes.Count == 1, "the game asks the plugin for a picture: " + group.Name);
        }
        That(Previews.BriefingMap("05. Furball") != null && Previews.BriefingMap("Nothing") == null, "it finds the briefing map of the game's missions");
        foreach (string map in new[] { "", "Terrain1", "terrain_naval", "Inland", "Terrain_inland1" })
            That(Previews.PlainMap(map) != null, $"there is a plain map for \"{map}\"");
        That(Previews.PlainMap("Elsewhere") == null && Previews.PlainMap(null) == null, "and none for an unknown map");
        drawn = false;
        That(Previews.AnswerBuiltIn("05. Furball", ref none), "with the maps turned off the game shows its own picture");

        string folder = Path.Combine(Path.GetTempPath(), "mission-pictures-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Mine"));
        try
        {
            MissionGroup.UserGroup.UserMissionDirectory = folder;
            var answer = new MissionGroup.UserGroup().GetPreview("Mine", CancellationToken.None).GetAwaiter();
            That(answer.IsCompleted && (object)answer.GetResult() == null, "a mission without a picture and a file has none, as before");
            That(Previews.Find(Path.Combine(folder, "Gone")) == null, "nor does one without a folder");
            File.WriteAllText(Path.Combine(folder, "Mine", "preview.png"), "");
            File.WriteAllText(Path.Combine(folder, "Mine", "preview.jpg"), "");
            That(Previews.Find(Path.Combine(folder, "Mine")).EndsWith("preview.jpg"), "it finds the picture, jpg first");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
