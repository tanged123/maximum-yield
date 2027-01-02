using System;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// Leaves out what NO Infantry draws itself: its page on the map, its cargo page in the hangar, its landing mark on the HUD
/// and its message bar. Its two menus open by key only, and the settings file takes those keys away. Squads are ordinary
/// vehicles on the map, so the game's own orders still move them.
/// </summary>
internal static class OwnScreens
{
    private static AccessTools.FieldRef<bool> cockpitNotice;

    internal static void LeaveOut(Harmony harmony, Assembly infantry)
    {
        foreach (string screen in new[] { "NativeInfantryPage+InstallPage", "InfantryCargoLoadoutUI", "ParachuteImpactHook" })
            Patching.Remove(harmony, Patching.Type(infantry, screen));

        // The middle mouse button on the map would send mortar fire.
        harmony.Patch(Patching.Method(Patching.Type(infantry, "IndirectMapInput"), "Pointer"),
            Patching.Own(typeof(Patching), nameof(Patching.Skip)));

        Type menu = Patching.Type(infantry, "TransportUI");
        cockpitNotice = AccessTools.StaticFieldRefAccess<bool>(AccessTools.Field(menu, "cockpitNotice")
            ?? throw new MissingFieldException(menu.FullName, "cockpitNotice"));
        harmony.Patch(Patching.Method(menu, "SetNotice"), postfix: Patching.Own(typeof(OwnScreens), nameof(NoMessageBar)));
    }

    /// <summary>The mod shows a notice for the player's own cockpit in the game's own report line, and only others in its bar.</summary>
    private static void NoMessageBar() => cockpitNotice() = true;
}
