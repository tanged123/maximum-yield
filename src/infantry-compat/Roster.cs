using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// Which of NO Infantry's units the pack offers, and how much room a squad takes. The mod makes 26 kinds of squad and some
/// field guns and boxes that only its own menus can use. Eight kinds stay; the game hides the rest from its lists itself.
/// </summary>
internal static class Roster
{
    private const string SquadKey = "LEO_INF_", OwnKey = "LEO_";

    /// <summary>
    /// Crouched in two files. The mod gives every squad 4.2 m, the room it takes in the field, and 1.82 m of height. Eight men
    /// must fit each half of the UH-90 Ibis's bay, which is 1.9 m wide, 2.8 m long and 1.8 m high, and the UC-48 Bustard's is 1.7 m high.
    /// </summary>
    private const float PackedWidth = 1.8f, PackedLengthEach = 0.34f, PackedHeight = 1.6f;

    private static readonly HashSet<string> Offered = new(new[]
    {
        "STANDARD_SQUAD", "ASSAULT_SQUAD", "AT_SQUAD", "MANPADS", "MG_TEAM", "GROUND_MORTAR", "RECON", "PARATROOPER",
    }.Select(key => SquadKey + key));

    private static readonly AccessTools.FieldRef<UnitDefinition, bool> Disabled =
        AccessTools.FieldRefAccess<UnitDefinition, bool>("disabled");

    private static bool packed;

    internal static bool IsSquad(UnitDefinition unit) =>
        unit is VehicleDefinition && unit.jsonKey != null && unit.jsonKey.StartsWith(SquadKey, StringComparison.Ordinal);

    internal static void Choose(Harmony harmony, Assembly infantry, bool forAircraft)
    {
        packed = forAircraft;
        harmony.Patch(Patching.Method(Patching.Type(infantry, "Catalog"), "Build"), postfix: Patching.Own(typeof(Roster), nameof(Sort)));
    }

    /// <summary>
    /// The mod's recon drone is an aircraft that only its drone team, its pods or its AI setting can launch. The pack has none
    /// of them, so the encyclopedia, hangars and lists leave it out. It stays registered: the mod's own code counts on it.
    /// </summary>
    internal static void HideDrone(Harmony harmony, Assembly infantry) =>
        harmony.Patch(Patching.Method(Patching.Type(infantry, "ReconDroneAirframe"), "Install"), postfix: Patching.Own(typeof(Roster), nameof(HideAircraft)));

    private static void HideAircraft(Encyclopedia __0)
    {
        foreach (AircraftDefinition aircraft in __0.aircraft)
            if (aircraft?.jsonKey != null && aircraft.jsonKey.StartsWith(OwnKey, StringComparison.Ordinal)) Disabled(aircraft) = true;
    }

    /// <summary>Also runs on later calls, which only put the units back into the game's lists.</summary>
    private static void Sort(Encyclopedia __0)
    {
        foreach (VehicleDefinition unit in __0.vehicles)
        {
            if (unit?.jsonKey == null || !unit.jsonKey.StartsWith(OwnKey, StringComparison.Ordinal)) continue;
            Disabled(unit) = !Offered.Contains(unit.jsonKey);
            if (!packed || Disabled(unit)) continue;
            unit.width = PackedWidth;
            unit.length = PackedLengthEach * unit.manpower;
            unit.height = PackedHeight;
        }
        foreach (BuildingDefinition building in __0.buildings)
            if (building?.jsonKey != null && building.jsonKey.StartsWith(OwnKey, StringComparison.Ordinal)) Disabled(building) = true;
        int found = __0.vehicles.Count(unit => IsSquad(unit) && !Disabled(unit));
        if (found == Offered.Count) Plugin.Log.LogInfo($"{found} kinds of squad on offer");
        else Plugin.Log.LogWarning($"Only {found} of {Offered.Count} kinds of squad are there");
    }
}
