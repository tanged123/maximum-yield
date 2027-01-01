using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Drones that a stealth fighter brings along: two light ones or a heavy one, chosen in the hangar like a weapon. They cost
/// what they cost alone, take off from the same airbase after the fighter, and are under its pilot's orders once they fly.
/// </summary>
internal static class Wingmen
{
    /// <summary>The fighters that can bring drones.</summary>
    internal static readonly string[] Leaders = { "F35A_Vector2080" };

    internal const string Station = "Wingmen";
    private const string Prefix = "droneorders_wingmen_";

    /// <summary>What can be chosen. Every player has all of them in this order, also those whose drone isn't installed.</summary>
    internal static readonly (string Drone, int Count, string Name, string Text)[] Choices =
    {
        (Drones.Hammerhead, 2, "Q-4D x2", "Two light drones that take off after you. They attack your targets, protect you or hold an area, as you order."),
        (Drones.Hydra, 2, "FQ-102 x2", "Two small drones that take off after you. They are cheap and short-ranged."),
        (Drones.Vortex, 1, "FQ-20A x1", "One heavy drone that takes off after you, with its own radar and more weapons. It takes no orders while it is jammed."),
        (Drones.Kestrel, 1, "FQ-106 x1", "One fast stealth drone that takes off after you.")
    };

    /// <summary>How likely the computer's fighters bring a light pair from the stock of their side.</summary>
    private const float ComputerShare = 1f / 3f;

    /// <summary>Seconds in which each drone has to get a hangar. After that it is paid back.</summary>
    private const float Patience = 150f;

    /// <summary>The fighter first rolls clear of its hangar. Metres above ground from which a drone listens.</summary>
    private const float FirstAfter = 6f, Every = 1f, Flying = 120f;

    private static readonly List<Party> parties = new List<Party>();
    private static readonly WeaponMount[] mounts = new WeaponMount[Choices.Length];
    private static GameObject shelf;
    private static float next;

    /// <summary>The drone that is asking for a hangar just now, and the fighter it goes with.</summary>
    private static AircraftDefinition asking, askingFor;

    /// <summary>One fighter and the drones that are on their way to it.</summary>
    internal sealed class Party
    {
        internal Aircraft Leader;
        internal AircraftDefinition Drone;
        internal Airbase Base;
        internal int Wanted;
        internal float Since;
        internal bool Paid;

        /// <summary>In a hangar whose doors have to open first.</summary>
        internal readonly List<Hangar> Inside = new List<Hangar>();

        /// <summary>On the ground or climbing.</summary>
        internal readonly List<Aircraft> Rolling = new List<Aircraft>();
    }

