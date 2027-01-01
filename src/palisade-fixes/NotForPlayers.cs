using HarmonyLib;

namespace PalisadeFixes;

/// <summary>
/// The AC-91 is a ship that the computer flies, so no hangar, shop or list of planes offers it. Missions still place it: they ask the
/// game whether it is allowed, not whether it is "not allowed".
/// </summary>
internal static class NotForPlayers
{
    internal static void Install(Harmony harmony)
    {
        var operational = Mod.Method("Runways", "Operational");
        harmony.Patch(operational, prefix: new HarmonyMethod(typeof(NotForPlayers), nameof(NoRunway)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(UnitDefinition), nameof(UnitDefinition.NotAllowed)),
            postfix: new HarmonyMethod(typeof(NotForPlayers), nameof(AfterNotAllowed)));
    }

    /// <summary>The mod adds its aircraft to every airbase that this names.</summary>
    private static bool NoRunway(ref bool __result)
    {
        __result = false;
        return false;
    }

    private static void AfterNotAllowed(UnitDefinition __instance, ref bool __result) => __result |= __instance.jsonKey == Mod.Key;
}
