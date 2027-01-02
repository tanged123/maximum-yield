using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MaximumYield.Shared;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;

namespace DroneOrders;

/// <summary>
/// Drones that a stealth fighter brings along: two light ones or a heavy one, chosen in the hangar like a weapon. They cost
/// what they cost alone, take off from the free hangar nearest to the fighter, catch up with it, and are then under its pilot's orders.
/// Where no hangar can send them, or one gets stuck on the ground, they join in the air instead.
/// </summary>
internal static class Wingmen
{
    /// <summary>
    /// The fighters that can bring drones: the fifth and sixth generation, the superplanes, and a few modern older ones. True: also
    /// one heavy drone. The others only bring two light ones. A key that isn't installed does nothing.
    /// </summary>
    internal static readonly Dictionary<string, bool> Leaders = new Dictionary<string, bool>
    {
        ["F35A_Vector2080"] = true, ["MY_F35B"] = true, ["F35C_LightningII"] = true, ["Aryx_F22E_StrikeRaptor"] = true, ["AC7_YF23_BlackWidowII"] = true,
        ["SmallFighter1"] = true, ["JP_FS20_CTOL"] = true, ["JP_FS20_E"] = true, ["JP_EF20_G"] = true,
        ["Multirole1"] = true, ["JP_KR67_B"] = true, ["JP_KRB67_A"] = true, ["JP_KR67_X2"] = true, ["PALA_KR44_Revenant"] = true,
        ["P_Trisurface1"] = true, ["Su57_Felon"] = true, ["MY_Su57M"] = true, ["J20_NativeMinimum"] = true, [TwinSeat] = true, ["Reasonix_J35"] = true, ["Eroge_J36_Yulong"] = true, ["Aryx_Interceptor1"] = true,
        ["ASFX_ShindenII"] = true, ["EA36_AC8"] = true, ["NukeOps_Huntsmen"] = true, ["JP_FS42"] = true,
        ["KR41A_Koshchei"] = true,
        // superplanes
        ["CFA44_Nosferatu"] = true, ["X02S_StrikeWyvern"] = true, ["ADA01B_Adler"] = true, ["ADF01_FALKEN"] = true, ["XFA27_Scarface"] = true,
        ["ADFX02_Morgan"] = true, ["XFA33B_Fenrir"] = true, ["MY_FR88_Peregrine"] = true,
        // a cheap one, and the most modern of the fourth generation
        ["Fighter1"] = false, ["F15EX_MTD"] = false, ["RafaleM_AC8"] = false, ["JAS39E_Gripen"] = false, ["Su35S"] = false,
        ["J16_StrikeFlanker"] = false, ["KF21_Boramae"] = false, ["Su47_Berkut"] = false
    };

    /// <summary>
    /// Fighters that get no station, so only aces bring drones with them. The J-20A's own plugins want exactly its six stations
    /// and refuse to start with one more. The J-35's stops filling its weapon lists and refuses its tail hook.
    /// </summary>
    internal static readonly HashSet<string> WithoutStation = new HashSet<string> { "J20_NativeMinimum", "Reasonix_J35" };

