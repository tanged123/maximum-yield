using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AngelFlares;

/// <summary>
/// Keeps the cost of flares down in large battles. Better Flares simulates the smoke of every flare on the map for 20 seconds and
/// lets every flare burn twice as long. Here the player's own flares and all those near the camera keep that. Farther away only a
/// limited number gets it, and the others look and burn as in the game without Better Flares.
/// </summary>
internal static class Sparing
{
    /// <summary>Metres from the camera within which every flare is simulated.</summary>
    internal const float Near = 2000f;
    /// <summary>Metres from the camera beyond which no flare of another aircraft is.</summary>
    internal const float Far = 6000f;
    /// <summary>How many flares between the two may be simulated within <see cref="Window"/>. A salvo has 72.</summary>
    internal const int Most = 100;
    /// <summary>Seconds, as long as the smoke of Better Flares stays.</summary>
    internal const float Window = 20f;
    /// <summary>Seconds for which a decision about an aircraft holds, so that one salvo doesn't get two looks.</summary>
    private const float Holds = 2f;
    private const float LogEvery = 10f;

    private sealed class Choice
    {
        internal float Until = float.NegativeInfinity;
        internal bool Full, Counts;
    }

    private static ConditionalWeakTable<Aircraft, Choice> choices = new ConditionalWeakTable<Aircraft, Choice>();
    private static readonly Queue<float> simulated = new Queue<float>();

    private static AccessTools.FieldRef<IRFlare, float> burnTime;
    private static AccessTools.FieldRef<IRFlare, IRSource> source;
    private static MethodInfo heatOf;
    private static FieldInfo gameBurn, total;
    private static Func<bool> enabled, logging;
    private static ManualLogSource log;

    private static int full, plain, leftOut;
    private static float nextLog, lastLaunch;

    /// <summary>Looks everything up first, so a changed game or mod leaves all of it alone.</summary>
    internal static void Install(Harmony harmony, Assembly betterFlares, ConfigFile settings, Func<bool> on, ManualLogSource to)
    {
        burnTime = AccessTools.FieldRefAccess<IRFlare, float>("burnTime");
        source = AccessTools.FieldRefAccess<IRFlare, IRSource>("IR");

        Type heat = Found.Type(betterFlares, "FlareHeat"), state = Found.Need(heat.GetNestedType("State", AccessTools.all), "State");
        heatOf = Found.Method(heat, "TryGet", typeof(IRSource), state.MakeByRefType());
        gameBurn = Found.Need(AccessTools.DeclaredField(state, "GameBurn"), "GameBurn");
        total = Found.Need(AccessTools.DeclaredField(state, "Total"), "Total");
        ConfigEntryBase debug = Found.Setting(settings, "Advanced", "Debug log");
        logging = () => (bool)debug.BoxedValue;
        enabled = on;
        log = to;

        MethodInfo launched = Found.Method(Found.Type(betterFlares, "FlareLook"), "Launched", typeof(IRFlare), typeof(Aircraft), typeof(Transform)),
            launch = Found.Method(Found.Type(betterFlares, "AngelWingsProgram"), "Launch", typeof(Aircraft), typeof(FlareEjector.EjectionPoint),
                typeof(FlareEjector.EjectionPoint), typeof(FlareEjector.EjectionPoint), typeof(int), typeof(bool));
        harmony.Patch(launched, prefix: new HarmonyMethod(typeof(Sparing), nameof(BeforeLook)));
        harmony.Patch(launch, prefix: new HarmonyMethod(typeof(Sparing), nameof(BeforeShow)));
    }

    /// <summary>A flare has just been launched, and Better Flares is about to take over how it looks.</summary>
    private static bool BeforeLook(IRFlare flare, Aircraft aircraft)
    {
        if (flare == null || !enabled()) return true;
        bool simulate = Simulated(aircraft, flare.transform);
        if (simulate) full++;
        else
        {
            plain++;
            BurnAsInGame(flare);
        }
        Report();
        return simulate;
    }

    /// <summary>The flares of a salvo that are only for show aren't launched at all where they would get the game's look.</summary>
    private static bool BeforeShow(Aircraft aircraft, FlareEjector.EjectionPoint point, bool real)
    {
        if (real || !enabled() || Full(aircraft, point.transform, out _)) return true;
        leftOut++;
        return false;
    }

    private static bool Simulated(Aircraft aircraft, Transform at)
    {
        if (!Full(aircraft, at, out bool counts)) return false;
        if (counts) simulated.Enqueue(Time.timeSinceLevelLoad);
        return true;
    }

    /// <param name="counts">Whether it takes up room in the limit for flares farther away.</param>
    private static bool Full(Aircraft aircraft, Transform at, out bool counts)
    {
        counts = false;
        if (IsOwn(aircraft)) return true;
        float now = Time.timeSinceLevelLoad;
        if (now < lastLaunch) Forget();
        lastLaunch = now;
        if (aircraft == null) return Decide(at, now, out counts);
        Choice choice = choices.GetOrCreateValue(aircraft);
        if (now >= choice.Until)
        {
            choice.Until = now + Holds;
            choice.Full = Decide(at, now, out choice.Counts);
        }
        counts = choice.Counts;
        return choice.Full;
    }

    private static bool IsOwn(Aircraft aircraft) => aircraft != null && GameManager.IsLocalAircraft(aircraft);

    private static bool Decide(Transform at, float now, out bool counts)
    {
        counts = false;
        CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
        if (camera == null) return true;
        float distance = (camera.transform.position - at.position).sqrMagnitude;
        if (distance < Near * Near) return true;
        if (distance > Far * Far) return false;
        while (simulated.Count > 0 && simulated.Peek() <= now - Window) simulated.Dequeue();
        counts = simulated.Count < Most;
        return counts;
    }

    /// <summary>Another mission: its clock starts again at zero.</summary>
    private static void Forget()
    {
        simulated.Clear();
        choices = new ConditionalWeakTable<Aircraft, Choice>();
    }

    /// <summary>
    /// Better Flares has already doubled the burn time. To missiles the flare ends at the game's own time either way, so this only
    /// takes it out of the world sooner. Each flare that burns costs a ray, a light and new smoke in every frame.
    /// </summary>
    private static void BurnAsInGame(IRFlare flare)
    {
        var found = new object[] { source(flare), null };
        if (!(bool)heatOf.Invoke(null, found)) return;
        float seconds = (float)gameBurn.GetValue(found[1]);
        if (!(seconds > 0f) || seconds >= burnTime(flare)) return;
        burnTime(flare) = seconds;
        total.SetValue(found[1], seconds);
    }

    /// <summary>Beside the line that Better Flares writes with its own "Debug log" on.</summary>
    private static void Report()
    {
        float now = Time.timeSinceLevelLoad;
        if (!logging() || now < nextLog && now >= nextLog - LogEvery) return;
        nextLog = now + LogEvery;
        log.LogInfo($"Flares launched since the last line: {full} simulated, {plain} with the game's look, {leftOut} for show left out.");
        full = plain = leftOut = 0;
    }
}
