using HarmonyLib;

namespace PalisadeFixes;

/// <summary>
/// Leaves out the screens that the mod adds to the game. What they do is either in the hangar and the drone orders, or on the
/// instruments of the AC-91's own cockpit. The buttons on the map to take off from a carrier in the air stay: there is no other way.
/// </summary>
internal static class Screens
{
    internal static void Install(Harmony harmony)
    {
        var no = new HarmonyMethod(typeof(Screens), nameof(Skip));
        var nowhere = new HarmonyMethod(typeof(Screens), nameof(NoAirbase));
        // Each by itself is harmless, so look them all up before the first is changed.
        var skipped = new[] { Mod.Method("Operations", "Toggle"), Mod.Method("RunwayManifest", "Preview"), Mod.Method("Practice", "Create") };
        var selected = Mod.Method("MapLaunch", "Selected");
        foreach (var method in skipped) harmony.Patch(method, prefix: no);
        harmony.Patch(selected, prefix: nowhere);
    }

    private static bool Skip() => false;

    /// <summary>The map offers to call an AC-91 only at the airbase that this names.</summary>
    private static bool NoAirbase(ref Airbase __result)
    {
        __result = null;
        return false;
    }
}
