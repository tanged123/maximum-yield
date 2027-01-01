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
    /// <summary>
    /// The fighters that can bring drones: the fifth and sixth generation, the superplanes, and a few modern older ones. True: also
    /// one heavy drone. The others only bring two light ones. A key that isn't installed does nothing.
    /// </summary>
    internal static readonly Dictionary<string, bool> Leaders = new Dictionary<string, bool>
    {
        ["F35A_Vector2080"] = true, ["F35C_LightningII"] = true, ["Aryx_F22E_StrikeRaptor"] = true, ["AC7_YF23_BlackWidowII"] = true,
        ["SmallFighter1"] = true, ["JP_FS20_CTOL"] = true, ["JP_FS20_E"] = true, ["JP_EF20_G"] = true,
        ["Multirole1"] = true, ["JP_KR67_B"] = true, ["JP_KRB67_A"] = true, ["JP_KR67_X2"] = true, ["PALA_KR44_Revenant"] = true,
        ["P_Trisurface1"] = true, ["Su57_Felon"] = true, ["J20_NativeMinimum"] = true, ["Eroge_J36_Yulong"] = true, ["Aryx_Interceptor1"] = true,
        ["ASFX_ShindenII"] = true, ["EA36_AC8"] = true, ["NukeOps_Huntsmen"] = true,
        // superplanes
        ["CFA44_Nosferatu"] = true, ["X02S_StrikeWyvern"] = true, ["ADA01B_Adler"] = true, ["ADF01_FALKEN"] = true, ["XFA27_Scarface"] = true,
        ["ADFX02_Morgan"] = true, ["XFA33B_Fenrir"] = true, ["MY_FR88_Peregrine"] = true,
        // a cheap one, and the most modern of the fourth generation
        ["Fighter1"] = false, ["F15EX_MTD"] = false, ["RafaleM_AC8"] = false, ["JAS39E_Gripen"] = false, ["Su35S"] = false,
        ["J16_StrikeFlanker"] = false, ["Su47_Berkut"] = false
    };

    /// <summary>
    /// Fighters that get no station, so only aces bring drones with them. The J-20A's own plugins want exactly its six stations
    /// and refuse to start with one more.
    /// </summary>
    internal static readonly HashSet<string> WithoutStation = new HashSet<string> { "J20_NativeMinimum" };

    internal const string Station = "Wingmen";
    private const string Prefix = "droneorders_wingmen_";

    /// <summary>The game can't send a loadout with more stations.</summary>
    private const int MostStations = Loadout.MAX_MOUNTS;

    /// <summary>
    /// What can be chosen, named like the drones in the bays of the big carriers. Kind: the weapon option of a carrier whose
    /// drone has the same weapons, or one of <see cref="Drones.Heavy"/>. Every player has all of them in this order, also
    /// those whose drone isn't installed.
    /// </summary>
    internal static readonly (string Drone, string Kind, int Count, string Name, string Text)[] Choices =
    {
        (Drones.Hammerhead, "Msp_UCAV1_Interceptor", 2, "Q-4D (Interceptor) x2", "Two light drones that take off after you, each with four AAM-32 for aircraft up to 55 km away."),
        (Drones.Hammerhead, "Msp_UCAV1_GroundStrike", 2, "Q-4D (Strike) x2", "Two light drones that take off after you, each with two 250 kg glide bombs and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_RadarHunter", 2, "Q-4D (Radar Hunter) x2", "Two light drones that take off after you, each with two ARAD-58 for radars and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_ShipKiller", 2, "Q-4D (Ship Killer) x2", "Two light drones that take off after you, each with four AGM-59 anti-ship missiles."),
        (Drones.Hammerhead, "Msp_UCAV1_Jammer", 2, "Q-4D (Jammer) x2", "Two light drones that take off after you, each with two radar jammers and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_Guardian", 2, "Q-4D (Guardian) x2", "Two light drones that take off after you, each with two lasers against missiles and two infrared missiles."),
        (Drones.Hydra, "P_MiniDrone1_single_A2A", 2, "FQ-102 (A2A) x2", "Two small drones that take off after you, armed for aircraft. Cheap and short-ranged."),
        (Drones.Hydra, "P_MiniDrone1_single_A2G", 2, "FQ-102 (A2G) x2", "Two small drones that take off after you, armed for ground targets. Cheap and short-ranged."),
        (Drones.Vortex, Drones.VortexAir, 1, "FQ-20A (A2A) x1", "One heavy drone that takes off after you, with its own radar, armed for aircraft. It takes no orders while it is jammed."),
        (Drones.Vortex, Drones.VortexGround, 1, "FQ-20A (A2G) x1", "One heavy drone that takes off after you, with its own radar, armed for ground targets. It takes no orders while it is jammed."),
        (Drones.Kestrel, Drones.KestrelAir, 1, "FQ-106 (A2A) x1", "One fast stealth drone that takes off after you, armed for aircraft."),
        (Drones.Kestrel, Drones.KestrelGround, 1, "FQ-106 (A2G) x1", "One fast stealth drone that takes off after you, armed for ground targets.")
    };

    /// <summary>
    /// How likely a fighter of the computer brings a light pair from the stock of its side, and how many such drones a side
    /// has at once. More would fill the sky and cost frames.
    /// </summary>
    private const float ComputerShare = 1f / 4f;
    internal const int ComputerMost = 4;

    /// <summary>Seconds in which each drone has to get a hangar. After that it is paid back.</summary>
    private const float Patience = 150f;

    /// <summary>The fighter first rolls clear of its hangar. Metres above ground from which a drone listens.</summary>
    private const float FirstAfter = 6f, Every = 1f, Flying = 120f;

    /// <summary>Seconds without a hangar after which the pilot is told, and how often a base may refuse before it counts as a no.</summary>
    private const float Word = 20f;
    private const int Refusals = 5;

    /// <summary>Mods finish some aircraft shortly after the game's list, and one cuts its stations back. Seconds to look again.</summary>
    private const int Looks = 30;

    private static readonly List<Party> parties = new List<Party>();
    private static readonly WeaponMount[] mounts = new WeaponMount[Choices.Length];
    private static GameObject shelf;
    private static readonly Dictionary<string, HardpointSet> added = new Dictionary<string, HardpointSet>();
    private static readonly List<Aircraft> gifts = new List<Aircraft>();
    private static Encyclopedia list;
    private static float next, nextLook;
    private static int looks;

    /// <summary>The drone that is asking for a hangar just now, and the fighter it goes with.</summary>
    private static AircraftDefinition asking, askingFor;

    /// <summary>One fighter and the drones that are on their way to it.</summary>
    internal sealed class Party
    {
        internal Aircraft Leader;
        internal AircraftDefinition Drone;
        internal Airbase Base;
        internal int Choice, Wanted, Refused;
        internal float Since;
        internal bool Paid, Told;

        /// <summary>In a hangar whose doors have to open first.</summary>
        internal readonly List<Hangar> Inside = new List<Hangar>();

        /// <summary>On the ground or climbing.</summary>
        internal readonly List<Aircraft> Rolling = new List<Aircraft>();
    }

    internal static void Install(Harmony harmony)
    {
        HarmonyMethod Ours(string name, int priority = Priority.Normal) => new HarmonyMethod(typeof(Wingmen), name) { priority = priority };
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: Ours(nameof(AfterList), LastOfAll));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: Ours(nameof(BeforeFitting), Priority.First));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.GetCurrentValue)), postfix: Ours(nameof(AfterValue)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons)), postfix: Ours(nameof(AfterChance)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc)), postfix: Ours(nameof(AfterOffer), Priority.Last));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.VetLoadout)), prefix: Ours(nameof(SetPrices)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Hangar), nameof(Hangar.CanSpawnAircraft)), postfix: Ours(nameof(AfterFits)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Spawner), nameof(Spawner.SpawnAircraft)), postfix: Ours(nameof(AfterSpawn), Priority.Low));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(SavedLoadout), nameof(SavedLoadout.CreateLoadout), new[] { typeof(WeaponManager) }), prefix: Ours(nameof(BeforeReading), Priority.First));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(PylonIndicator), "Start"), prefix: Ours(nameof(HideFromHud), Priority.First), finalizer: Ours(nameof(ShowAgain)));
        OtherMods(harmony);
    }

    // ---------- other mods' rules about their own aircraft ----------

    private const string VariantRule = "JpT.NuclearOption.VortexConventional.Fs20VariantAvailability";

    /// <summary>After every other mod that changes stations there.</summary>
    private const int LastOfAll = -1000;

    private static void OtherMods(Harmony harmony)
    {
        HarmonyMethod Ours(string name) => new HarmonyMethod(typeof(Wingmen), name) { priority = Priority.First };
        // The pack hides the FQ-20A in the hangar, and then the Vortex mod refuses it everywhere, without a word.
        if (AccessTools.TypeByName(VariantRule) is Type rule)
            harmony.Patch(AccessTools.DeclaredMethod(rule, "Selectable") ?? throw new MissingMethodException(VariantRule, "Selectable"), postfix: new HarmonyMethod(typeof(Wingmen), nameof(AfterVariantRule)));
        // The J-36's stores page only works with exactly its own stations.
        if (AccessTools.TypeByName("J36MfdStores") is Type page && AccessTools.DeclaredMethod(page, "Refresh") is System.Reflection.MethodInfo refresh)
            harmony.Patch(refresh, prefix: Ours(nameof(HideFrom)), finalizer: new HarmonyMethod(typeof(Wingmen), nameof(ShowAgain)));
        // The KR-67-X2 is known by its last station, the pair of pylons it adds, and gets its weapons for it there.
        if (AccessTools.TypeByName("JpT.NuclearOption.Kr67Family.Krb67aStores") is Type wings && AccessTools.DeclaredMethod(wings, "RefreshWingOptions") is System.Reflection.MethodInfo options)
            harmony.Patch(options, prefix: Ours(nameof(HideFromStores)), finalizer: new HarmonyMethod(typeof(Wingmen), nameof(ShowAgain)));
        // The CFA-44 takes a loadout with one station less for one from its first versions, and mixes it up.
        if (AccessTools.TypeByName("Cfa44.CfaOuterStores") is Type stores && AccessTools.DeclaredMethod(stores, "Upgrade") is System.Reflection.MethodInfo upgrade)
            harmony.Patch(upgrade, prefix: Ours(nameof(BeforeUpgrade)));
        // The Eroge Weapon Pack only gives the Su-35S its weapons while it has exactly its own stations.
        if (AccessTools.TypeByName("ErogeWeaponPack.Wt42.WtCatalog") is Type catalog && AccessTools.DeclaredMethod(catalog, "AddSu35") is System.Reflection.MethodInfo flanker)
            harmony.Patch(flanker, prefix: Ours(nameof(HideFromCatalog)), finalizer: new HarmonyMethod(typeof(Wingmen), nameof(ShowAgain)));
    }

    private static void AfterVariantRule(AircraftDefinition __0, ref bool __result)
    {
        if (asking != null && __0 == asking) __result = true;
    }

    private static void BeforeUpgrade(Loadout __0, WeaponManager ___manager)
    {
        if (___manager != null && HasStation(___manager)) Pad(__0, ___manager.hardpointSets.Length);
    }

    private static void HideFromHud(out WeaponManager __state)
    {
        GameManager.GetLocalAircraft(out Aircraft mine);
        __state = Hide(mine != null ? mine.weaponManager : null);
    }

    private static void HideFrom(Aircraft __0, out WeaponManager __state) => __state = Hide(__0 != null ? __0.weaponManager : null);
    private static void HideFromCatalog(Aircraft __1, out WeaponManager __state) => __state = Hide(__1 != null ? __1.weaponManager : null);
    private static void HideFromStores(WeaponManager __0, out WeaponManager __state) => __state = Hide(__0);

    /// <summary>Takes the station off for the length of one call. Nothing hangs there, so a picture of the pylons has no place for it.</summary>
    private static WeaponManager Hide(WeaponManager weapons)
    {
        if (weapons == null || !HasStation(weapons)) return null;
        hidden.Push(weapons.hardpointSets);
        weapons.hardpointSets = weapons.hardpointSets.Take(weapons.hardpointSets.Length - 1).ToArray();
        return weapons;
    }

    private static readonly Stack<HardpointSet[]> hidden = new Stack<HardpointSet[]>();

    private static void ShowAgain(WeaponManager __state)
    {
        if (__state != null) __state.hardpointSets = hidden.Pop();
    }

    /// <summary>Whether ours is the last station, where it is put.</summary>
    private static bool HasStation(WeaponManager weapons) =>
        weapons.hardpointSets != null && weapons.hardpointSets.Length > 0 && weapons.hardpointSets[weapons.hardpointSets.Length - 1] is HardpointSet last && last != null && last.name == Station;

    // ---------- the choice in the hangar ----------

    private static void AfterList(Encyclopedia __instance)
    {
        list = __instance;
        looks = Looks;
        try
        {
            for (int i = 0; i < Choices.Length; i++) MountOf(__instance, i);
            AddStations();
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"No drones to bring along: {e}");
        }
    }

    private static void AddStations()
    {
        foreach (AircraftDefinition leader in list.aircraft.Where(aircraft => aircraft != null && Leaders.ContainsKey(aircraft.jsonKey ?? "") && !WithoutStation.Contains(aircraft.jsonKey)).ToArray())
        {
            try
            {
                if (leader.unitPrefab != null && leader.unitPrefab.TryGetComponent(out Aircraft prefab) && prefab.weaponManager != null) AddStation(leader, prefab);
            }
            catch (Exception e)
            {
                looks = 0;
                Plugin.Log.LogError($"{leader.unitName} brings no drones: {e}");
            }
        }
    }

    private static void AddStation(AircraftDefinition leader, Aircraft prefab)
    {
        HardpointSet[] stations = prefab.weaponManager.hardpointSets;
        if (stations == null || stations.Length == 0 || stations.Any(station => station != null && station.name == Station)) return;
        if (stations.Length >= MostStations)
        {
            if (added.ContainsKey(leader.jsonKey)) return;
            added[leader.jsonKey] = null;
            Plugin.Log.LogWarning($"{leader.unitName}: no drones to bring along, all {stations.Length} stations are taken.");
            return;
        }
        bool again = added.TryGetValue(leader.jsonKey, out HardpointSet ours) && ours != null;
        if (!again) added[leader.jsonKey] = ours = StationFor(prefab, Leaders[leader.jsonKey]);
        prefab.weaponManager.hardpointSets = stations.Append(ours).ToArray();
        int length = stations.Length + 1;
        Pad(leader.aircraftParameters.DefaultPlayerLoadout, length);
        foreach (StandardLoadout ready in leader.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0]) Pad(ready?.loadout, length);
        Plugin.Log.LogInfo($"{leader.unitName}: drones to bring along can be chosen{(again ? ", put back after another mod took the station off" : "")} (station {length}).");
    }

    private static HardpointSet StationFor(Aircraft prefab, bool heavy)
    {
        UnitPart body = prefab.GetComponentsInChildren<UnitPart>(true).First();
        var place = new GameObject("DroneOrders_wingmen").transform;
        place.SetParent(body.transform, false);
        var point = new Hardpoint { transform = place, part = body, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0], HardpointIndex = -1 };
        var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
        return new HardpointSet
        {
            name = Station, SymmetryName = "", precludingHardpointSets = new List<byte>(),
            weaponOptions = new List<WeaponMount> { null }.Concat(mounts.Where((_, i) => heavy || Choices[i].Count > 1)).ToList(), hardpoints = new List<Hardpoint> { point }
        };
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
        var (_, kind, _, name, text) = Choices[choice];
        string key = Prefix + kind;
        var nothing = new GameObject(key);
        nothing.transform.SetParent(shelf.transform, false);
        WeaponMount mount = ScriptableObject.CreateInstance<WeaponMount>();
        mount.hideFlags = HideFlags.DontUnloadUnusedAsset;
        mount.name = mount.jsonKey = key;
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

    /// <summary>
    /// Loadouts from before this station get an empty entry for it. The game would swap them for the standard one. Any other
    /// length isn't ours to mend: aircraft can share a loadout.
    /// </summary>
    internal static void Pad(Loadout loadout, int length)
    {
        if (loadout?.mounts != null && loadout.mounts.Count == length - 1 && length > 1) loadout.mounts.Add(Loadout.Mount.Empty);
    }

    private static void BeforeFitting(WeaponManager __instance, Aircraft ___aircraft)
    {
        if (___aircraft != null && ___aircraft.loadout != null && HasStation(__instance)) Pad(___aircraft.loadout, __instance.hardpointSets.Length);
    }

    /// <summary>The same for loadouts in missions and saved ones.</summary>
    private static void BeforeReading(SavedLoadout __instance, WeaponManager weaponManager)
    {
        if (weaponManager == null || __instance.Selected == null || !HasStation(weaponManager)) return;
        if (__instance.Selected.Count > 0 && __instance.Selected.Count == weaponManager.hardpointSets.Length - 1) __instance.Selected.Add(SavedMount.Empty);
    }

    private static bool IsLeader(Aircraft aircraft) => aircraft.definition != null && Leaders.ContainsKey(aircraft.definition.jsonKey ?? "");

    internal static AircraftDefinition Definition(string key) =>
        Encyclopedia.Lookup.TryGetValue(key, out UnitDefinition found) ? found as AircraftDefinition : null;

    /// <summary>Which choice this is, or -1.</summary>
    internal static int ChoiceOf(WeaponMount mount) => mount == null ? -1 : Array.IndexOf(mounts, mount);

    /// <summary>Prices can change after the start of the game, so they are read whenever somebody looks.</summary>
    private static void SetPrices()
    {
        for (int i = 0; i < mounts.Length; i++)
            if (mounts[i] != null && Definition(Choices[i].Drone) != null) mounts[i].emptyCost = Price(i) * Choices[i].Count;
    }

    /// <summary>Of one drone with its weapons, in millions: the same as in the bay of a carrier.</summary>
    private static float Price(int choice)
    {
        float price = Drones.Price(Choices[choice].Kind);
        return price > 0f ? price : Definition(Choices[choice].Drone) is AircraftDefinition drone ? drone.value : 0f;
    }

    /// <summary>Whether its drone and its weapons are installed, and the mission allows it.</summary>
    internal static bool Available(int choice, FactionHQ side) =>
        Definition(Choices[choice].Drone) != null && (Drones.IsHeavy(Choices[choice].Kind) || Encyclopedia.WeaponLookup.ContainsKey(Choices[choice].Kind))
        && (side == null || !side.restrictedAircraft.Contains(Choices[choice].Drone));

    private static void AfterOffer(FactionHQ hq, List<WeaponMount> outAvailable)
    {
        if (!outAvailable.Any(mount => ChoiceOf(mount) >= 0)) return;
        SetPrices();
        outAvailable.RemoveAll(mount => ChoiceOf(mount) is int choice && choice >= 0 && !Available(choice, hq));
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
        if (__result || asking == null || definition != asking || !FromShip(definition.jsonKey) && __instance.attachedUnit is Ship) return;
        AircraftDefinition drone = asking;
        asking = null;
        __result = __instance.CanSpawnAircraft(askingFor);
        asking = drone;
    }

    /// <summary>The others have no hook and need a runway.</summary>
    internal static bool FromShip(string drone) => drone == Drones.Hydra || drone == Drones.Kestrel;

    private static void AfterSpawn(Aircraft __result, Player player, Hangar spawningHangar)
    {
        if (__result == null || !Fleet.Host) return;
        try
        {
            foreach (Party party in parties)
            {
                if (spawningHangar == null || party.Drone != __result.definition || !party.Inside.Remove(spawningHangar)) continue;
                party.Rolling.Add(__result);
                if (!party.Paid) gifts.Add(__result);
                return;
            }
            if (IsLeader(__result)) Bring(__result, player, spawningHangar != null ? spawningHangar.parentAirbase : null);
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
        bool gift = choice < 0 && player == null && from != null && !Tactics.Commanded && UnityEngine.Random.value < ComputerShare;
        if (gift) choice = Gift(leader.NetworkHQ, from);
        if (choice < 0 || !(Definition(Choices[choice].Drone) is AircraftDefinition drone)) return;
        // Placed by a mission, or in the air on the test range.
        var party = new Party { Leader = leader, Drone = drone, Base = from, Choice = choice, Wanted = Choices[choice].Count, Since = Time.timeSinceLevelLoad, Paid = !gift };
        if (player != null) player.AddAllocation(-Price(choice) * party.Wanted);
        parties.Add(party);
        Plugin.Log.LogInfo($"{leader.definition.unitName} ({(player != null ? "player" : "computer")}) brings {Choices[choice].Name}{(from == null ? ", but not from a hangar" : "")}.");
    }

    /// <summary>A light pair that the side has in stock, or -1.</summary>
    private static int Gift(FactionHQ side, Airbase from)
    {
        gifts.RemoveAll(drone => drone == null || drone.disabled);
        int away = gifts.Count(drone => drone.NetworkHQ == side) + parties.Where(party => !party.Paid && party.Leader != null && party.Leader.NetworkHQ == side).Sum(party => party.Wanted + party.Inside.Count);
        bool ship = from.TryGetAttachedUnit(out Unit unit) && unit is Ship;
        int[] fit = Enumerable.Range(0, Choices.Length).Where(i => Choices[i].Count > 1 && away + Choices[i].Count <= ComputerMost
            && Available(i, side) && Stock(side, Definition(Choices[i].Drone)) >= Choices[i].Count && (!ship || FromShip(Choices[i].Drone))).ToArray();
        return fit.Length == 0 ? -1 : fit[UnityEngine.Random.Range(0, fit.Length)];
    }

    private static int Stock(FactionHQ side, AircraftDefinition drone) =>
        side != null && drone != null && side.AircraftSupply.TryGetValue(drone, out var stock) ? stock.Count : 0;

    /// <summary>From the plugin's own update, on every machine.</summary>
    internal static void Tick()
    {
        if (looks > 0 && Time.unscaledTime > nextLook)
        {
            nextLook = Time.unscaledTime + 1f;
            looks--;
            AddStations();
        }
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
        float waited = now - party.Since;
        if (party.Wanted > 0 && waited > FirstAfter)
        {
            bool open = led && party.Base != null && !party.Base.disabled && party.Base.CurrentHQ == party.Leader.NetworkHQ;
            if (party.Base == null) GiveBack(party, "only come from a hangar");
            else if (!open) GiveBack(party, "can't start, the airbase is lost");
            else if (!FromShip(party.Drone.jsonKey) && party.Base.TryGetAttachedUnit(out Unit unit) && unit is Ship) GiveBack(party, "need a runway and can't start from a ship");
            else if (party.Refused >= Refusals) GiveBack(party, "can't start from this base");
            else if (waited > Patience) GiveBack(party, "found no free hangar");
            else if (Ask(party))
            {
                party.Wanted--;
                party.Refused = 0;
                if (party.Wanted == 0) Tell(party, $"Wingmen: {Choices[party.Choice].Name} taking off after you");
            }
            else if (!party.Told && waited > Word)
            {
                party.Told = true;
                Tell(party, "Wingmen are waiting for a free hangar");
            }
        }
        party.Inside.RemoveAll(hangar => hangar == null);
        for (int i = party.Rolling.Count - 1; i >= 0; i--)
        {
            Aircraft drone = party.Rolling[i];
            bool gone = drone == null || drone.disabled;
            // Without its leader it is one more aircraft of its side.
            if (!gone && led && drone.radarAlt < Flying) continue;
            party.Rolling.RemoveAt(i);
            if (!gone && led) Fleet.Join(drone, party.Leader, Choices[party.Choice].Kind);
        }
        // A hangar that was destroyed with its doors closed never lets its drone out.
        return party.Wanted > 0 || party.Rolling.Count > 0 || party.Inside.Count > 0 && now - party.Since < Patience * 2f;
    }

    private static bool Ask(Party party)
    {
        FactionHQ side = party.Leader.NetworkHQ;
        StandardLoadout ready = party.Drone.aircraftParameters.GetRandomStandardLoadout(party.Drone, side);
        Loadout arms = Drones.Arms(party.Drone, Choices[party.Choice].Kind) ?? ready?.loadout;
        var paint = new LiveryKey(party.Drone.aircraftParameters.GetRandomLiveryForFaction(side.faction));
        // The game takes one out of the stock of the side. A side that has none gets the one that its pilot paid for.
        bool bought = party.Paid && Stock(side, party.Drone) <= 0;
        bool refused = false;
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
                    allowed = hangar.TrySpawnAircraft(null, party.Drone, paint, arms?.Clone(), null, ready?.FuelRatio ?? party.Drone.aircraftParameters.DefaultFuelLevel).Allowed;
                    // What was put into the stock for it must not stay there.
                    if (bought && !allowed) side.AddSupplyUnit(party.Drone, -1);
                    refused |= !allowed;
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
        if (refused && party.Refused++ == 0) Plugin.Log.LogWarning($"A hangar was free for {party.Drone.unitName}, but the game or another mod refused it.");
        return false;
    }

    private static void GiveBack(Party party, string why)
    {
        float money = party.Wanted * Price(party.Choice);
        party.Wanted = 0;
        Player player = party.Leader != null ? party.Leader.Player : null;
        if (party.Paid && player != null) player.AddAllocation(money);
        Tell(party, $"Wingmen {why}{(player != null ? $", {UnitConverter.ValueReading(money)} back" : "")}");
    }

    /// <summary>To the pilot, like every message about drones, and always into the log.</summary>
    private static void Tell(Party party, string text)
    {
        if (party.Leader != null && party.Leader.Player != null) Fleet.Report(Fleet.Make(party.Leader), text);
        else Plugin.Log.LogInfo($"{party.Drone.unitName} for a computer's aircraft: {text}");
    }

    /// <summary>A drone that came from the stock of its side, and so takes one of its places in the air.</summary>
    internal static bool IsGift(Aircraft aircraft) => aircraft != null && gifts.Contains(aircraft);

    /// <summary>A drone that is still on its way to its fighter.</summary>
    internal static bool IsComing(Aircraft aircraft) => aircraft != null && parties.Any(party => party.Rolling.Contains(aircraft));
}
