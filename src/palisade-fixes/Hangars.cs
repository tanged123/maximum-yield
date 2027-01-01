using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// The two hangars as two more stations of the AC-91: what flies in them is chosen in the hangar like a weapon and paid for with the
/// plane. Without this they are filled for free from the mod's settings, with up to sixteen FS-20s.
/// </summary>
internal static class Hangars
{
    internal const string Port = "Port hangar", Starboard = "Starboard hangar", Hammerhead = "UCAV1";
    internal const string AirRack = "UCAV1_internal_A2A", GroundRack = "UCAV1_internal_A2G";
    private const string Prefix = "palisade_wing_";

    /// <summary>
    /// What fits into one hangar. Type: the key of the aircraft. Kit: the name of the mod's own loadout for it, or null for the usual one.
    /// Every player has all of them in this order, because the game sends their numbers.
    /// </summary>
    internal static readonly (string Key, string Type, string Kit, int Count, string Name, string Text)[] Choices =
    {
        ("coin5", "COIN", null, 5, "CI-22 Cricket x5", "Five light attack aircraft with pilots. They guard the carrier and come back aboard."),
        ("trainer4", "trainer", null, 4, "T/A-30 Compass x4", "Four light jets with pilots. They guard the carrier and come back aboard."),
        ("drone8air", Hammerhead, "Air patrol", 8, "Q-4D (A2A) x8", "Eight drones armed for aircraft. They follow the drone orders and come back aboard."),
        ("drone8ground", Hammerhead, "Ground attack", 8, "Q-4D (A2G) x8", "Eight drones armed for ground targets. They follow the drone orders and come back aboard."),
        ("drone24air", Hammerhead, "Air patrol", 24, "Q-4D (A2A) x24", "A full hangar of drones armed for aircraft. They follow the drone orders and come back aboard."),
        ("drone24ground", Hammerhead, "Ground attack", 24, "Q-4D (A2G) x24", "A full hangar of drones armed for ground targets. They follow the drone orders and come back aboard."),
        ("vortex4", "SmallFighter1", null, 4, "FS-20 Vortex x4", "Four stealth fighters with pilots. They guard the carrier and come back aboard."),
        ("vortex8", "SmallFighter1", null, 8, "FS-20 Vortex x8", "A full hangar of stealth fighters with pilots. They guard the carrier and come back aboard.")
    };

    /// <summary>What a new pilot finds aboard: drones to port, Crickets to starboard.</summary>
    internal const int UsualPort = 2, UsualStarboard = 0;

    /// <summary>After the mod has made its aircraft (priority 0), and before Modpack Balance makes the ready loadouts (last of all).</summary>
    private const int AfterTheMod = -1;

    private static readonly WeaponMount[] mounts = new WeaponMount[Choices.Length];
    private static readonly ConditionalWeakTable<object, Load> loads = new ConditionalWeakTable<object, Load>();
    private static readonly string[] types = (string[])Mod.Field("Wing", "Types").GetValue(null);
    private static readonly MethodInfo permitted = Mod.Method("Wing", "Permitted"), kits = Mod.Method("Presets", "Count"), kitName = Mod.Method("Presets", "Name");
    private static GameObject shelf;
    private static bool linking;

    /// <summary>What one hangar had aboard at the start.</summary>
    private sealed class Load
    {
        internal int Choice;
    }

