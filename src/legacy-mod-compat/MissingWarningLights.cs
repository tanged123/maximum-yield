using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>
    /// Lets a player fly an aircraft that has no cockpit warning lights.
    ///
    /// The terrain warning on the cockpit glass listens to those lights and takes for granted that they exist. Without them
    /// it throws while the game prepares the player's new aircraft, and the game stops there, before it moves the camera
    /// and the HUD over: the aircraft flies off and the player looks at an empty sky. The warning has nothing to show in
    /// such an aircraft, so it is switched off there.
    ///
    /// Giving the aircraft lights instead is no way out: they ask its autopilot about the terrain, and an aircraft made
    /// only for players, like Project Wingman's Mk.1, has none.
    /// </summary>
    [HarmonyPatch(typeof(PhysicalTerrainWarning), nameof(PhysicalTerrainWarning.Initialize))]
    internal static class MissingWarningLights
    {
        private static bool Prefix(PhysicalTerrainWarning __instance, Aircraft aircraft)
        {
            if (aircraft == null || aircraft.cockpitWarningLights != null) return true;
            // It never learns of the aircraft, so it has nothing to unsubscribe from when it is destroyed.
            __instance.gameObject.SetActive(false);
            string name = aircraft.definition != null ? aircraft.definition.unitName : "This aircraft";
            Plugin.Log.LogInfo($"{name} has no cockpit warning lights, so it flies without the terrain warning");
            return false;
        }
    }
}
