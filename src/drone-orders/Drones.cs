using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;

namespace DroneOrders;

/// <summary>
/// The drones that the C-75 Mothership mod doesn't know: what they are called in the list, and what they cost. The mod keeps
/// a table of its own classes and looks everything up there, so each lookup is answered here when the mod has no answer.
/// </summary>
internal static class Drones
{
    internal const string Hammerhead = "UCAV1", Hydra = "P_MiniDrone1", Kestrel = "kestrel", Vortex = "JP_FQ20_A", Mantis = "MY_MQ53L";

    /// <summary>The heavy wingmen by what they are armed for. No carrier has them, so these names are this plugin's own.</summary>
    internal const string VortexAir = "JP_FQ20_A_A2A", VortexGround = "JP_FQ20_A_A2G", KestrelAir = "kestrel_A2A", KestrelGround = "kestrel_A2G";

    private static readonly Dictionary<string, (string Drone, string Ready)> Heavy = new Dictionary<string, (string, string)>
    {
        [VortexAir] = (Vortex, "Air to air"), [VortexGround] = (Vortex, "Strike"), [KestrelAir] = (Kestrel, "Air to air"), [KestrelGround] = (Kestrel, "Strike")
    };

    /// <summary>In messages between players a drone's kind is a number up to 255. The mod counts its own from 1.</summary>
    internal const int FirstIndex = 64;

    /// <summary>
    /// The key of a weapon option or, for a drone that took off by itself, of the aircraft; and the name in the list.
    /// Players of one game must have the same order.
    /// </summary>
    internal static readonly (string Key, string Name)[] Others =
    {
        ("Aryx_UCAV1_internal_Fighter", "FIGHTER"), ("Aryx_UCAV1_internal_Strike", "STRIKE"), ("Aryx_UCAV1_internal_EWAR", "EWAR"),
        ("baanish_ucav1_karambit6", "SUPPRESSION"), ("P_MiniDrone1_single_A2A", "HYDRA A2A"), ("P_MiniDrone1_single_A2G", "HYDRA A2G"),
        (Hammerhead, "Q-4D"), (Hydra, "HYDRA"), (Kestrel, "KESTREL"), (Vortex, "FQ-20A"), (Raven.Drone, "LASER"),
        (VortexAir, "FQ-20A A2A"), (VortexGround, "FQ-20A A2G"), (KestrelAir, "FQ-106 A2A"), (KestrelGround, "FQ-106 A2G"),
        ("MY_MQ53L_AGM", "MANTIS AGM"), ("MY_MQ53L_AGR", "MANTIS AGR"), (Mantis, "MANTIS")
    };

    /// <summary>Whether this type of aircraft has nobody aboard and is meant to come back.</summary>
    internal static bool Is(UnitDefinition definition) =>
        definition != null && (definition.jsonKey == Hammerhead || definition.jsonKey == Hydra || definition.jsonKey == Kestrel || definition.jsonKey == Vortex || definition.jsonKey == Mantis);

    internal static bool IsHeavy(string kind) => Heavy.ContainsKey(kind);

    /// <summary>What a drone of this kind costs with its weapons, in millions; 0 if nobody knows.</summary>
    internal static float Price(string kind) => (float)price.Invoke(null, new object[] { kind });

