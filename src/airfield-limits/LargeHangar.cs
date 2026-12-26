using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace AirfieldLimits;

/// <summary>
/// Gives aircraft that their mod only puts in the medium hangar a place in the large one, the C-75's, if they fit in it.
/// The B-52J is 56 m wide and 12 m tall, and the large hangar's door 80 x 20 m. Its mod knows only the medium hangar,
/// where it is too big, so it makes the bomber appear on the ground outside.
/// </summary>
internal static class LargeHangar
{
    private const string OutsideSpawn = "B52Systems.OutsideSpawn";

    /// <summary>Puts them on the hangar's own list, once. Later questions find them there.</summary>
    internal static AircraftDefinition[] WithGuests(AircraftDefinition[] roster)
    {
        foreach (string key in AirfieldRules.LargeHangarOnly)
        {
            if (Array.Exists(roster, aircraft => aircraft != null && aircraft.jsonKey == key)) continue;
            if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition unit)
                && unit is AircraftDefinition guest)
                roster = roster.Append(guest).ToArray();
        }
        return roster;
    }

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
