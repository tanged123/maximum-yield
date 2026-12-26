using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using Undertow.Content;
using Undertow.Display;
using Undertow.Helm;

namespace UndertowCompat;

/// <summary>
/// In this modpack, players only fly and the computer sails the submarines. So nobody can take the helm of a boat or
/// order one, the hangar has no button for it, and Undertow's missions and loading tips about that are left out. Its two
/// missions for hunters stay.
/// </summary>
internal static class AirOnly
{
    private static readonly string[] HelmMissions = { UndertowCampaignMissions.Strike, UndertowCampaignMissions.Escalation };

    internal static void Install(Harmony harmony)
    {
        HarmonyMethod skip = Patching.Own(typeof(AirOnly), nameof(Skip));
        harmony.Patch(Patching.Method(Patching.Type(typeof(HelmStation).Assembly, "Undertow.Helm.HelmChooser"), "Show"), prefix: skip);
        harmony.Patch(Patching.Method(typeof(HelmStation), "CanTake"), prefix: skip);
        harmony.Patch(Patching.Method(typeof(HarborFleetMenu), nameof(HarborFleetMenu.Open)), prefix: skip);
        harmony.Patch(Patching.Method(typeof(HarborFleetMenu), "OnGUI"), prefix: skip); // draws the "Submarine dock" button
        harmony.Patch(Patching.Method(typeof(LoadingHints), nameof(LoadingHints.Register)), prefix: skip);
        harmony.Patch(Patching.Method(typeof(HarborPracticeMission), "AddMission"), prefix: skip);
        harmony.Patch(Patching.Method(typeof(UndertowCampaignMissions), "AddMissions"),
            postfix: Patching.Own(typeof(AirOnly), nameof(AfterMissionsAdded)));
    }

    /// <summary>The skipped methods then do nothing, or return false.</summary>
    private static bool Skip() => false;

    /// <param name="__1">The game's list of missions, which Undertow has just added its own to.</param>
    private static void AfterMissionsAdded(ref IEnumerable<MissionKey> __1) =>
        __1 = __1.Where(mission => !NeedsHelm(mission.Name)).ToList();

    internal static bool NeedsHelm(string mission) => HelmMissions.Contains(mission);
}
