using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AngelFlares;

/// <summary>
/// The three questions that Better Flares asks itself about a salvo, answered for every big plane:
/// may this aircraft have one, does it start now, and which launchers do the streams come from.
/// </summary>
internal static class Salvo
{
    /// <summary>Seconds the computer waits after a salvo. It holds the button for as long as a missile follows it, and would
    /// otherwise be out of flares within seconds.</summary>
    internal const float ComputerWaits = 3f;

    /// <summary>What is known about one aircraft from its first salvo on.</summary>
    internal sealed class State
    {
        internal float BusyUntil = float.NegativeInfinity;
        internal readonly List<FlareEjector> Ejectors = new List<FlareEjector>();
    }

    private static readonly ConditionalWeakTable<Aircraft, State> states = new ConditionalWeakTable<Aircraft, State>();

    private static AccessTools.FieldRef<FlareEjector, FlareEjector.EjectionPoint[]> points;
    private static FieldInfo stations, stationContents;
    private static Func<bool> enabled;
    private static Func<string> usedBy;
    private static Func<float> seconds;

    /// <summary>Looks everything up first, so a changed game or mod leaves all of it alone.</summary>
    internal static void Install(Harmony harmony, Assembly betterFlares, ConfigFile settings, Func<bool> on)
    {
        points = AccessTools.FieldRefAccess<FlareEjector, FlareEjector.EjectionPoint[]>("ejectionPoints");
        stations = Need(AccessTools.DeclaredField(typeof(CountermeasureManager), "countermeasureStations"), "countermeasureStations");
        stationContents = Need(AccessTools.Field(stations.FieldType.GetGenericArguments()[0], "countermeasures"), "countermeasures");

        ConfigEntryBase who = Setting(settings, "Angel wings", "Used by"), steps = Setting(settings, "Angel wings", "Salvo length"),
            gap = Setting(settings, "Advanced", "Angel wings interval");
        usedBy = () => who.BoxedValue.ToString();
        seconds = () => Convert.ToSingle(steps.BoxedValue) * Convert.ToSingle(gap.BoxedValue);
        enabled = on;

        Type rule = Need(betterFlares.GetType("BetterFlares.AngelWingsPatch"), "AngelWingsPatch"),
            program = Need(betterFlares.GetType("BetterFlares.AngelWingsProgram"), "AngelWingsProgram");
        MethodInfo applies = Method(rule, "Applies", typeof(Aircraft)), press = Method(program, "Press", typeof(FlareEjector)),
            sides = Method(program, "Sides", typeof(Aircraft), typeof(FlareEjector.EjectionPoint).MakeByRefType(), typeof(FlareEjector.EjectionPoint).MakeByRefType());

        harmony.Patch(applies, postfix: new HarmonyMethod(typeof(Salvo), nameof(AfterApplies)));
        harmony.Patch(press, prefix: new HarmonyMethod(typeof(Salvo), nameof(BeforePress)));
        harmony.Patch(sides, postfix: new HarmonyMethod(typeof(Salvo), nameof(AfterSides)));
    }

    private static T Need<T>(T found, string name) where T : class => found ?? throw new MissingMemberException(name);

    private static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        Need(AccessTools.DeclaredMethod(type, name, parameters), name);

    private static ConfigEntryBase Setting(ConfigFile settings, string section, string name)
    {
        var wanted = new ConfigDefinition(section, name);
        return settings.ContainsKey(wanted) ? settings[wanted] : throw new MissingMemberException($"the setting {section}, {name}");
    }

    /// <summary>
    /// Better Flares says yes to the player's own C-75 only. Its "Off" still means off for everybody. The computer gets the salvo
    /// only with a missile behind it: it also drops flares every second while it attacks, and those stay single ones.
    /// </summary>
    private static void AfterApplies(Aircraft aircraft, ref bool __result)
    {
        if (__result || aircraft == null || aircraft.definition == null || !enabled() || GameManager.gameState != GameState.SinglePlayer
            || !UnitTables.BigPlanes.Contains(aircraft.definition.jsonKey) || usedBy() == "Off") return;
        __result = GameManager.IsLocalAircraft(aircraft) || UnderAttack(aircraft);
    }

    private static bool UnderAttack(Aircraft aircraft)
    {
        MissileWarning warning = aircraft.GetMissileWarningSystem();
        return warning != null && warning.IsWarning();
    }

    /// <summary>
    /// The game fires all launchers of an aircraft together, and each would pour out a salvo of its own. One at a time does: the
    /// one with the most flares left.
    /// </summary>
    private static bool BeforePress(FlareEjector source)
    {
        Aircraft aircraft = source != null ? source.aircraft : null;
        if (!enabled() || aircraft == null) return true;
        State state = states.GetOrCreateValue(aircraft);
        float now = Time.timeSinceLevelLoad;
        if (now < state.BusyUntil) return false;
        if (state.Ejectors.Count == 0) FindEjectors(aircraft, state.Ejectors);
        if (source.ammo <= 0 || aircraft.disabled || !IsFullest(source, state.Ejectors)) return false;
        state.BusyUntil = now + seconds() + (GameManager.IsLocalAircraft(aircraft) ? 0f : ComputerWaits);
        return true;
    }

    internal static bool IsFullest(FlareEjector source, List<FlareEjector> all)
    {
        foreach (FlareEjector other in all)
            if (other != null && other.ammo > source.ammo) return false;
        return true;
    }

    /// <summary>From the aircraft's own list and not from its children: close to the camera its parts fly as bodies of their own.</summary>
    private static void FindEjectors(Aircraft aircraft, List<FlareEjector> found)
    {
        if (aircraft.countermeasureManager == null) return;
        foreach (object station in (IEnumerable)stations.GetValue(aircraft.countermeasureManager))
            foreach (object countermeasure in (IEnumerable)stationContents.GetValue(station))
                if (countermeasure is FlareEjector ejector && ejector != null) found.Add(ejector);
    }

    /// <summary>
    /// Better Flares looks for a launcher on either side among those of one ejector. If that has them on one side only, the other
    /// stream comes from the aircraft's other ejectors.
    /// </summary>
    private static void AfterSides(Aircraft aircraft, ref FlareEjector.EjectionPoint left, ref FlareEjector.EjectionPoint right, bool __result)
    {
        if (!__result || !ReferenceEquals(left, right) || !enabled() || !states.TryGetValue(aircraft, out State state)) return;
        bool onTheLeft = Across(aircraft, left) < 0f;
        FlareEjector.EjectionPoint other = Innermost(aircraft, state.Ejectors, !onTheLeft);
        if (other == null) return;
        if (onTheLeft) right = other;
        else left = other;
    }

    private static FlareEjector.EjectionPoint Innermost(Aircraft aircraft, List<FlareEjector> ejectors, bool onTheLeft)
    {
        FlareEjector.EjectionPoint best = null;
        float nearest = float.MaxValue;
        foreach (FlareEjector ejector in ejectors)
        {
            if (ejector == null || points(ejector) == null) continue;
            foreach (FlareEjector.EjectionPoint point in points(ejector))
            {
                if (point == null || point.transform == null || point.part == null || point.part.IsDetached()) continue;
                float across = Across(aircraft, point);
                if (across < 0f != onTheLeft || Mathf.Abs(across) >= nearest) continue;
                nearest = Mathf.Abs(across);
                best = point;
            }
        }
        return best;
    }

    private static float Across(Aircraft aircraft, FlareEjector.EjectionPoint point) =>
        aircraft.transform.InverseTransformPoint(point.transform.position).x;
}