    internal static void Install(Harmony harmony)
    {
        HarmonyMethod Ours(string name, int priority = Priority.Normal) => new HarmonyMethod(typeof(Wingmen), name) { priority = priority };
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: Ours(nameof(AfterList), Priority.Last));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: Ours(nameof(BeforeFitting)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.GetCurrentValue)), postfix: Ours(nameof(AfterValue)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons)), postfix: Ours(nameof(AfterChance)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc)), postfix: Ours(nameof(AfterOffer), Priority.Last));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.VetLoadout)), prefix: Ours(nameof(SetPrices)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)), postfix: Ours(nameof(AfterFits)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)), postfix: Ours(nameof(AfterSpawn), Priority.Low));
    }

    // ---------- the choice in the hangar ----------

    private static void AfterList(Encyclopedia __instance)
    {
        try
        {
            foreach (AircraftDefinition leader in __instance.aircraft.Where(aircraft => aircraft != null && Leaders.Contains(aircraft.jsonKey)).ToArray())
                if (leader.unitPrefab != null && leader.unitPrefab.TryGetComponent(out Aircraft prefab) && prefab.weaponManager != null) AddStation(__instance, leader, prefab);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"No drones to bring along: {e}");
        }
    }

    private static void AddStation(Encyclopedia book, AircraftDefinition leader, Aircraft prefab)
    {
        HardpointSet[] stations = prefab.weaponManager.hardpointSets;
        if (stations.Any(station => station != null && station.name == Station)) return;
        UnitPart body = prefab.GetComponentsInChildren<UnitPart>(true).First();
        var place = new GameObject("DroneOrders_wingmen").transform;
        place.SetParent(body.transform, false);
        var point = new Hardpoint { transform = place, part = body, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0], HardpointIndex = -1 };
        var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
        prefab.weaponManager.hardpointSets = stations.Append(new HardpointSet
        {
            name = Station, SymmetryName = "", precludingHardpointSets = new List<byte>(),
            weaponOptions = new List<WeaponMount> { null }.Concat(Choices.Select((_, i) => MountOf(book, i))).ToList(), hardpoints = new List<Hardpoint> { point }
        }).ToArray();
        int length = stations.Length + 1;
        Pad(leader.aircraftParameters.DefaultPlayerLoadout, length);
        foreach (StandardLoadout ready in leader.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0]) Pad(ready?.loadout, length);
        Plugin.Log.LogInfo($"{leader.unitName}: drones to bring along can be chosen.");
    }

    /// <summary>A load that weighs nothing, shows nothing and shoots nothing. It only has a name and a price.</summary>
    private static WeaponMount MountOf(Encyclopedia book, int choice)
    {
        if (mounts[choice] != null) return mounts[choice];
        if (shelf == null)
        {
            shelf = new GameObject("DroneOrders shelf");
            shelf.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(shelf);
        }
        var (drone, count, name, text) = Choices[choice];
        var nothing = new GameObject(Prefix + drone);
        nothing.transform.SetParent(shelf.transform, false);
        WeaponMount mount = ScriptableObject.CreateInstance<WeaponMount>();
        mount.hideFlags = HideFlags.DontUnloadUnusedAsset;
        mount.name = mount.jsonKey = Prefix + drone;
        mount.mountName = name;
        mount.description = text;
        mount.prefab = nothing;
        mount.dontAutomaticallyAddToEncyclopedia = true;
        book.weaponMounts.Add(mount);
        Encyclopedia.WeaponLookup[mount.jsonKey] = mount;
        ((INetworkDefinition)mount).LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(mount);
        return mounts[choice] = mount;
    }

    /// <summary>Loadouts from before this station get an empty entry for it. The game would swap them for the standard one.</summary>
    internal static void Pad(Loadout loadout, int length)
    {
        if (loadout?.mounts == null || loadout.mounts.Count == 0) return;
        while (loadout.mounts.Count < length) loadout.mounts.Add(Loadout.Mount.Empty);
    }

    private static void BeforeFitting(WeaponManager __instance, Aircraft ___aircraft)
    {
        if (___aircraft == null || ___aircraft.loadout == null || !IsLeader(___aircraft)) return;
        if (___aircraft.loadout.mounts.Count == __instance.hardpointSets.Length - 1) Pad(___aircraft.loadout, __instance.hardpointSets.Length);
    }

    private static bool IsLeader(Aircraft aircraft) => aircraft.definition != null && Leaders.Contains(aircraft.definition.jsonKey);

    private static AircraftDefinition Definition(string key) =>
        Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) ? found as AircraftDefinition : null;

    /// <summary>Which choice this is, or -1.</summary>
    internal static int ChoiceOf(WeaponMount mount) => mount == null ? -1 : Array.IndexOf(mounts, mount);

    /// <summary>Prices can change after the start of the game, so they are read whenever somebody looks.</summary>
    private static void SetPrices()
    {
        for (int i = 0; i < mounts.Length; i++)
            if (mounts[i] != null && Definition(Choices[i].Drone) is AircraftDefinition drone) mounts[i].emptyCost = drone.value * Choices[i].Count;
    }

    private static void AfterOffer(FactionHQ hq, List<WeaponMount> outAvailable)
    {
        if (!outAvailable.Any(mount => ChoiceOf(mount) >= 0)) return;
        SetPrices();
        outAvailable.RemoveAll(mount => ChoiceOf(mount) is int choice && choice >= 0
            && (Definition(Choices[choice].Drone) == null || hq != null && hq.restrictedAircraft.Contains(Choices[choice].Drone)));
    }

    /// <summary>The computer doesn't pick a loadout at random with drones that nobody paid for.</summary>
    private static void AfterChance(Loadout __result)
    {
        for (int i = 0; i < __result.mounts.Count; i++)
            if (ChoiceOf(__result.mounts[i].WeaponMount) >= 0) __result.mounts[i] = Loadout.Mount.Empty;
    }

    /// <summary>
    /// The drones are paid for once, when the fighter leaves the hangar, and paid back one by one. So they aren't part of
    /// what a flying fighter is worth: landing or loading weapons again changes nothing.
    /// </summary>
    private static void AfterValue(WeaponManager __instance, Aircraft ___aircraft, ref float __result)
    {
        if (___aircraft == null || !___aircraft.networked || !IsLeader(___aircraft)) return;
        foreach (HardpointSet station in __instance.hardpointSets)
            if (station != null && station.name == Station && ChoiceOf(station.mount.WeaponMount) >= 0) __result -= station.mount.WeaponMount.emptyCost;
    }

    // ---------- taking off ----------

    /// <summary>A drone may leave from any hangar that the fighter could leave from, also where the game doesn't offer it.</summary>
    private static void AfterFits(Hangar __instance, AircraftDefinition definition, ref bool __result)
    {
        if (__result || asking == null || definition != asking) return;
        AircraftDefinition drone = asking;
        asking = null;
        __result = __instance.CanSpawnAircraft(askingFor);
        asking = drone;
    }

    private static void AfterSpawn(Aircraft __result, Player player, Hangar spawningHangar)
    {
        if (__result == null || spawningHangar == null || !Fleet.Host) return;
        try
        {
            foreach (Party party in parties)
            {
                if (party.Drone != __result.definition || !party.Inside.Remove(spawningHangar)) continue;
                party.Rolling.Add(__result);
                return;
            }
            if (IsLeader(__result) && spawningHangar.parentAirbase != null) Bring(__result, player, spawningHangar.parentAirbase);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The drones of {__result.definition.unitName} stay on the ground: {e}");
        }
    }

    private static void Bring(Aircraft leader, Player player, Airbase from)
    {
        HardpointSet[] stations = leader.weaponManager.hardpointSets;
        int station = Array.FindIndex(stations, set => set != null && set.name == Station);
        WeaponMount chosen = station >= 0 && leader.loadout != null && station < leader.loadout.mounts.Count ? leader.loadout.mounts[station].WeaponMount : null;
        int choice = ChoiceOf(chosen);
        bool gift = choice < 0 && player == null && !Tactics.Commanded && UnityEngine.Random.value < ComputerShare;
        if (gift) choice = Array.FindIndex(Choices, light => light.Count > 1 && Stock(leader.NetworkHQ, Definition(light.Drone)) >= light.Count);
        if (choice < 0 || !(Definition(Choices[choice].Drone) is AircraftDefinition drone)) return;
        if (player != null) player.AddAllocation(-drone.value * Choices[choice].Count);
        parties.Add(new Party { Leader = leader, Drone = drone, Base = from, Wanted = Choices[choice].Count, Since = Time.timeSinceLevelLoad, Paid = !gift });
    }

    private static int Stock(FactionHQ side, AircraftDefinition drone) =>
        side != null && drone != null && side.AircraftSupply.TryGetValue(drone, out var stock) ? stock.Count : 0;

    /// <summary>From the plugin's own update, on every machine.</summary>
    internal static void Tick()
    {
        if (parties.Count == 0) return;
        float now = Time.timeSinceLevelLoad;
        if (now < next && now > next - Every - 1f) return;
        next = now + Every;
        for (int i = parties.Count - 1; i >= 0; i--)
        {
            // Another mission has begun.
            if (now < parties[i].Since || ReferenceEquals(parties[i].Leader, null)) { parties.RemoveAt(i); continue; }
            try
            {
                if (!Continue(parties[i], now)) parties.RemoveAt(i);
            }
            catch (Exception e)
            {
                parties.RemoveAt(i);
                Plugin.Log.LogError($"Drones without a leader: {e}");
            }
        }
    }

    /// <summary>False when all its drones are with the fighter or gone.</summary>
    private static bool Continue(Party party, float now)
    {
        bool led = party.Leader != null && !party.Leader.disabled;
        if (party.Wanted > 0 && now - party.Since > FirstAfter)
        {
            bool open = led && party.Base != null && !party.Base.disabled && party.Base.CurrentHQ == party.Leader.NetworkHQ;
            if (!open || now - party.Since > Patience) GiveBack(party);
            else if (Ask(party)) party.Wanted--;
        }
        party.Inside.RemoveAll(hangar => hangar == null);
        for (int i = party.Rolling.Count - 1; i >= 0; i--)
        {
            Aircraft drone = party.Rolling[i];
            bool gone = drone == null || drone.disabled;
            // Without its leader it is one more aircraft of its side.
            if (!gone && led && drone.radarAlt < Flying) continue;
            party.Rolling.RemoveAt(i);
            if (!gone && led) Fleet.Join(drone, party.Leader);
        }
        // A hangar that was destroyed with its doors closed never lets its drone out.
        return party.Wanted > 0 || party.Rolling.Count > 0 || party.Inside.Count > 0 && now - party.Since < Patience * 2f;
    }

    private static bool Ask(Party party)
    {
        FactionHQ side = party.Leader.NetworkHQ;
        StandardLoadout ready = party.Drone.aircraftParameters.GetRandomStandardLoadout(party.Drone, side);
        var paint = new LiveryKey(party.Drone.aircraftParameters.GetRandomLiveryForFaction(side.faction));
        // The game takes one out of the stock of the side. A side that has none gets the one that its pilot paid for.
        bool bought = party.Paid && Stock(side, party.Drone) <= 0;
        foreach (Hangar hangar in party.Base.hangars)
        {
            if (hangar == null || hangar.Disabled) continue;
            asking = party.Drone;
            askingFor = (AircraftDefinition)party.Leader.definition;
            party.Inside.Add(hangar);
            bool allowed = false;
            try
            {
                if (hangar.CanSpawnAircraft(party.Drone))
                {
                    if (bought) side.AddSupplyUnit(party.Drone, 1);
                    allowed = hangar.TrySpawnAircraft(null, party.Drone, paint, ready?.loadout, null, ready?.FuelRatio ?? party.Drone.aircraftParameters.DefaultFuelLevel).Allowed;
                }
            }
            finally
            {
                asking = null;
                // It has already appeared from a hangar without doors, and was then taken off this list.
                if (!allowed) party.Inside.Remove(hangar);
            }
            if (allowed) return true;
        }
        return false;
    }

    private static void GiveBack(Party party)
    {
        int left = party.Wanted;
        party.Wanted = 0;
        Player player = party.Leader != null ? party.Leader.Player : null;
        if (!party.Paid || player == null) return;
        float money = left * party.Drone.value;
        player.AddAllocation(money);
        Fleet.Report(Fleet.Make(party.Leader), $"No hangar free for {(left == 1 ? "a wingman" : left + " wingmen")}, {UnitConverter.ValueReading(money)} back");
    }

    /// <summary>A drone that is still on its way to its fighter.</summary>
    internal static bool IsComing(Aircraft aircraft) => aircraft != null && parties.Any(party => party.Rolling.Contains(aircraft));
}
