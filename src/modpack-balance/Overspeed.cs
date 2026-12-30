using System;
using HarmonyLib;
using NuclearOption.PhysicalHUD;

namespace ModpackBalance
{
    /// <summary>
    /// "Overspeed" is only a call and a flashing word: nothing in the game breaks from speed itself. Each aircraft's gauge has a fixed
    /// speed for it, and most modded aircraft still have the gauge of the aircraft they were made from. So the XF-72, which flies at
    /// 5,000 km/h, was warned at the KR-67's limit. Here a modded aircraft is warned above its own top speed instead.
    /// There are two gauges, one on the flat HUD and one on the cockpit glass, and each calls out by itself.
    /// </summary>
    internal static class Overspeed
    {
        /// <summary>Above the top speed, so that flying flat out doesn't set it off. A dive does.</summary>
        private const float Margin = 1.1f;

        private static readonly AccessTools.FieldRef<SpeedGauge, float> Threshold = AccessTools.FieldRefAccess<SpeedGauge, float>("overspeedThreshold");

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(SpeedGauge), nameof(SpeedGauge.Initialize)),
                postfix: new HarmonyMethod(typeof(Overspeed), nameof(AfterFlat)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(PhysicalSpeedGauge), nameof(PhysicalSpeedGauge.Initialize)),
                postfix: new HarmonyMethod(typeof(Overspeed), nameof(AfterGlass)));
        }

        // The gauges are made anew for each aircraft that the player enters, so this changes no other aircraft's.
        private static void AfterFlat(SpeedGauge __instance, Aircraft aircraft)
        {
            if (aircraft != null) Threshold(__instance) = Limit(aircraft.definition, Threshold(__instance));
        }

        private static void AfterGlass(PhysicalSpeedGauge __instance, Aircraft aircraft)
        {
            if (aircraft != null) __instance.OverspeedThreshold = Limit(aircraft.definition, __instance.OverspeedThreshold);
        }

        /// <param name="gauge">What the gauge has now, in m/s. A higher one stays, and so does that of the game's own aircraft.</param>
        internal static float Limit(AircraftDefinition aircraft, float gauge)
        {
            if (aircraft == null || aircraft.jsonKey == null || aircraft.aircraftInfo == null || UnitTables.VanillaAircraft.Contains(aircraft.jsonKey)) return gauge;
            float top = aircraft.aircraftInfo.maxSpeed;
            if (UnitTables.BurstSpeed.TryGetValue(aircraft.jsonKey, out float burst)) top = Math.Max(top, burst);
            return Math.Max(gauge, top * Margin / 3.6f);
        }
    }
}