    internal static void Install(Harmony harmony)
    {
        Mod.Needs(typeof(Ship), typeof(Bay), typeof(Hangars));
        HarmonyMethod Ours(string name, int priority = Priority.Normal) => new HarmonyMethod(typeof(Hangars), name) { priority = priority };
        MethodInfo link = Mod.Method("Palisade", "LinkDeck"), embark = Mod.Method("Palisade", "Embark"), read = Mod.Method("Presets", "FromLoadout");
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: Ours(nameof(AfterList), AfterTheMod));
        harmony.Patch(link, prefix: Ours(nameof(BeforeLink)), finalizer: Ours(nameof(AfterLink)));
        harmony.Patch(embark, prefix: Ours(nameof(BeforeEmbark)));
        harmony.Patch(read, postfix: Ours(nameof(AfterRead)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: Ours(nameof(BeforeFitting), Priority.First));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(SavedLoadout), nameof(SavedLoadout.CreateLoadout), new[] { typeof(WeaponManager) }), prefix: Ours(nameof(BeforeReading), Priority.First));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.GetCurrentValue)), postfix: Ours(nameof(AfterValue)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.GetLoadoutFullValue)), postfix: Ours(nameof(AfterFullValue)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.VetLoadout)), prefix: Ours(nameof(SetPrices)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc)), postfix: Ours(nameof(AfterOffer), Priority.Last));
        if (AccessTools.TypeByName("ModpackBalance.ReadyLoadouts") is Type ready && AccessTools.DeclaredMethod(ready, "For") is MethodInfo loadouts)
            harmony.Patch(loadouts, postfix: Ours(nameof(AfterReady)));
    }

    // ---------- the two stations ----------

    private static void AfterList(Encyclopedia __instance)
    {
        try
        {
            for (int i = 0; i < Choices.Length; i++) MountOf(__instance, i);
            AircraftDefinition carrier = __instance.aircraft.FirstOrDefault(one => one != null && one.jsonKey == Mod.Key);
            if (carrier == null) throw new InvalidOperationException("its aircraft isn't in the game's list");
            AddStations(carrier);
            Plugin.Log.LogInfo($"{carrier.unitName}: two hangars to fill, {Choices.Length} choices each.");
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The hangars of the AC-91 can't be filled as a loadout, so the mod's own settings fill them: {e}");
        }
    }

    private static void AddStations(AircraftDefinition carrier)
    {
        Aircraft prefab = carrier.unitPrefab.GetComponent<Aircraft>();
        WeaponManager weapons = prefab.weaponManager;
        if (First(weapons) >= 0) return;
        if (weapons.hardpointSets.Length + 2 > Loadout.MAX_MOUNTS) throw new InvalidOperationException("it has no room for two more stations");
        weapons.hardpointSets = weapons.hardpointSets.Append(StationFor(prefab, Port)).Append(StationFor(prefab, Starboard)).ToArray();
        int length = weapons.hardpointSets.Length;
        Pad(carrier.aircraftParameters.DefaultPlayerLoadout, length);
        Fill(carrier.aircraftParameters.DefaultPlayerLoadout, length);
        // The author keeps one of them for long flights, without anything aboard.
        foreach (StandardLoadout ready in carrier.aircraftParameters.StandardLoadouts ?? new StandardLoadout[0])
        {
            Pad(ready?.loadout, length);
            if (ready != null && ready.Name != "Ferry") Fill(ready.loadout, length);
        }
    }

    private static HardpointSet StationFor(Aircraft prefab, string name)
    {
        UnitPart body = prefab.GetComponentsInChildren<UnitPart>(true).First();
        Transform place = new GameObject("PalisadeFixes_" + name).transform;
        place.SetParent(body.transform, false);
        var point = new Hardpoint { transform = place, part = body, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0], HardpointIndex = -1 };
        FieldInfo pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
        return new HardpointSet
        {
            name = name, SymmetryName = "", precludingHardpointSets = new List<byte>(),
            weaponOptions = new List<WeaponMount> { null }.Concat(mounts).ToList(), hardpoints = new List<Hardpoint> { point }
        };
    }

    /// <summary>A load that weighs nothing, shows nothing and shoots nothing. The mod adds the weight of what is aboard.</summary>
    private static WeaponMount MountOf(Encyclopedia book, int choice)
    {
        if (mounts[choice] != null) return mounts[choice];
        if (shelf == null)
        {
            shelf = new GameObject("PalisadeFixes shelf");
            shelf.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(shelf);
        }
        var (key, _, _, _, name, text) = Choices[choice];
        var nothing = new GameObject(Prefix + key);
        nothing.transform.SetParent(shelf.transform, false);
        WeaponMount mount = ScriptableObject.CreateInstance<WeaponMount>();
        mount.hideFlags = HideFlags.DontUnloadUnusedAsset;
        mount.name = mount.jsonKey = Prefix + key;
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

    /// <summary>The place of the port hangar among the stations; starboard comes right after it. Less than 0: another aircraft.</summary>
    internal static int First(WeaponManager weapons)
    {
        HardpointSet[] stations = weapons?.hardpointSets;
        int first = stations == null ? -1 : stations.Length - 2;
        return first >= 0 && stations[first]?.name == Port && stations[first + 1]?.name == Starboard ? first : -1;
    }

    /// <summary>Which choice this is, or -1.</summary>
    internal static int ChoiceOf(WeaponMount mount) => mount == null ? -1 : Array.IndexOf(mounts, mount);

    /// <summary>Loadouts from before these stations get two empty ones. The game would swap them for the standard one.</summary>
    internal static void Pad(Loadout loadout, int length)
    {
        if (loadout?.mounts == null || loadout.mounts.Count != length - 2) return;
        loadout.mounts.Add(Loadout.Mount.Empty);
        loadout.mounts.Add(Loadout.Mount.Empty);
    }

    /// <summary>The usual aircraft into hangars that are both empty.</summary>
    private static void Fill(Loadout loadout, int length)
    {
        if (loadout?.mounts == null || loadout.mounts.Count != length || loadout.mounts[length - 2].WeaponMount != null || loadout.mounts[length - 1].WeaponMount != null) return;
        loadout.mounts[length - 2] = new Loadout.Mount(mounts[UsualPort]);
        loadout.mounts[length - 1] = new Loadout.Mount(mounts[UsualStarboard]);
    }

    private static void AfterReady(AircraftDefinition definition, StandardLoadout[] __result)
    {
        if (definition == null || definition.jsonKey != Mod.Key || __result == null || mounts[UsualPort] == null) return;
        WeaponManager weapons = definition.unitPrefab.GetComponent<Aircraft>().weaponManager;
        if (First(weapons) < 0) return;
        foreach (StandardLoadout ready in __result) Fill(ready?.loadout, weapons.hardpointSets.Length);
    }

    private static void BeforeFitting(WeaponManager __instance, Aircraft ___aircraft)
    {
        if (___aircraft != null && ___aircraft.loadout != null && First(__instance) >= 0) Pad(___aircraft.loadout, __instance.hardpointSets.Length);
    }

    private static void BeforeReading(SavedLoadout __instance, WeaponManager weaponManager)
    {
        if (__instance.Selected == null || First(weaponManager) < 0 || __instance.Selected.Count != weaponManager.hardpointSets.Length - 2) return;
        __instance.Selected.Add(SavedMount.Empty);
        __instance.Selected.Add(SavedMount.Empty);
    }

    // ---------- prices ----------

    private static AircraftDefinition Definition(int choice) =>
        Encyclopedia.Lookup.TryGetValue(Choices[choice].Type, out UnitDefinition found) ? found as AircraftDefinition : null;

    /// <summary>Of one aircraft, in millions.</summary>
    private static float Price(int choice) => Definition(choice) is AircraftDefinition aircraft ? aircraft.value : 0f;

    /// <summary>Prices can change after the start of the game, so they are read whenever somebody looks.</summary>
    private static void SetPrices()
    {
        for (int i = 0; i < mounts.Length; i++)
            if (mounts[i] != null) mounts[i].emptyCost = Price(i) * Choices[i].Count;
    }

    private static void AfterOffer(FactionHQ hq, List<WeaponMount> outAvailable)
    {
        if (!outAvailable.Any(mount => ChoiceOf(mount) >= 0)) return;
        SetPrices();
        outAvailable.RemoveAll(mount => ChoiceOf(mount) is int choice && choice >= 0
            && !(Definition(choice) is AircraftDefinition aircraft && (hq == null || (bool)permitted.Invoke(null, new object[] { aircraft, hq }))));
    }

    /// <summary>What was paid for and is still aboard.</summary>
    internal static float Worth(int choice, int aboard) => Price(choice) * Mathf.Min(aboard, Choices[choice].Count);

    /// <summary>
    /// A flying carrier is worth what it has aboard, not what it took off with. So weapons can be loaded again without paying for the
    /// hangars twice, and whoever lands it gets back what is left.
    /// </summary>
    private static void AfterValue(WeaponManager __instance, Aircraft ___aircraft, ref float __result)
    {
        if (___aircraft == null || !___aircraft.networked || !Mod.Is(___aircraft) || First(__instance) is int first && first < 0) return;
        if (!Aboard(___aircraft, out float worth)) return;
        foreach (HardpointSet station in __instance.hardpointSets.Skip(First(__instance)))
            if (ChoiceOf(station.mount.WeaponMount) >= 0) __result -= station.mount.WeaponMount.emptyCost;
        __result += worth;
    }

    /// <summary>The game leaves loads without a weapon out of this sum, and compares it with the one above.</summary>
    private static void AfterFullValue(WeaponManager weaponManager, ref float __result)
    {
        if (First(weaponManager) >= 0 && Aboard(weaponManager.GetComponentInParent<Aircraft>(), out float worth)) __result += worth;
    }

    /// <summary>False until the hangars have been filled.</summary>
    private static bool Aboard(Aircraft carrier, out float worth)
    {
        worth = 0f;
        Component ship = Ship.Of(carrier);
        object[] bays = ship == null ? null : Ship.Bays(ship);
        if (bays == null || bays.Any(bay => bay == null || !loads.TryGetValue(bay, out _))) return false;
        foreach (object bay in bays)
            if (loads.TryGetValue(bay, out Load load) && load.Choice >= 0) worth += Worth(load.Choice, Bay.Stock(bay));
        return true;
    }

    // ---------- filling them ----------

    private static void BeforeLink() => linking = true;
    private static void AfterLink() => linking = false;

    /// <summary>The mod fills its hangars when the carrier appears, and again when somebody chooses a wing on its own panel.</summary>
    private static bool BeforeEmbark(Component __instance)
    {
        if (!linking) return true;
        try
        {
            return !Embark(__instance);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The AC-91's hangars don't get what was chosen, so the mod's own settings fill them: {e}");
            return true;
        }
    }

    /// <summary>False if this carrier hasn't got our stations.</summary>
    private static bool Embark(Component ship)
    {
        Aircraft carrier = Ship.Plane(ship);
        int first = First(carrier.weaponManager);
        if (first < 0) return false;
        object[] bays = Ship.Bays(ship);
        var report = new List<string>();
        for (int side = 0; side < 2; side++)
        {
            int choice = carrier.loadout != null && first + side < carrier.loadout.mounts.Count ? ChoiceOf(carrier.loadout.mounts[first + side].WeaponMount) : -1;
            if (choice >= 0 && (Definition(choice) == null || !(bool)permitted.Invoke(null, new object[] { Definition(choice), carrier.NetworkHQ }))) choice = -1;
            if (choice >= 0) Bay.Fill(bays[side], Array.IndexOf(types, Choices[choice].Type), KitOf(choice), Choices[choice].Count);
            else Bay.Fill(bays[side], 0, 0, 0);
            loads.Remove(bays[side]);
            loads.Add(bays[side], new Load { Choice = choice });
            report.Add(choice < 0 ? "nothing" : Choices[choice].Name);
        }
        Plugin.Log.LogInfo($"{carrier.definition.unitName} has aboard: {report[0]} to port, {report[1]} to starboard.");
        return true;
    }

    /// <summary>The number of the mod's own loadout with this name, or 0 for the usual one.</summary>
    private static int KitOf(int choice)
    {
        string wanted = Choices[choice].Kit;
        AircraftDefinition aircraft = Definition(choice);
        if (wanted == null) return 0;
        int count = (int)kits.Invoke(null, new object[] { aircraft });
        for (int i = 0; i < count; i++)
            if ((string)kitName.Invoke(null, new object[] { aircraft, i }) == wanted) return i;
        Plugin.Log.LogWarning($"{aircraft.unitName} has no loadout \"{wanted}\" in the AC-91's mod, so it flies with its usual one.");
        return 0;
    }

    /// <summary>What the drones of this hangar are armed for, as the name of a drone rack.</summary>
    internal static string RackOf(object bay) => loads.TryGetValue(bay, out Load load) && load.Choice >= 0 && Choices[load.Choice].Kit == "Ground attack" ? GroundRack : AirRack;

    /// <summary>The wingmen of a fighter (Drone Orders) start from an airbase. One in this hangar can't bring any.</summary>
    private static void AfterRead(object __result)
    {
        if (__result == null) return;
        var loaded = (string[])AccessTools.Field(__result.GetType(), "mounts").GetValue(__result);
        for (int i = 0; loaded != null && i < loaded.Length; i++)
            if (loaded[i] != null && loaded[i].StartsWith("droneorders_wingmen_", StringComparison.Ordinal)) loaded[i] = "";
    }
}
