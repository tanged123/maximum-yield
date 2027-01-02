using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace AirfieldLimits;

/// <summary>
/// Keeps modded aircraft out of airfields that are too small for them, and land-based ones off ships, for players and the
/// AI alike. The rules are in <see cref="AirfieldRules"/> and <see cref="CarrierRules"/>.
/// </summary>
[BepInPlugin("tanged123.airfieldlimits", "Airfield Limits", "1.4.3")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string C75 = "CargoJet1";

    private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Roster =
        AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

    private static readonly ConditionalWeakTable<AircraftDefinition, object> helicopters = new ConditionalWeakTable<AircraftDefinition, object>();
    private static ConditionalWeakTable<Hangar, Filtered> filtered = new ConditionalWeakTable<Hangar, Filtered>();
    private static readonly HashSet<string> reported = new HashSet<string>();
    private static Settings settings = new Settings();
    private static ManualLogSource log;

    /// <summary>The last list a hangar gave, and that list without the aircraft that don't fit.</summary>
    private sealed class Filtered
    {
        internal AircraftDefinition[] Source, Result;
        internal float Length, Width;
        internal bool Free;
    }

    internal sealed class Settings
    {
        internal bool Airfields = true, Carriers = true;
        internal HashSet<string> AnyAirfield = new HashSet<string>(), OnShips = new HashSet<string>(),
            OffShips = new HashSet<string>(), FreeMissions = new HashSet<string>();
    }

    private void Awake()
    {
        log = Logger;
        ConfigEntry<bool> on = Config.Bind("Airfield Limits", "Enabled", true,
            "Modded aircraft can only fly from airfields whose runway and hangar are big enough, and helicopters only from helipads. The game's own aircraft and ships are not affected.");
        ConfigEntry<string> free = Config.Bind("Airfield Limits", "Exempt", "",
            "Aircraft that may fly from anywhere their mod allows, by key, separated by commas. Example: C31F_Transport");
        ConfigEntry<bool> carriers = Config.Bind("Carriers", "Enabled", true,
            "Modded aircraft need a tail hook to fly from ships, and land-based ones can't. The game's own aircraft, helicopters, vertical landers and the flying Aigaion are not affected.");
        ConfigEntry<string> onShips = Config.Bind("Carriers", "Also Allow", "",
            "Aircraft that may fly from any ship their mod allows, by key, separated by commas. Example: F15EX_MTD");
        ConfigEntry<string> offShips = Config.Bind("Carriers", "Also Keep Off", "",
            "Modded aircraft to keep off ships although they have a tail hook, by key, separated by commas. Example: NukeOps_Huntsmen");
        ConfigEntry<string> missions = Config.Bind("Carriers", "Anything Goes In", "Modpack Test Range",
            "Missions in which every aircraft may fly from ships, by name, separated by commas. Missions whose names only start with it count too.");
        void Apply() => Configure(new Settings
        {
            Airfields = on.Value, AnyAirfield = Parse(free.Value), Carriers = carriers.Value,
            OnShips = Parse(onShips.Value), OffShips = Parse(offShips.Value), FreeMissions = Parse(missions.Value),
        });
        Config.SettingChanged += (_, _) => Apply();
        Apply();
        Install(new Harmony(Info.Metadata.GUID));
        Logger.LogInfo($"Ready: airfields {(on.Value ? "on" : "off")}, carriers {(carriers.Value ? "on" : "off")}");
    }

    internal static HashSet<string> Parse(string list) =>
        new HashSet<string>(list.Split(',').Select(entry => entry.Trim()).Where(entry => entry.Length > 0));

    internal static void Configure(Settings changed)
    {
        settings = changed;
        filtered = new ConditionalWeakTable<Hangar, Filtered>();
    }

    /// <summary>
    /// Many mods add their aircraft to a hangar's list again whenever it is asked for, so taking them out of the list
    /// doesn't last. The answers are filtered instead, after everyone else.
    /// </summary>
    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.GetAvailableAircraft)),
            prefix: new HarmonyMethod(typeof(Plugin), nameof(AddGuests)),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterGetAvailableAircraft), null) { priority = Priority.Last });
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)),
            prefix: new HarmonyMethod(typeof(Plugin), nameof(AddGuests)),
            postfix: new HarmonyMethod(typeof(Plugin), nameof(AfterCanSpawnAircraft), null) { priority = Priority.Last });
    }

    private void Start()
    {
        if (LargeHangar.Install(new Harmony(Info.Metadata.GUID))) Logger.LogInfo("The B-52J spawns inside the large hangar");
    }

    private static void AddGuests(Hangar __instance)
    {
        AircraftDefinition[] roster = Roster(__instance);
        if (roster == null) return;
        AircraftDefinition[] complete = TakesC75(__instance) ? Guests.Add(roster, UnitTables.LargeHangarOnly)
            : IsHelipad(roster) && __instance.parentAirbase != null && !__instance.parentAirbase.TryGetAttachedUnit(out _)
                ? Guests.Add(roster, UnitTables.HelipadOnly) : roster;
        if (!ReferenceEquals(roster, complete)) Roster(__instance) = complete;
    }

    /// <summary>What the hangar page offers.</summary>
    private static void AfterGetAvailableAircraft(Hangar __instance, ref AircraftDefinition[] __result)
    {
        if (__result == null || __result.Length == 0 || __instance.parentAirbase == null) return;
        Strip total = Total(__instance.parentAirbase);
        bool free = InFreeMission();
        Filtered entry = filtered.GetOrCreateValue(__instance);
        if (!ReferenceEquals(entry.Source, __result) || entry.Length != total.Length || entry.Width != total.Width
            || entry.Free != free)
        {
            entry.Source = __result;
            entry.Length = total.Length;
            entry.Width = total.Width;
            entry.Free = free;
            entry.Result = Array.FindAll(__result, aircraft => Allows(__instance, aircraft));
            if (entry.Result.Length == __result.Length) entry.Result = __result;
        }
        __result = entry.Result;
    }

    /// <summary>What lets a player or the AI take off. The server asks this again when it spawns the aircraft.</summary>
    private static void AfterCanSpawnAircraft(Hangar __instance, AircraftDefinition definition, ref bool __result)
    {
        if (__result && !Allows(__instance, definition)) __result = false;
    }

    /// <summary>
    /// Whether the rules let an aircraft fly from a hangar. It doesn't tell whether the hangar offers it. Cheap, so mods
    /// that choose an aircraft can ask before they try to launch it.
    /// </summary>
    public static bool Allows(Hangar hangar, AircraftDefinition aircraft)
    {
        if (hangar == null || hangar.parentAirbase == null || aircraft == null || aircraft.aircraftParameters == null) return true;
        var airframe = new Airframe(aircraft.jsonKey, aircraft.width, aircraft.aircraftParameters.takeoffDistance,
            aircraft.aircraftParameters.verticalLanding, aircraft.length);
        if (!AirfieldRules.IsModded(airframe)) return true;
        bool needsHelipad = UnitTables.HelipadOnly.Contains(airframe.Key) || IsHelicopter(aircraft);
        bool isShip = hangar.parentAirbase.TryGetAttachedUnit(out Unit ship);
        bool isHelipad = IsHelipad(Roster(hangar));
        string reason = isShip ? (needsHelipad || !AirfieldRules.IsJudged(airframe) ? null : RefuseShip(ship, aircraft, airframe))
            : !settings.Airfields || settings.AnyAirfield.Contains(airframe.Key) ? null
            : needsHelipad ? (isHelipad ? null : "needs a helipad")
            : (isHelipad ? null : AirfieldRules.RefuseHangar(airframe, HangarKey(hangar)))
                ?? AirfieldRules.Refuse(airframe, Runways(hangar.parentAirbase), TakesC75(hangar));
        if (reason == null) return true;
        Report(hangar.parentAirbase, aircraft, reason);
        return false;
    }

    private static bool IsHelipad(AircraftDefinition[] roster) =>
        roster != null && Array.Exists(roster, aircraft => aircraft != null && AirfieldRules.IsVanillaHelicopter(aircraft.jsonKey));

    /// <summary>
    /// The key of the building that the hangar is, such as "shelter1". On the Kaizen map such a building puts its aircraft on a pad
    /// and offers helicopters too, so it counts as a helipad and its size doesn't matter.
    /// </summary>
    private static string HangarKey(Hangar hangar) =>
        hangar.attachedUnit != null && hangar.attachedUnit.definition != null ? hangar.attachedUnit.definition.jsonKey : null;

    /// <summary>Whether its pilot lifts off on the spot. Tiltrotors and jets that land vertically can also taxi out.</summary>
    private static bool IsHelicopter(AircraftDefinition definition) => (bool)helicopters.GetValue(definition, d =>
        d.unitPrefab != null && d.unitPrefab.TryGetComponent(out Aircraft body) && body.pilots != null && body.pilots.Length > 0
        && body.pilots[0] != null && body.pilots[0].pilotType == Pilot.PilotType.Helo);

    private static string RefuseShip(Unit ship, AircraftDefinition aircraft, Airframe airframe)
    {
        if (!settings.Carriers || settings.OnShips.Contains(airframe.Key) || InFreeMission()) return null;
        if (ship.definition != null && ship.definition.jsonKey == CarrierRules.FlyingCarrier) return null;
        if (settings.OffShips.Contains(airframe.Key)) return "is kept off ships in the settings";
        return CarrierRules.Refuse(airframe, HasTailHook(aircraft));
    }

    private static bool InFreeMission()
    {
        string mission = MissionManager.CurrentMission?.Name;
        return mission != null && settings.FreeMissions.Any(free => mission.StartsWith(free, StringComparison.Ordinal));
    }

    /// <summary>Whether a tail hook can be selected for the aircraft, as the game's own carrier jets have it.</summary>
    private static bool HasTailHook(AircraftDefinition aircraft)
    {
        if (aircraft.unitPrefab == null || !aircraft.unitPrefab.TryGetComponent(out Aircraft body)) return false;
        HardpointSet[] stations = body.weaponManager != null ? body.weaponManager.hardpointSets : null;
        return stations != null && Array.Exists(stations, station => station?.weaponOptions != null
            && station.weaponOptions.Exists(weapon => weapon != null && weapon.tailHook));
    }

    internal static bool TakesC75(Hangar hangar)
    {
        AircraftDefinition[] roster = Roster(hangar);
        return roster != null && Array.Exists(roster, aircraft => aircraft != null && aircraft.jsonKey == C75);
    }

    private static List<Strip> Runways(Airbase airbase)
    {
        var strips = new List<Strip>();
        if (airbase.runways == null) return strips;
        foreach (Airbase.Runway runway in airbase.runways)
            if (runway != null && runway.Takeoff) strips.Add(new Strip(runway.Length, runway.GetWidth()));
        return strips;
    }

    /// <summary>All take-off runways together, to notice when they change. A mission can replace them after the hangars are up.</summary>
    private static Strip Total(Airbase airbase)
    {
        float length = 0f, width = 0f;
        foreach (Airbase.Runway runway in airbase.runways ?? Array.Empty<Airbase.Runway>())
        {
            if (runway == null || !runway.Takeoff) continue;
            length += runway.Length;
            width += runway.GetWidth();
        }
        return new Strip(length, width);
    }

    private static void Report(Airbase airbase, AircraftDefinition aircraft, string reason)
    {
        string place = airbase.SavedAirbase?.DisplayName ?? "an airbase";
        if (reported.Add(place + "|" + aircraft.jsonKey + "|" + reason))
            log?.LogInfo($"{place}: {aircraft.unitName} {reason}");
    }
}
