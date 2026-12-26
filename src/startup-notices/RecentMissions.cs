using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.DedicatedServer;
using NuclearOption.SavedMission;
using Steamworks;

namespace StartupNotices;

/// <summary>
/// The game keeps the last 30 missions played, and Workshop missions stay on that list after they are removed from the
/// PC. It logs three errors for each of those whenever the mission list is read. Loading a mission takes only a few long
/// frames, so nine of them were enough for "Error flood detected". Here they are skipped, as the game does with recent
/// missions it cannot identify. They come back by themselves once Steam has installed them again.
///
/// <see cref="MissionKeySaveable.TryGetKey"/> must not be patched at startup: that runs the type's static constructor
/// before the mission groups it copies exist, and the type stays broken.
/// </summary>
internal static class RecentMissions
{
    private static AccessTools.FieldRef<List<MissionKeySaveable>> entries = null!;

    internal static void Install(Harmony harmony)
    {
        entries = AccessTools.StaticFieldRefAccess<List<MissionKeySaveable>>(AccessTools.Field(typeof(RecentGroup), "entries"));
        harmony.Patch(AccessTools.Method(typeof(RecentGroup), nameof(RecentGroup.GetMissions)),
            prefix: new HarmonyMethod(typeof(RecentMissions), nameof(ListInstalled)));
    }

    private static bool ListInstalled(ref IEnumerable<MissionKey> __result)
    {
        __result = Installed();
        return false;
    }

    /// <summary>The game's own loop, newest first, without the missing missions.</summary>
    private static IEnumerable<MissionKey> Installed()
    {
        var recent = entries();
        for (var i = recent.Count - 1; i >= 0; i--)
            if (!IsMissing(recent[i]) && recent[i].TryGetKey(out var mission))
                yield return mission;
    }

    private static bool IsMissing(MissionKeySaveable entry) =>
        entry.Group == "Workshop" && SteamManager.ClientInitialized && ulong.TryParse(entry.Name, out var id)
        && !SteamUGC.GetItemInstallInfo(new PublishedFileId_t(id), out _, out _, 1000u, out _);
}
