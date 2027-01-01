using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ModpackBalance
{
    /// <summary>
    /// Some modded jets have afterburners that push as hard at Mach 2.5 as at takeoff, or harder, and very little drag. The
    /// Su-47 flew almost 3000 km/h just above the sea. Here their engines fade out as they near the limit in their record
    /// (`engine_limit`), which rises from sea level up to 11 km. Below 87% of it nothing changes, so they take off, climb and
    /// turn as their author meant.
    ///
    /// The engine gets its own numbers back after each step, because some mods set them once and others at every step.
    /// </summary>
    internal static class SpeedLimits
    {
        /// <summary>The engines push fully up to the first share of the limit, and not at all from the second on.</summary>
        internal const float FadeFrom = 0.87f, FadeTo = 1.02f;

        /// <summary>In metres. From here up the air gets no colder, and the limit no higher.</summary>
        private const float Top = 11000f;

        /// <summary>In m/s, slower than where any limit begins. Saves the search for most aircraft.</summary>
        internal const float Slow = 300f;

        private sealed class Engine
        {
            internal Vector2 Limit;
            internal object[] Burners;
        }

        private static readonly AccessTools.FieldRef<Turbojet, Aircraft> Owner = AccessTools.FieldRefAccess<Turbojet, Aircraft>("aircraft");
        private static readonly AccessTools.FieldRef<Turbojet, JetNozzle[]> Nozzles = AccessTools.FieldRefAccess<Turbojet, JetNozzle[]>("nozzles");
        private static readonly System.Reflection.FieldInfo Burners = AccessTools.Field(typeof(JetNozzle), "afterburners");
        private static readonly AccessTools.FieldRef<object, float> BurnerThrust =
            AccessTools.FieldRefAccess<object, float>(AccessTools.Field(Burners.FieldType.GetElementType(), "thrust"));

        /// <summary>The engines seen at speed since the last scene was loaded. Null for those without a limit.</summary>
        private static readonly Dictionary<Turbojet, Engine> Known = new Dictionary<Turbojet, Engine>();

        internal static void Install(Harmony harmony)
        {
            // After the jets' own mods, which set the thrust in the same place. The finalizer runs even if a step fails.
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Turbojet), "FixedUpdate"),
                prefix: new HarmonyMethod(typeof(SpeedLimits), nameof(BeforeStep)) { priority = int.MinValue },
                finalizer: new HarmonyMethod(typeof(SpeedLimits), nameof(AfterStep)));
        }

        internal static void Forget() => Known.Clear();

        /// <summary>Shows the speed that each jet reaches now. Safe to repeat. Returns how many numbers changed.</summary>
        internal static int ShowSpeeds(Encyclopedia book)
        {
            int changed = 0;
            foreach (AircraftDefinition aircraft in book.aircraft.Where(aircraft => aircraft?.jsonKey != null && aircraft.aircraftInfo != null))
            {
                if (!UnitTables.TopSpeed.TryGetValue(aircraft.jsonKey, out float speed) || aircraft.aircraftInfo.maxSpeed == speed) continue;
                aircraft.aircraftInfo.maxSpeed = speed;
                changed++;
            }
            return changed;
        }

        /// <param name="speed">In m/s.</param>
        /// <param name="altitude">In metres above the sea.</param>
        /// <param name="limit">In km/h, at sea level and from 11 km up.</param>
        /// <returns>The part of their thrust that the engines keep.</returns>
        internal static float Share(float speed, float altitude, Vector2 limit)
        {
            float here = limit.x + (limit.y - limit.x) * Math.Max(0f, Math.Min(1f, altitude / Top));
            return Math.Max(0f, Math.Min(1f, (FadeTo - speed * 3.6f / here) / (FadeTo - FadeFrom)));
        }

        /// <param name="__state">The engine's own thrust, then that of each afterburner. Null if nothing was changed.</param>
        private static void BeforeStep(Turbojet __instance, out float[] __state)
        {
            __state = null;
            Aircraft aircraft = Owner(__instance);
            if (aircraft is null || !(aircraft.speed > Slow)) return;
            if (!Known.TryGetValue(__instance, out Engine engine)) Known[__instance] = engine = Find(__instance, aircraft);
            if (engine == null) return;
            float share = Share(aircraft.speed, __instance.transform.position.y - Datum.LocalSeaY, engine.Limit);
            if (share < 1f) __state = Weaken(__instance, engine.Burners, share);
        }

        private static void AfterStep(Turbojet __instance, float[] __state)
        {
            if (__state != null && Known.TryGetValue(__instance, out Engine engine) && engine != null) Restore(__instance, engine.Burners, __state);
        }

        internal static float[] Weaken(Turbojet engine, object[] burners, float share)
        {
            var own = new float[burners.Length + 1];
            own[0] = engine.maxThrust;
            engine.maxThrust *= share;
            for (int i = 0; i < burners.Length; i++)
            {
                ref float thrust = ref BurnerThrust(burners[i]);
                own[i + 1] = thrust;
                thrust *= share;
            }
            return own;
        }

        internal static void Restore(Turbojet engine, object[] burners, float[] own)
        {
            engine.maxThrust = own[0];
            for (int i = 0; i < burners.Length; i++) BurnerThrust(burners[i]) = own[i + 1];
        }

        internal static object[] BurnersOf(Turbojet engine)
        {
            return (Nozzles(engine) ?? Array.Empty<JetNozzle>()).Where(nozzle => !(nozzle is null))
                .SelectMany(nozzle => ((Array)Burners.GetValue(nozzle))?.Cast<object>() ?? Enumerable.Empty<object>()).Where(burner => burner != null).Distinct().ToArray();
        }

        private static Engine Find(Turbojet engine, Aircraft aircraft)
        {
            string key = aircraft.definition == null ? null : aircraft.definition.jsonKey;
            return key != null && UnitTables.EngineLimit.TryGetValue(key, out Vector2 limit) ? new Engine { Limit = limit, Burners = BurnersOf(engine) } : null;
        }
    }
}
