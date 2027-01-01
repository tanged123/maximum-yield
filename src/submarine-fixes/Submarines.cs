using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// Which submarines a mission has, and who sails them. The pack sends out two a side near airbases in every mission, which
/// stay away here unless a setting asks for them. One from a mission file would come up to the surface and lie there,
/// because nobody steers it, so it gets a crew.
/// </summary>
internal static class Submarines
{
    /// <summary>The start of the unit key of every submarine in the pack.</summary>
    private const string KeyPrefix = "LVT_";

    /// <summary>The submarines of the mod Undertow, which are ships to the game.</summary>
    private static readonly string[] UndertowKeys = { "UT_Murmur", "UT_Scylla", "UT_Warden", "UT_Maelstrom", "UT_K99B" };

    /// <summary>A boat whose deck starts at least this far down, in metres, is meant to start submerged.</summary>
    private const float SubmergedDepth = 10f;

    private static Type controller, captain;
    private static FieldInfo captainField, deckHeight, broughtUp;
    private static MethodInfo takeCommand;

    /// <summary>Returns what is missing in the pack, or null when everything was found. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        controller = mod.GetType("Akula941.SubController");
        captain = mod.GetType("Akula941.SubAIController");
        Type director = mod.GetType("Akula941.FactionSubDirector");
        if (controller == null || captain == null || director == null) return "no submarine classes";

        captainField = AccessTools.DeclaredField(controller, "ai");
        deckHeight = AccessTools.DeclaredField(controller, "deckY");
        broughtUp = AccessTools.DeclaredField(controller, "spawnSnapped");
        takeCommand = AccessTools.DeclaredMethod(captain, "Bind", new[] { controller, typeof(FactionHQ), typeof(GlobalPosition) });
        MethodInfo launchPair = AccessTools.DeclaredMethod(director, "SpawnPairForFaction");
        if (captainField?.FieldType != captain) return "no SubController.ai";
        if (deckHeight?.FieldType != typeof(float)) return "no SubController.deckY";
        if (broughtUp?.FieldType != typeof(bool)) return "no SubController.spawnSnapped";
        if (takeCommand == null) return "no SubAIController.Bind";
        if (launchPair == null) return "no FactionSubDirector.SpawnPairForFaction";

        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), "TrySpawnAircraft",
                new[] { typeof(SavedAircraft), typeof(Player), typeof(Aircraft).MakeByRefType() }),
            postfix: new HarmonyMethod(typeof(Submarines), nameof(AfterMissionAircraft)));
        harmony.Patch(launchPair, prefix: new HarmonyMethod(typeof(Submarines), nameof(BeforeLaunchPair)));
        return null;
    }

    private static void AfterMissionAircraft(SavedAircraft savedAircraft, Player player, Aircraft spawnedAircraft)
    {
        if (player != null || spawnedAircraft == null || !IsSubmarine(savedAircraft)) return;
        Component boat = spawnedAircraft.GetComponent(controller);
        if (boat == null || spawnedAircraft.GetComponent(captain) != null) return;

        // The pack moves every new boat to the surface once. Telling it that this is done keeps a deep one hidden.
        bool submerged = StartsSubmerged(boat.transform.position.y, (float)deckHeight.GetValue(boat), Datum.LocalSeaY);
        if (submerged) broughtUp.SetValue(boat, true);

        Component crew = spawnedAircraft.gameObject.AddComponent(captain);
        captainField.SetValue(boat, crew);
        takeCommand.Invoke(crew, new object[] { boat, spawnedAircraft.NetworkHQ, savedAircraft.globalPosition });
        if (crew.GetComponent<Ears>() == null) spawnedAircraft.gameObject.AddComponent<Ears>();
        Plugin.Log?.LogInfo($"{savedAircraft.UniqueName} has a crew and starts {(submerged ? "submerged" : "on the surface")}");
    }

    internal static bool StartsSubmerged(float height, float deck, float sea) => height + deck < sea - SubmergedDepth;

    private static bool BeforeLaunchPair()
    {
        if (PackMayLaunch(Plugin.PackBoats?.Value ?? false, MissionManager.CurrentMission)) return true;
        Plugin.Log?.LogInfo("The Submarine Pack's own boats stay out of this mission");
        return false;
    }

    /// <summary>
    /// Whether the pack sends out boats of its own. Even with the setting on, a mission with submarines decides how many
    /// there are.
    /// </summary>
    internal static bool PackMayLaunch(bool wanted, Mission mission) => wanted && !HasSubmarines(mission);

    internal static bool HasSubmarines(Mission mission) =>
        mission?.aircraft != null && mission.aircraft.Any(IsSubmarine) || mission?.ships != null && mission.ships.Any(IsUndertowSubmarine);

    /// <summary>Whether a unit is one of the pack's submarines, which are aircraft to the game.</summary>
    internal static bool IsSubmarine(Unit unit) => unit is Aircraft && IsSubmarineKey(unit.definition?.jsonKey);

    /// <summary>Whether a ship type is one of Undertow's submarines.</summary>
    internal static bool IsUndertowKey(string key) => UndertowKeys.Contains(key);

    private static bool IsSubmarineKey(string key) => key != null && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    private static bool IsUndertowSubmarine(SavedShip ship) => ship != null && IsUndertowKey(ship.type);

    private static bool IsSubmarine(SavedAircraft aircraft) => IsSubmarineKey(aircraft?.type);
}
