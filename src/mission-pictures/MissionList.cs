using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace MissionPictures;

/// <summary>
/// Keeps the practice and demo missions that single mods add off the mission lists. Mods put them among the game's own
/// missions, so for those groups the lists get only what the game itself ships. Missions in the player's folder and from the
/// Workshop aren't touched, and a mission that is left out is still there for whoever asks for it by name.
/// </summary>
internal static class MissionList
{
    private static readonly Dictionary<MissionGroup, MissionKey[]> shipped = new();
    private static readonly Dictionary<MissionGroup, int> reported = new();
    private static Func<bool> leaveOut;
    private static Func<string, IEnumerable<string>> read;

    /// <param name="wanted">Whether the mods' missions are left out.</param>
    /// <param name="names">The names of the missions in one of the game's own folders.</param>
    internal static void Install(Harmony harmony, Func<bool> wanted, Func<string, IEnumerable<string>> names)
    {
        leaveOut = wanted;
        read = names;
        Patch(harmony, typeof(MissionGroup.ResourceGroup), nameof(KeepShipped));
        Patch(harmony, typeof(RecentGroup), nameof(KeepRecent));
    }

    private static void Patch(Harmony harmony, Type group, string answer) =>
        harmony.Patch(AccessTools.DeclaredMethod(group, nameof(MissionGroup.GetMissions)),
            postfix: new HarmonyMethod(typeof(MissionList), answer) { priority = Priority.Last });

    /// <summary>The names of the missions the game ships in a folder. Mods add theirs to the group later, not here.</summary>
    internal static IEnumerable<string> FromGame(string folder) => Resources.LoadAll<TextAsset>(folder).Select(mission => mission.name);

    private static void KeepShipped(MissionGroup __instance, ref IEnumerable<MissionKey> __result)
    {
        if (!leaveOut()) return;
        MissionKey[] own = Shipped(__instance);
        if (own.Length == 0) return;
        Report(__instance, own, __result);
        __result = own;
    }

    private static void KeepRecent(ref IEnumerable<MissionKey> __result)
    {
        if (leaveOut()) __result = __result.Where(Stays);
    }

    private static bool Stays(MissionKey mission)
    {
        if (mission.Group is not MissionGroup.ResourceGroup) return true;
        MissionKey[] own = Shipped(mission.Group);
        return own.Length == 0 || own.Any(key => key.Name == mission.Name);
    }

    /// <summary>The game's own missions of a group; empty when they can't be read, and then the group's list stays whole.</summary>
    private static MissionKey[] Shipped(MissionGroup group)
    {
        if (shipped.TryGetValue(group, out MissionKey[] own)) return own;
        try
        {
            own = read(group.Name == "Free Flight" ? "DefaultMission" : group.Name).Select(name => new MissionKey(name, group)).ToArray();
            if (own.Length == 0) Plugin.Log.LogWarning($"The game's own missions under {group.Name} weren't found, so mods' missions stay on that list");
        }
        catch (Exception e)
        {
            own = Array.Empty<MissionKey>();
            Plugin.Log.LogWarning($"Mods' missions stay on the list {group.Name}: {e.Message}");
        }
        return shipped[group] = own;
    }

    /// <summary>Names what is left out, again only when a mod has added more.</summary>
    private static void Report(MissionGroup group, MissionKey[] own, IEnumerable<MissionKey> all)
    {
        List<string> others = all.Select(key => key.Name).ToList();
        foreach (MissionKey key in own) others.Remove(key.Name);
        if (reported.TryGetValue(group, out int before) ? before == others.Count : others.Count == 0) return;
        reported[group] = others.Count;
        Plugin.Log.LogInfo($"{group.Name}: {others.Count} missions of single mods left out: {string.Join(", ", others)}");
    }
}
