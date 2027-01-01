using System;
using System.Linq;
using HarmonyLib;
using NuclearOption.PhysicalHUD;

namespace ModpackBalance
{
    /// <summary>
    /// "Overspeed" is only a call and a flashing word: nothing in the game breaks from speed itself. Each aircraft's gauge has a fixed
    /// speed for it, and most modded aircraft still have the gauge of the aircraft they were made from. So the XF-72, which flies at
    /// 5,000 km/h, was warned at the KR-67's limit. Here a modded aircraft is warned above its own top speed instead. Some mods list the
    /// top speed of the aircraft they copied too, so the speed at which its engines begin to lose thrust counts as well.
    /// There are two gauges, one on the flat HUD and one on the cockpit glass, and each calls out by itself.
    /// </summary>
    internal static class Overspeed
    {
        /// <summary>Above the top speed, so that flying flat out doesn't set it off. A dive does.</summary>
        private const float Margin = 1.1f;

        private static readonly AccessTools.FieldRef<SpeedGauge, float> Threshold = AccessTools.FieldRefAccess<SpeedGauge, float>("overspeedThreshold");

        private static readonly AccessTools.FieldRef<Turbojet, float> EngineSpeed = AccessTools.FieldRefAccess<Turbojet, float>("maxSpeed");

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
            if (aircraft != null) Threshold(__instance) = Limit(aircraft, Threshold(__instance));
        }

        private static void AfterGlass(PhysicalSpeedGauge __instance, Aircraft aircraft)
        {
            if (aircraft != null) __instance.OverspeedThreshold = Limit(aircraft, __instance.OverspeedThreshold);
        }

        private static float Limit(Aircraft aircraft, float gauge)
        {
            // The aircraft may already be in pieces for its physics, so its own list knows the engines, not its object.
            float engines = aircraft.engineStates.OfType<Turbojet>().Select(engine => EngineSpeed(engine)).DefaultIfEmpty(0f).Max();
            return Limit(aircraft.definition, engines, gauge);
        }

        /// <param name="engines">The speed in m/s above which its engines lose thrust, 0 if unknown.</param>
        /// <param name="gauge">What the gauge has now, in m/s. A higher one stays, and so does that of the game's own aircraft.</param>
        internal static float Limit(AircraftDefinition aircraft, float engines, float gauge)
        {
            if (aircraft == null || aircraft.jsonKey == null || UnitTables.VanillaAircraft.Contains(aircraft.jsonKey)) return gauge;
            float top = Math.Max(engines, aircraft.aircraftInfo == null ? 0f : aircraft.aircraftInfo.maxSpeed / 3.6f);
            if (UnitTables.Fastest.TryGetValue(aircraft.jsonKey, out float fastest)) top = Math.Max(top, fastest / 3.6f);
            return Math.Max(gauge, top * Margin);
        }
    }
}
