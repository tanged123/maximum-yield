using System;
using System.Reflection;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// Leaves out NO Infantry's own transports: it adds cargo bays to some aircraft and squads, boats, drones and supply gliders
/// to their weapons, which the cargo panel, the ready-made loadouts and the AI don't know. <see cref="Cargo"/> does it the
/// game's way instead.
/// It also takes any aircraft with "Ibis" in its name for the game's Ibis.
/// </summary>
internal static class Aircraft
{
    private const string OwnKey = "LEO_";

    internal static void LeaveOut(Harmony harmony, Assembly infantry)
    {
        HarmonyMethod skip = Patching.Own(typeof(Patching), nameof(Patching.Skip));
        harmony.Patch(Patching.Method(Patching.Type(infantry, "Transport"), "Supported"), Patching.Own(typeof(Aircraft), nameof(No)));
        foreach ((string type, string method) in new[]
                 {
                     ("Catalog", "InjectTransport"), ("ChimeraCompatibility", "Tick"), ("PrimroseCompatibility", "Tick"),
                     ("CompactAirTransport", "Tick"), ("KarTransport", "Tick"), ("Rhib", "Register"),
                     ("ReconDroneRack", "RegisterCarriers"),
                 })
            harmony.Patch(Patching.Method(Patching.Type(infantry, type), method), skip);

        // Seats in the Goliath, the Super Ibis and the Behemoth. Older versions have none.
        if (infantry.GetType("NOInfantry.Squads.HelicopterTransport") is { } helicopters)
            harmony.Patch(Patching.Method(helicopters, "Tick"), skip);

        // This one also makes the glider itself, which other parts of the mod count on.
        harmony.Patch(Patching.Method(Patching.Type(infantry, "SupplyGlideStore"), "Install"),
            postfix: Patching.Own(typeof(Aircraft), nameof(TakeOff)));
    }

    private static bool No(out bool __result) => __result = false;

    private static void TakeOff(Encyclopedia __0)
    {
        foreach (AircraftDefinition definition in __0.aircraft)
        {
            if (definition?.unitPrefab == null || !definition.unitPrefab.TryGetComponent(out global::Aircraft aircraft)
                || aircraft.weaponManager?.hardpointSets == null) continue;
            foreach (HardpointSet station in aircraft.weaponManager.hardpointSets)
                station.weaponOptions?.RemoveAll(IsInfantrys);
        }
    }

    private static bool IsInfantrys(WeaponMount mount) =>
        mount != null && mount.jsonKey != null && mount.jsonKey.StartsWith(OwnKey, StringComparison.Ordinal);
}