    /// <summary>
    /// The weapons of this kind: those of the same drone in the bay of a carrier, or the pack's ready-made loadout for the
    /// job. Null if there are none, or if they are made for other stations.
    /// </summary>
    internal static Loadout Arms(AircraftDefinition drone, string kind)
    {
        Loadout arms = null;
        if (Heavy.TryGetValue(kind, out var heavy))
            arms = Ready(drone, heavy.Ready, kind == VortexAir || kind == KestrelAir);
        else if (Encyclopedia.WeaponLookup.TryGetValue(kind, out WeaponMount rack) && rack != null && rack.prefab != null)
            arms = rack.prefab.GetComponentInChildren<MountedUnit>(true) is MountedUnit aboard && aboard != null ? (Loadout)carried.GetValue(aboard) : null;
        int stations = drone.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets.Length;
        if (arms?.mounts == null || arms.mounts.Count == 0 || arms.mounts.Count > stations)
        {
            string has = string.Join(", ", (drone.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0]).Select(ready => $"{ready?.Name} ({ready?.loadout?.mounts?.Count ?? 0})"));
            Plugin.Log.LogWarning($"No weapons of its own for {kind}, so {drone.unitName} takes a ready-made loadout at random. Found {arms?.mounts?.Count ?? 0} for {stations} stations; it has: {has}.");
            return null;
        }
        Loadout own = arms.Clone();
        while (own.mounts.Count < stations) own.mounts.Add(Loadout.Mount.Empty);
        return own;
    }

    /// <summary>The ready-made loadout of this name, or else the best one for the job: other plugins may name them differently.</summary>
    private static Loadout Ready(AircraftDefinition drone, string name, bool air)
    {
        // Some mods' aircraft, such as the FQ-20A, have none of their own.
        StandardLoadout[] all = (packs?.Invoke(drone) ?? new StandardLoadout[0]).Where(ready => !ready.disabled)
            .Concat(drone.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0]).Where(ready => ready?.loadout?.mounts != null).ToArray();
        StandardLoadout named = all.FirstOrDefault(ready => ready.Name == name);
        return (named ?? all.OrderByDescending(ready => ready.loadout.mounts.Sum(mount => Worth(mount.WeaponMount, air))).FirstOrDefault())?.loadout;
    }

    private static float Worth(WeaponMount mount, bool air) =>
        mount == null || mount.info == null || mount.info.gun ? 0f : mount.ammo * (air ? mount.info.effectiveness.antiAir : mount.info.effectiveness.antiSurface);

    private static MethodInfo price;

    /// <summary>Modpack Balance's ready-made loadouts. Null without that plugin.</summary>
    private static Func<AircraftDefinition, StandardLoadout[]> packs;
    private static FieldInfo carried;

    internal static void Install(Harmony harmony)
    {
        price = Mothership.Method("Hammerheads", "Price");
        carried = AccessTools.DeclaredField(typeof(MountedUnit), "loadout") ?? throw new MissingFieldException("MountedUnit", "loadout");
        MethodInfo made = AccessTools.TypeByName("ModpackBalance.ReadyLoadouts")?.GetMethod("For", new[] { typeof(AircraftDefinition) });
        if (made != null && made.IsStatic && made.ReturnType == typeof(StandardLoadout[]))
            packs = (Func<AircraftDefinition, StandardLoadout[]>)made.CreateDelegate(typeof(Func<AircraftDefinition, StandardLoadout[]>));
        After(harmony, "KeyOf", nameof(AfterKeyOf));
        After(harmony, "IndexOf", nameof(AfterIndexOf));
        After(harmony, "KeyAt", nameof(AfterKeyAt));
        After(harmony, "Price", nameof(AfterPrice));
        After(harmony, "ShortName", nameof(AfterShortName));
    }

    private static void After(Harmony harmony, string method, string ours) =>
        harmony.Patch(Mothership.Method("Hammerheads", method), postfix: new HarmonyMethod(typeof(Drones), ours));

    private static void AfterKeyOf(WeaponInfo info, ref string __result)
    {
        if (__result != "" || info == null) return;
        __result = Others.FirstOrDefault(other => Encyclopedia.WeaponLookup.TryGetValue(other.Key, out WeaponMount mount) && mount != null && mount.info == info).Key ?? "";
    }

    private static void AfterIndexOf(string key, ref int __result)
    {
        if (__result > 0) return;
        int other = Array.FindIndex(Others, kind => kind.Key == key);
        if (other >= 0) __result = FirstIndex + other;
    }

    private static void AfterKeyAt(int index, ref string __result)
    {
        if (index >= FirstIndex && index < FirstIndex + Others.Length) __result = Others[index - FirstIndex].Key;
    }

    private static void AfterPrice(string key, ref float __result)
    {
        if (__result > 0f || !Others.Any(kind => kind.Key == key)) return;
        if (Heavy.TryGetValue(key, out var heavy)) key = heavy.Drone;
        if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) && mount != null && mount.info != null) __result = mount.info.costPerRound;
        else if (Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition aircraft) && aircraft != null) __result = aircraft.value;
    }

    private static void AfterShortName(string key, ref string __result)
    {
        string name = Others.FirstOrDefault(kind => kind.Key == key).Name;
        if (name != null) __result = name;
    }
}
