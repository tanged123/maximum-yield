using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace AirfieldLimits;

/// <summary>
/// Lets the B-52J spawn inside the large hangar, the C-75's, where <see cref="Guests"/> gives it a place. It is 56 m wide and 12 m tall, and the large hangar's door 80 x 20 m. Its mod knows only the medium hangar,
/// where it is too big, so it makes the bomber appear on the ground outside.
/// </summary>
internal static class LargeHangar
{
    private const string OutsideSpawn = "B52Systems.OutsideSpawn";

    /// <summary>
    /// The B-52J's mod replaces the game's way of spawning it, in every hangar. This skips that in the large hangar. It
    /// runs once all mods have started, because the mod can load after this plugin.
    /// </summary>
    internal static bool Install(Harmony harmony)
    {
        MethodInfo prefix = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => assembly.GetName().Name == "B52Systems")
            .Select(assembly => assembly.GetType(OutsideSpawn)).Where(type => type != null)
            .Select(type => AccessTools.DeclaredMethod(type, "Prefix")).FirstOrDefault();
        if (prefix == null || prefix.ReturnType != typeof(bool)) return false;
        harmony.Patch(prefix, new HarmonyMethod(typeof(LargeHangar), nameof(SpawnInside)));
        return true;
    }

    /// <summary>A Harmony prefix that returns true lets the game's own method run, which spawns it inside.</summary>
    private static bool SpawnInside(Hangar __0, ref bool __result)
    {
        if (!Plugin.TakesC75(__0)) return true;
        __result = true;
        return false;
    }
}