    /// <summary>The J-20S. Its second pilot only looks after drones, so it can also bring twice as many.</summary>
    internal const string TwinSeat = "MY_J20S";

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
        (Drones.Hammerhead, "Msp_UCAV1_Interceptor", 2, "Q-4D (Interceptor) x2", "Two light drones that take off after you and join you, each with four AAM-32 for aircraft up to 55 km away."),
        (Drones.Hammerhead, "Msp_UCAV1_GroundStrike", 2, "Q-4D (Strike) x2", "Two light drones that take off after you and join you, each with two 250 kg glide bombs and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_RadarHunter", 2, "Q-4D (Radar Hunter) x2", "Two light drones that take off after you and join you, each with two ARAD-58 for radars and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_ShipKiller", 2, "Q-4D (Ship Killer) x2", "Two light drones that take off after you and join you, each with four AGM-59 anti-ship missiles."),
        (Drones.Hammerhead, "Msp_UCAV1_Jammer", 2, "Q-4D (Jammer) x2", "Two light drones that take off after you and join you, each with two radar jammers and two AGM-48."),
        (Drones.Hammerhead, "Msp_UCAV1_Guardian", 2, "Q-4D (Guardian) x2", "Two light drones that take off after you and join you, each with two lasers against missiles and two infrared missiles."),
        (Drones.Hydra, "P_MiniDrone1_single_A2A", 2, "FQ-102 (A2A) x2", "Two small drones that take off after you and join you, armed for aircraft. Cheap and short-ranged."),
        (Drones.Hydra, "P_MiniDrone1_single_A2G", 2, "FQ-102 (A2G) x2", "Two small drones that take off after you and join you, armed for ground targets. Cheap and short-ranged."),
        (Drones.Vortex, Drones.VortexAir, 1, "FQ-20A (A2A) x1", "One heavy drone that takes off after you and joins you, with its own radar, armed for aircraft. It takes no orders while it is jammed."),
        (Drones.Vortex, Drones.VortexGround, 1, "FQ-20A (A2G) x1", "One heavy drone that takes off after you and joins you, with its own radar, armed for ground targets. It takes no orders while it is jammed."),
        (Drones.Kestrel, Drones.KestrelAir, 1, "FQ-106 (A2A) x1", "One fast stealth drone that takes off after you and joins you, armed for aircraft."),
        (Drones.Kestrel, Drones.KestrelGround, 1, "FQ-106 (A2G) x1", "One fast stealth drone that takes off after you and joins you, armed for ground targets."),
        // only for two seats
        (Drones.Hammerhead, "Msp_UCAV1_Interceptor", 4, "Q-4D (Interceptor) x4", "Four light drones that take off after you and join you, each with four AAM-32 for aircraft up to 55 km away."),
        (Drones.Hammerhead, "Msp_UCAV1_GroundStrike", 4, "Q-4D (Strike) x4", "Four light drones that take off after you and join you, each with two 250 kg glide bombs and two AGM-48."),
        (Drones.Hydra, "P_MiniDrone1_single_A2A", 4, "FQ-102 (A2A) x4", "Four small drones that take off after you and join you, armed for aircraft. Cheap and short-ranged."),
        (Drones.Hydra, "P_MiniDrone1_single_A2G", 4, "FQ-102 (A2G) x4", "Four small drones that take off after you and join you, armed for ground targets. Cheap and short-ranged."),
        (Drones.Vortex, Drones.VortexAir, 2, "FQ-20A (A2A) x2", "Two heavy drones that take off after you and join you, with their own radar, armed for aircraft. They take no orders while they are jammed."),
        (Drones.Vortex, Drones.VortexGround, 2, "FQ-20A (A2G) x2", "Two heavy drones that take off after you and join you, with their own radar, armed for ground targets. They take no orders while they are jammed."),
        (Drones.Kestrel, Drones.KestrelAir, 2, "FQ-106 (A2A) x2", "Two fast stealth drones that take off after you and join you, armed for aircraft."),
        (Drones.Kestrel, Drones.KestrelGround, 2, "FQ-106 (A2G) x2", "Two fast stealth drones that take off after you and join you, armed for ground targets.")
    };

    /// <summary>Twice the usual number: two heavy ones, or more than two light ones.</summary>
    internal static bool ForTwoSeats(int choice) => Choices[choice].Count > (Drones.IsHeavy(Choices[choice].Kind) ? 1 : 2);

    /// <summary>What the station of a fighter offers.</summary>
    internal static IEnumerable<int> Offered(string leader) =>
        Enumerable.Range(0, Choices.Length).Where(i => (Leaders[leader] || !Drones.IsHeavy(Choices[i].Kind)) && (leader == TwinSeat || !ForTwoSeats(i)));

    /// <summary>
    /// How likely a fighter of the computer brings a light pair from the stock of its side, and how many such drones a side
    /// has at once. More would fill the sky and cost frames.
    /// </summary>
    private const float ComputerShare = 1f / 4f;
    internal const int ComputerMost = 4;

    /// <summary>Seconds after the start before the first drone comes, and between two of them.</summary>
    private const float FirstAfter = 3f, Every = 1f;

    /// <summary>Seconds to wait for a free hangar before the drones join in the air, and how often a base may refuse until then.</summary>
    private const float Patience = 60f;
    private const int Refusals = 3;

    /// <summary>
    /// Seconds from the hangar to the air. A lone aircraft needs 40 to 145 in Ground Traffic's simulation. One that has reached the runway
    /// gets longer.
    /// </summary>
    private const float Slow = 180f, SlowOnRunway = 260f;

    /// <summary>Metres above ground at which a drone that took off turns to its fighter; the game's pilot has just finished the climb.</summary>
    private const float Airborne = 80f;

    /// <summary>Metres from the fighter at which a drone counts as with it, and seconds after which nobody waits for that message.</summary>
    private const float With = 1500f, LongestWay = 900f;

    /// <summary>Seconds between two lines in the log about a drone on the ground.</summary>
    private const float NoteEvery = 15f;

    /// <summary>Metres above ground and m/s from which a fighter counts as flying, so that its drones join it.</summary>
    private const float Flying = 50f, Fast = 80f;

    /// <summary>Metres: how far behind and beside the fighter a drone appears, where its pilot isn't looking, and how high above the ground at least.</summary>
    private const float Behind = 1200f, Beside = 150f, Clear = 200f;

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

    /// <summary>Ground Traffic's answer whether an airbase has a runway for an aircraft and room in the line to it. Null without that plugin.</summary>
    private static Func<Airbase, AircraftDefinition, bool> hasRoom;

    /// <summary>Equalizer's answer whether a side may have a unit, in missions where each side keeps to its own. Null without that mod.</summary>
    private static Func<UnitDefinition, FactionHQ, bool> ofThisSide;

    /// <summary>A drone between its hangar and its fighter. Without a craft it is still behind the doors of a ship's hangar.</summary>
    internal sealed class Start
    {
        internal Hangar From;
        internal Aircraft Craft;
        internal float Since, Noted;
        internal int Number;
    }

    /// <summary>One fighter and the drones that are on their way to it.</summary>
    internal sealed class Party
    {
        internal Aircraft Leader;
        internal Player Pilot;
        internal AircraftDefinition Drone;
        internal Airbase Base;
        internal GlobalPosition At;
        internal float Since;
        internal bool Paid, Told;
        internal int Choice, Refused;

        /// <summary>How many still need a hangar, and how many will join in the air instead.</summary>
        internal int Wanted, InAir;

        internal bool Failed;

        internal void OnlyInAir()
        {
            Failed = true;
            InAir += Wanted;
            Wanted = 0;
        }

        /// <summary>On the ground or climbing, and in the air but not there yet.</summary>
        internal readonly List<Start> Rolling = new List<Start>(), Coming = new List<Start>();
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
        if (AccessTools.TypeByName("GroundTraffic.Plugin") is Type traffic && AccessTools.DeclaredMethod(traffic, "HasRoom") is System.Reflection.MethodInfo room)
            hasRoom = AccessTools.MethodDelegate<Func<Airbase, AircraftDefinition, bool>>(room);
        Plugin.Log?.LogInfo(hasRoom != null ? "Ground Traffic says when an airbase has room for a drone." : "Without Ground Traffic, drones start whenever a hangar is free.");
        if (AccessTools.TypeByName("EqualizerMod.FactionArsenals") is Type arsenals && AccessTools.DeclaredMethod(arsenals, "Allows") is System.Reflection.MethodInfo allows)
            ofThisSide = AccessTools.MethodDelegate<Func<UnitDefinition, FactionHQ, bool>>(allows);
        Plugin.Log?.LogInfo(ofThisSide != null ? "Equalizer says which drones a side may have." : "Without Equalizer, both sides may have every drone.");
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
        HideFromJ20(harmony);
    }

    private const string J20 = "Reasonix.J20.";
    private const int J20Stations = 6;

    /// <summary>
    /// The plugins inside the J-20's mod count its stations and the entries of its loadout in many places, and stop working with one more.
    /// So all of them see only the mod's own. The J-20A has no station from us; this is for the J-20S, which is made from it.
    /// </summary>
    private static void HideFromJ20(Harmony harmony)
    {
        System.Reflection.Assembly[] parts = AppDomain.CurrentDomain.GetAssemblies().Where(one => one.GetName().Name.StartsWith(J20, StringComparison.Ordinal)).ToArray();
        if (parts.Length == 0) return;
        Type copies = AccessTools.TypeByName("Reasonix.J20.SingleDll.Native0354") ?? throw new TypeLoadException("no Native0354");
        harmony.Patch(AccessTools.DeclaredMethod(copies, "Snapshot") ?? throw new MissingMethodException("Native0354", "Snapshot"), postfix: new HarmonyMethod(typeof(Wingmen), nameof(AfterSnapshot)));
        var reads = new FieldReads(stationsField);
        int places = 0;
        foreach (System.Reflection.MethodBase method in parts.SelectMany(reads.In))
        {
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Wingmen), nameof(WithoutOurs)));
            places++;
        }
        Plugin.Log?.LogInfo($"The J-20's mod sees only its own stations, in {places} places.");
    }

    private static readonly System.Reflection.FieldInfo stationsField = AccessTools.Field(typeof(WeaponManager), nameof(WeaponManager.hardpointSets));

    private static IEnumerable<CodeInstruction> WithoutOurs(IEnumerable<CodeInstruction> code)
    {
        foreach (CodeInstruction one in code)
        {
            yield return one;
            if (one.LoadsField(stationsField)) yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.DeclaredMethod(typeof(Wingmen), nameof(Own)));
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HardpointSet[], HardpointSet[]> own = new System.Runtime.CompilerServices.ConditionalWeakTable<HardpointSet[], HardpointSet[]>();

    /// <summary>The same list without our station at its end. The mod asks at every frame, so it is made once for each aircraft.</summary>
    internal static HardpointSet[] Own(HardpointSet[] stations) =>
        stations == null || stations.Length == 0 || stations[stations.Length - 1]?.name != Station ? stations : own.GetValue(stations, all => all.Take(all.Length - 1).ToArray());

    /// <summary>A copy of a loadout that the mod is about to compare with its stations.</summary>
    private static void AfterSnapshot(List<WeaponMount> __result)
    {
        if (__result != null && __result.Count == J20Stations + 1) __result.RemoveAt(J20Stations);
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
        if (!again) added[leader.jsonKey] = ours = StationFor(prefab, leader.jsonKey);
        prefab.weaponManager.hardpointSets = stations.Append(ours).ToArray();
        int length = stations.Length + 1;
        Pad(leader.aircraftParameters.DefaultPlayerLoadout, length);
        foreach (StandardLoadout ready in leader.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0]) Pad(ready?.loadout, length);
        Plugin.Log.LogInfo($"{leader.unitName}: drones to bring along can be chosen{(again ? ", put back after another mod took the station off" : "")} (station {length}).");
    }

    private static HardpointSet StationFor(Aircraft prefab, string leader)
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
            weaponOptions = new List<WeaponMount> { null }.Concat(Offered(leader).Select(i => mounts[i])).ToList(), hardpoints = new List<Hardpoint> { point }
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
        var (_, kind, count, name, text) = Choices[choice];
        string key = Prefix + kind + (ForTwoSeats(choice) ? "_x" + count : "");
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

    /// <summary>
    /// Whether its drone and its weapons are installed, and whether this side may have it. A mission that keeps a drone off the
    /// hangar list only decides what a player can fly, and most missions leave out everything but a few aircraft. So a player's
    /// fighter still brings it, like the carriers do from their bays. The computer keeps to the mission's list.
    /// </summary>
    internal static bool Available(int choice, FactionHQ side, bool forPlayer = false) =>
        Definition(Choices[choice].Drone) is AircraftDefinition drone && (Drones.IsHeavy(Choices[choice].Kind) || Encyclopedia.WeaponLookup.ContainsKey(Choices[choice].Kind))
        && (side == null || MayHave(forPlayer, side.restrictedAircraft.Contains(drone.jsonKey), ofThisSide == null || ofThisSide(drone, side)));

    internal static bool MayHave(bool forPlayer, bool offTheList, bool ofThisSide) => ofThisSide && (forPlayer || !offTheList);

    private static void AfterOffer(FactionHQ hq, List<WeaponMount> outAvailable)
    {
        if (!outAvailable.Any(mount => ChoiceOf(mount) >= 0)) return;
        SetPrices();
        outAvailable.RemoveAll(mount => ChoiceOf(mount) is int choice && choice >= 0 && !Available(choice, hq, forPlayer: true));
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

    // ---------- joining ----------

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
                Start start = spawningHangar == null || party.Drone != __result.definition ? null : party.Rolling.Find(one => ReferenceEquals(one.Craft, null) && one.From == spawningHangar);
                if (start == null) continue;
                start.Craft = __result;
                if (!party.Paid) gifts.Add(__result);
                return;
            }
            if (IsLeader(__result)) Bring(__result, player, spawningHangar != null ? spawningHangar.parentAirbase : null);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The drones of {__result.definition.unitName} don't come: {e}");
        }
    }

    private static void Bring(Aircraft leader, Player player, Airbase from)
    {
        HardpointSet[] stations = leader.weaponManager.hardpointSets;
        int station = Array.FindIndex(stations, set => set != null && set.name == Station);
        WeaponMount chosen = station >= 0 && leader.loadout != null && station < leader.loadout.mounts.Count ? leader.loadout.mounts[station].WeaponMount : null;
        int choice = ChoiceOf(chosen);
        bool gift = choice < 0 && player == null && from != null && !Tactics.Commanded && UnityEngine.Random.value < ComputerShare;
        if (gift) choice = Gift(leader.NetworkHQ);
        if (choice < 0 || !(Definition(Choices[choice].Drone) is AircraftDefinition drone)) return;
        var party = new Party { Leader = leader, Pilot = player, Drone = drone, Base = from, At = leader.GlobalPosition(), Choice = choice, Wanted = Choices[choice].Count, Since = Time.timeSinceLevelLoad, Paid = !gift };
        if (player != null) player.AddAllocation(-Price(choice) * party.Wanted);
        parties.Add(party);
        Plugin.Log.LogInfo($"{leader.definition.unitName} ({(player != null ? "player" : "computer")}) brings {Choices[choice].Name}{(from == null ? ", not started from a hangar" : "")}.");
    }

    /// <summary>A light pair that the side has in stock, or -1.</summary>
    private static int Gift(FactionHQ side)
    {
        gifts.RemoveAll(drone => drone == null || drone.disabled);
        int away = gifts.Count(drone => drone.NetworkHQ == side) + parties.Where(party => !party.Paid && party.Leader != null && party.Leader.NetworkHQ == side).Sum(party => party.Wanted + party.InAir);
        int[] fit = Enumerable.Range(0, Choices.Length).Where(i => !Drones.IsHeavy(Choices[i].Kind) && !ForTwoSeats(i) && away + Choices[i].Count <= ComputerMost
            && Available(i, side) && Stock(side, Definition(Choices[i].Drone)) >= Choices[i].Count).ToArray();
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
                Plugin.Log.LogError($"The drones of {parties[i].Leader?.definition.unitName} don't come from a hangar: {e}");
                // Once more without the airbase. The pilot has paid for them.
                if (parties[i].Failed) parties.RemoveAt(i);
                else parties[i].OnlyInAir();
            }
        }
    }

    /// <summary>False when all its drones are with the fighter, or none will come any more.</summary>
    private static bool Continue(Party party, float now)
    {
        if (party.Leader == null || party.Leader.disabled)
        {
            GiveBack(party);
            return false;
        }
        if (now - party.Since < FirstAfter) return true;
        if (party.Wanted > 0) FromHangar(party, now);
        for (int i = party.Rolling.Count - 1; i >= 0; i--)
            if (!Roll(party, party.Rolling[i], now)) party.Rolling.RemoveAt(i);
        party.Coming.RemoveAll(one => IsThere(party, one, now));
        if (party.InAir > 0 && Flies(party.Leader.radarAlt, party.Leader.speed))
        {
            party.InAir--;
            Send(party);
        }
        return party.Wanted > 0 || party.InAir > 0 || party.Rolling.Count > 0 || party.Coming.Count > 0;
    }

    /// <summary>The next drone rolls out of a hangar, or all that are left will join in the air.</summary>
    private static void FromHangar(Party party, float now)
    {
        string why = party.Base == null ? ""
            : party.Base.disabled || party.Base.CurrentHQ != party.Leader.NetworkHQ ? "the airbase is lost"
            : !FromShip(party.Drone.jsonKey) && party.Base.TryGetAttachedUnit(out Unit unit) && unit is Ship ? "they can't start from a ship"
            : party.Refused >= Refusals ? "they can't start from this base"
            : now - party.Since > Patience ? "no hangar is free"
            : null;
        if (why != null)
        {
            bool flies = Flies(party.Leader.radarAlt, party.Leader.speed);
            if (why.Length > 0 || !flies) Tell(party, $"Wingmen: {(why.Length > 0 ? why + ", so " : "")}{Choices[party.Choice].Name} will join you {(flies ? "in the air" : "after takeoff")}");
            party.InAir += party.Wanted;
            party.Wanted = 0;
        }
        else if (Ask(party, now))
        {
            party.Refused = 0;
            if (--party.Wanted == 0) Tell(party, $"Wingmen: {Choices[party.Choice].Name} rolling out of the hangar");
        }
        else if (!party.Told && now - party.Since > Patience / 3f)
        {
            party.Told = true;
            Tell(party, "Wingmen are waiting for a free hangar");
        }
    }

    /// <summary>Asks the hangars of the base, the nearest first. Each has to be free and large enough for the fighter.</summary>
    private static bool Ask(Party party, float now)
    {
        if (hasRoom != null && !hasRoom(party.Base, party.Drone)) return false;
        FactionHQ side = party.Leader.NetworkHQ;
        // Another fighter took the last one of the side meanwhile.
        if (!party.Paid && Stock(side, party.Drone) <= 0) return false;
        StandardLoadout ready = Ready(party, out Loadout arms);
        bool refused = false;
        foreach (Hangar hangar in party.Base.hangars.Where(hangar => hangar != null && !hangar.Disabled)
            .OrderBy(hangar => (hangar.GetSpawnTransform().GlobalPosition() - party.At).sqrMagnitude).ToArray())
        {
            asking = party.Drone;
            askingFor = (AircraftDefinition)party.Leader.definition;
            // Before the game answers, because the drone appears at once in a hangar on land.
            var start = new Start { From = hangar, Since = now, Noted = now };
            bool allowed = false;
            try
            {
                if (!hangar.CanSpawnAircraft(party.Drone)) continue;
                party.Rolling.Add(start);
                // The game takes one out of the stock of the side, but the pilot has paid for this one.
                if (party.Paid) side.AddSupplyUnit(party.Drone, 1);
                allowed = hangar.TrySpawnAircraft(null, party.Drone, Paint.For(party.Drone, party.Leader, side), arms?.Clone(), null, ready?.FuelRatio ?? party.Drone.aircraftParameters.DefaultFuelLevel).Allowed;
                if (party.Paid && !allowed) side.AddSupplyUnit(party.Drone, -1);
                refused |= !allowed;
            }
            finally
            {
                asking = null;
                if (!allowed) party.Rolling.Remove(start);
            }
            if (!allowed) continue;
            Plugin.Log.LogInfo($"{Choices[party.Choice].Name}: one starts from {hangar.name}, {(hangar.GetSpawnTransform().GlobalPosition() - party.At).magnitude:0} m from its fighter's.");
            return true;
        }
        if (refused && party.Refused++ == 0) Plugin.Log.LogWarning($"A hangar was free for {party.Drone.unitName}, but the game or another mod refused it.");
        return false;
    }

    private static StandardLoadout Ready(Party party, out Loadout arms)
    {
        StandardLoadout ready = party.Drone.aircraftParameters.GetRandomStandardLoadout(party.Drone, party.Leader.NetworkHQ);
        arms = Drones.Arms(party.Drone, Choices[party.Choice].Kind) ?? ready?.loadout;
        return ready;
    }

    /// <summary>False when a drone is in the air, or won't get there.</summary>
    private static bool Roll(Party party, Start start, float now)
    {
        float after = now - start.Since;
        Aircraft drone = start.Craft;
        bool waits = ReferenceEquals(drone, null);
        bool lost = !waits && (drone == null || drone.disabled);
        if (!waits && !lost && drone.radarAlt >= Airborne)
        {
            Plugin.Log.LogInfo($"{party.Drone.unitName} was in the air after {after:0} s, {Distance(party, drone):0} m from its fighter.");
            start.Number = Fleet.Join(drone, party.Leader, Choices[party.Choice].Kind, arrived: false);
            start.Since = now;
            party.Coming.Add(start);
            return false;
        }
        PilotBaseState state = waits || lost || drone.pilots.Length == 0 ? null : drone.pilots[0].currentState;
        if (!lost && !TooSlow(after, state is AIPilotTakeoffState || !waits && drone.radarAlt > 5f))
        {
            if (!waits && now - start.Noted >= NoteEvery)
            {
                start.Noted = now;
                Plugin.Log.LogInfo($"{party.Drone.unitName} on the ground for {after:0} s: {state?.stateDisplayName}, {drone.speed:0} m/s, {(start.From != null ? Vector3.Distance(drone.transform.position, start.From.GetSpawnTransform().position) : 0f):0} m from its hangar.");
            }
            return true;
        }
        Plugin.Log.LogWarning($"{party.Drone.unitName} didn't take off: {(lost ? "lost on the ground" : waits ? "its hangar didn't open" : state?.stateDisplayName)} after {after:0} s.");
        // One from the stock of its side is simply lost or back in it.
        if (!lost && !waits) PutAway(party, drone);
        else if (lost && drone is object && drone.unitState == Unit.UnitState.Returned) TakeBack(party);
        if (!party.Paid) return false;
        party.InAir++;
        Tell(party, "Wingmen: a drone didn't get off the ground, another one will join you in the air");
        return false;
    }

    internal static bool TooSlow(float seconds, bool onRunway) => seconds > (onRunway ? SlowOnRunway : Slow);

    /// <summary>Off the field, as the game does with an aircraft that is parked.</summary>
    private static void PutAway(Party party, Aircraft drone)
    {
        drone.ReturnToInventory();
        TakeBack(party);
    }

    /// <summary>The game puts a parked aircraft into the stock of its side, where a drone that a pilot paid for never was.</summary>
    private static void TakeBack(Party party)
    {
        if (party.Paid) party.Leader.NetworkHQ?.AddSupplyUnit(party.Drone, -1);
    }

    private static float Distance(Party party, Aircraft drone) => Vector3.Distance(drone.transform.position, party.Leader.transform.position);

    /// <summary>Whether nobody has to wait for this one any more: it is with its fighter, or lost.</summary>
    private static bool IsThere(Party party, Start start, float now)
    {
        if (start.Craft == null || start.Craft.disabled || now - start.Since > LongestWay) return true;
        if (Distance(party, start.Craft) > With && !Fleet.Joined(start.Craft)) return false;
        Plugin.Log.LogInfo($"{party.Drone.unitName} caught up {now - start.Since:0} s after its takeoff.");
        Tell(party, $"Hammerhead {start.Number} has joined you");
        return true;
    }

    internal static bool Flies(float height, float speed) => height > Flying && speed > Fast;

    private static void Send(Party party)
    {
        FactionHQ side = party.Leader.NetworkHQ;
        var (_, kind, _, name, _) = Choices[party.Choice];
        AircraftParameters can = party.Drone.aircraftParameters;
        // Another fighter took the last one of the side meanwhile.
        if (!party.Paid && Stock(side, party.Drone) <= 0) return;
        StandardLoadout ready = Ready(party, out Loadout arms);
        Quaternion heading = Quaternion.Euler(0f, party.Leader.transform.eulerAngles.y, 0f);
        Aircraft drone = NetworkSceneSingleton<Spawner>.i.SpawnAircraft(null, party.Drone.unitPrefab, arms?.Clone(), ready?.FuelRatio ?? can.DefaultFuelLevel,
            Paint.For(party.Drone, party.Leader, side), Place(party, heading), heading, heading * Vector3.forward * Speed(party.Leader.speed, can.maxSpeed), null, side, null, 1f, 0.5f);
        if (drone == null)
        {
            Plugin.Log.LogWarning($"{name}: the game made none.");
            if (party.Paid && party.Pilot != null) party.Pilot.AddAllocation(Price(party.Choice));
            return;
        }
        if (!party.Paid)
        {
            side.AddSupplyUnit(party.Drone, -1);
            gifts.Add(drone);
        }
        Fleet.Join(drone, party.Leader, kind);
    }

    /// <summary>A little faster than the fighter, so that it catches up, and never too slow to fly.</summary>
    internal static float Speed(float leader, float most) => Mathf.Min(Mathf.Max(leader + 40f, 140f), most * 0.8f);

    /// <summary>Behind the fighter, clear of the hills between the two.</summary>
    private static GlobalPosition Place(Party party, Quaternion heading)
    {
        GlobalPosition leader = party.Leader.GlobalPosition();
        float side = party.InAir % 2 == 0 ? -Beside : Beside;
        GlobalPosition at = leader + heading * new Vector3(side, 0f, -Behind);
        float height = leader.y + 30f;
        for (float back = 0f; back <= Behind; back += Behind / 4f)
            height = Mathf.Max(height, Ground(leader + heading * new Vector3(side, 0f, -back)) + Clear);
        at.y = height;
        return at;
    }

    /// <summary>Metres above the sea, and 0 over it.</summary>
    private static float Ground(GlobalPosition at)
    {
        at.y = 0f;
        Vector3 sea = at.ToLocalPosition();
        return Physics.Linecast(sea + Vector3.up * 8000f, sea, out RaycastHit hit, PhysicsLayers.StaticsMask) ? hit.point.y - sea.y : 0f;
    }

    /// <summary>The fighter was lost or left before its drones came. Those that fly already stay with their side.</summary>
    private static void GiveBack(Party party)
    {
        int missing = party.Wanted + party.InAir;
        foreach (Start start in party.Rolling)
        {
            if (ReferenceEquals(start.Craft, null) || start.Craft == null || start.Craft.disabled || start.Craft.radarAlt > 5f) continue;
            start.Craft.ReturnToInventory();
            if (!party.Paid) continue;
            start.Craft.NetworkHQ.AddSupplyUnit(party.Drone, -1);
            missing++;
        }
        if (missing == 0) return;
        float money = missing * Price(party.Choice);
        bool paid = party.Paid && party.Pilot != null;
        if (paid) party.Pilot.AddAllocation(money);
        Plugin.Log.LogInfo($"{Choices[party.Choice].Name}: {missing} didn't come, its fighter is gone{(paid ? $"; {UnitConverter.ValueReading(money)} back" : "")}.");
    }

    /// <summary>To the pilot, like every message about drones, and always into the log.</summary>
    private static void Tell(Party party, string text)
    {
        if (party.Leader != null && party.Leader.Player != null) Fleet.Report(Fleet.Make(party.Leader), text);
        else Plugin.Log.LogInfo($"{party.Drone.unitName} for a computer's aircraft: {Messages.Named(text)}");
    }

    /// <summary>A drone that came from the stock of its side, and so takes one of its places in the air.</summary>
    internal static bool IsGift(Aircraft aircraft) => aircraft != null && gifts.Contains(aircraft);

    /// <summary>A drone that is still on its way from the hangar into the air.</summary>
    internal static bool IsComing(Aircraft aircraft) => aircraft != null && parties.Any(party => party.Rolling.Exists(start => start.Craft == aircraft));
}
