using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace AerialFleetFixes;

/// <summary>
/// The Aigaion lists its aircraft once, while the game starts. Mods that add theirs later are missing, so this completes the list of each
/// catapult and helipad when somebody first asks for it, by the mod's own rules.
/// </summary>
internal static class Deck
{
    /// <summary>How the mod names its catapults and helipads.</summary>
    internal const string HeloPort = "P1112_SpawnHeloPort", HeloStarboard = "P1112_SpawnHeloStarboard", FixedPort = "P1112_SpawnFixedPort",
        FixedStarboard = "P1112_SpawnFixedStarboard", HeavyCenter = "P1112_SpawnHeavyCenter";

    /// <summary>The mod's limits in metres: what is as wide as the first needs the catapult in the middle, and the second doesn't fit at all.</summary>
    internal const float Heavy = 26f, Widest = 58f;

    private static readonly ConditionalWeakTable<Hangar, object> complete = new ConditionalWeakTable<Hangar, object>();
    private static readonly HashSet<string> logged = new HashSet<string>();
    private static AccessTools.FieldRef<Hangar, AircraftDefinition[]> roster;

    internal static void Install(Harmony harmony)
    {
        roster = AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");
        // Before Airfield Limits and the mod itself, which filter what is there.
        var before = new HarmonyMethod(typeof(Deck), nameof(Complete)) { priority = Priority.First };
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.GetAvailableAircraft)), prefix: before);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)), prefix: before);
    }

    private static void Complete(Hangar __instance)
    {
        if (complete.TryGetValue(__instance, out _)) return;
        complete.Add(__instance, null);
        string place = __instance.name;
        if (!IsPlace(place) || roster(__instance) == null || Encyclopedia.Lookup == null) return;
        try
        {
            AircraftDefinition[] before = roster(__instance);
            List<AircraftDefinition> missing = Encyclopedia.Lookup.Values.OfType<AircraftDefinition>().Distinct()
                .Where(one => !before.Contains(one) && Belongs(one, place)).ToList();
            if (missing.Count > 0) roster(__instance) = before.Concat(missing).ToArray();
            if (logged.Add(place))
                Plugin.Log?.LogInfo($"{place}: {before.Length + missing.Count} aircraft, added {(missing.Count == 0 ? "none" : string.Join(", ", missing.Select(one => one.unitName)))}.");
        }
        catch (Exception e)
        {
            Plugin.Log?.LogError($"{place} keeps the mod's own list: {e}");
        }
    }

    private static bool Belongs(AircraftDefinition aircraft, string place) =>
        aircraft != null && !UnitTables.NotFromDeck.Contains(aircraft.jsonKey) && aircraft.IsAllowed(false) && aircraft.unitPrefab != null
        && aircraft.unitPrefab.TryGetComponent(out Aircraft plane) && Fits(place, aircraft.width, plane.GetControlsFilter() is HeloControlsFilter);

    internal static bool IsPlace(string name) => name is HeloPort or HeloStarboard or FixedPort or FixedStarboard or HeavyCenter;

    internal static bool Fits(string place, float width, bool helicopter) => width <= Widest && place switch
    {
        HeloPort or HeloStarboard => helicopter,
        FixedPort or FixedStarboard => !helicopter && width < Heavy,
        HeavyCenter => !helicopter && width >= Heavy,
        _ => false,
    };
}
