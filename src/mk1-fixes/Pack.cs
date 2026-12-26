using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mk1Fixes;

/// <summary>What the mod changes for every aircraft and pilot in the game, and who may fly the Mk.1.</summary>
internal static class Pack
{
    private static (MethodInfo Target, MethodInfo Patch)[] immunity;
    private static PropertyInfo screen, camera, active;
    private static MethodInfo attach, detach;
    private static bool refused;

    internal static string Find(Assembly mod)
    {
        immunity = new[]
        {
            (AccessTools.DeclaredMethod(typeof(GLOC), nameof(GLOC.SimulateGLOC)), PatchOf(mod, "Patch_Gloc_SimulateGLOC")),
            (AccessTools.DeclaredMethod(typeof(Pilot), nameof(Pilot.TakeGForceDamage)), PatchOf(mod, "Patch_Pilot_TakeGForceDamage"))
        };
        if (immunity.Any(rule => rule.Patch == null)) return "no G force patches";

        Type map = mod.GetType("PWMk1.MFD.Apps.MapMFDRenderer");
        if (map == null) return "no MapMFDRenderer";
        screen = AccessTools.DeclaredProperty(map, "Instance");
        camera = AccessTools.DeclaredProperty(map, "RtCamera");
        active = AccessTools.DeclaredProperty(map, "IsActive");
        attach = AccessTools.DeclaredMethod(map, "AttachMap");
        detach = AccessTools.DeclaredMethod(map, "DetachMap");
        return screen == null || camera?.PropertyType != typeof(Camera) || active?.GetSetMethod(true) == null || attach == null || detach == null
            ? "MapMFDRenderer has changed" : null;
    }

    internal static void Install(Harmony harmony)
    {
        // The Mk.1's pilot felt no G at all, and the check for it failed for everyone while no aircraft was flown.
        foreach ((MethodInfo target, MethodInfo patch) in immunity) harmony.Unpatch(target, patch);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Airbase), nameof(Airbase.TrySpawnAircraft)), prefix: new HarmonyMethod(typeof(Pack), nameof(BeforeTrySpawnAircraft)));

        // The camera for the map in its cockpit drew a picture on every frame, whatever was flown.
        var update = new HarmonyMethod(typeof(Pack), nameof(UpdateCamera));
        harmony.Patch(attach, postfix: update);
        harmony.Patch(detach, postfix: update);
        SceneManager.sceneUnloaded += _ => MapGone();
        SceneManager.sceneLoaded += (_, _) => UpdateCamera();
    }

    private static MethodInfo PatchOf(Assembly mod, string type)
    {
        Type patch = mod.GetType("PWMk1.Scripts." + type);
        return patch == null ? null : AccessTools.DeclaredMethod(patch, "Prefix");
    }

    /// <summary>The mod never notes that a mission ended while the map was in the cockpit, and then wouldn't show it again.</summary>
    private static void MapGone()
    {
        object map = screen.GetValue(null);
        if (map == null) return;
        active.GetSetMethod(true).Invoke(map, new object[] { false });
        UpdateCamera();
    }

    private static void UpdateCamera()
    {
        object map = screen.GetValue(null);
        if (map != null && camera.GetValue(map) is Camera view && view != null) view.enabled = (bool)active.GetValue(map);
    }

    /// <summary>
    /// The Mk.1 has no autopilot, so a computer pilot fails on every frame. Refusing the launch lets the game go on to the
    /// next aircraft in stock.
    /// </summary>
    private static bool BeforeTrySpawnAircraft(NuclearOption.Networking.Player player, AircraftDefinition definition, ref Airbase.TrySpawnResult __result)
    {
        if (player is not null || definition is null || definition.jsonKey != Plugin.Key) return true;
        __result = default;
        if (!refused) Plugin.Log?.LogInfo("Kept the computer from launching a Mk.1: it can only be flown by a player");
        refused = true;
        return false;
    }
}
