using System;
using System.Collections.Generic;
using System.Linq;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// The three variants of the Mantis. Each is a copy of an aircraft that is already in memory, changed there and entered in the game's list
/// under its own key, so no file of the mod's author is changed or included. One that fails is left out, and the others stay.
/// </summary>
internal static class FamilyList
{
    internal const string Sea = "MY_MQ53N", High = "MY_RQ53", Little = "MY_MQ53L";

    private static AircraftDefinition[] built;

    /// <summary>Equipment of our own that they carry, and the racks that the small one hangs on.</summary>
    private static readonly List<WeaponMount> mounts = new List<WeaponMount>();

    /// <summary>Those that exist.</summary>
    internal static AircraftDefinition[] Built => built ?? Array.Empty<AircraftDefinition>();

    internal static bool Has(Unit unit, string key) => unit != null && unit.definition != null && unit.definition.jsonKey == key;

    /// <summary>Called whenever the game has filled its list, which then needs the variants again.</summary>
    internal static void Enter(Encyclopedia book, AircraftDefinition mantis, AircraftDefinition hammerhead)
    {
        if (built == null)
        {
            built = new[]
            {
                Try("MQ-53N Sea Mantis", () => SeaMantis.Build(mantis, hammerhead)), Try("RQ-53 Mantis", () => HighMantis.Build(mantis, hammerhead)),
                Try("MQ-53L Mantis", () => LittleMantis.Build(mantis, hammerhead))
            }.Where(one => one != null).ToArray();
            Plugin.Log.LogInfo($"The Mantis family has {built.Length} of 3 variants: {string.Join(", ", built.Select(one => one.unitName))}");
        }
        foreach (AircraftDefinition one in built.Where(one => !Encyclopedia.Lookup.ContainsKey(one.jsonKey)))
        {
            Number(book, one);
            book.aircraft.Add(one);
            Encyclopedia.Lookup.Add(one.jsonKey, one);
        }
        foreach (WeaponMount mount in mounts.Where(mount => !Encyclopedia.WeaponLookup.ContainsKey(mount.jsonKey)))
        {
            Number(book, mount);
            book.weaponMounts.Add(mount);
            Encyclopedia.WeaponLookup.Add(mount.jsonKey, mount);
        }
        book.SortByValue();
        Methods.Field(typeof(Encyclopedia), "aircraftAndVehiclesCache").SetValue(book, null);
    }

    internal static void Offer(WeaponMount mount) => mounts.Add(mount);

    /// <summary>A mount of our own under a key of our own, with the numbers of one that the game has.</summary>
    internal static WeaponMount Mount(WeaponMount like, string key, string name, string description, GameObject prefab)
    {
        WeaponMount mount = UnityEngine.Object.Instantiate(like);
        mount.name = mount.jsonKey = key;
        mount.mountName = name;
        mount.description = description;
        mount.prefab = prefab;
        mount.dontAutomaticallyAddToEncyclopedia = true;
        mount.emptyCost = mount.emptyMass = mount.emptyDrag = mount.emptyRCS = mount.mass = mount.drag = mount.RCS = 0f;
        return mount;
    }

    private static AircraftDefinition Try(string name, Func<AircraftDefinition> build)
    {
        try
        {
            return build();
        }
        catch (Exception problem)
        {
            Plugin.Log.LogError($"No {name}: {problem}");
            return null;
        }
    }

    private static void Number<T>(Encyclopedia book, T entry) where T : INetworkDefinition
    {
        entry.LookupIndex = book.IndexLookup.Count;
        book.IndexLookup.Add(entry);
    }

    /// <summary>What tells a variant from the aircraft it is copied from.</summary>
    internal struct Card
    {
        internal string Key, Name, Code, Description;
        internal int NetworkId;
        internal float Price, RadarSize, MaxWeight, TopSpeed, StallSpeed, GLimit, Length, Width, Height;
        internal int Rank;
        internal RoleIdentity Role;
    }

    /// <summary>Copies an aircraft. The copy waits under an object that is switched off, so none of its scripts run.</summary>
    internal static AircraftDefinition Copy(AircraftDefinition from, Card card, Action<Aircraft, AircraftDefinition, Transform> change)
    {
        if (Resources.FindObjectsOfTypeAll<NetworkIdentity>().Any(other => other.PrefabHash == card.NetworkId))
            throw new InvalidOperationException("another mod uses its network number");
        var shelf = new GameObject(card.Key + "_Templates");
        shelf.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(shelf);
        try
        {
            AircraftDefinition definition = UnityEngine.Object.Instantiate(from);
            GameObject prefab = UnityEngine.Object.Instantiate(from.unitPrefab, shelf.transform, false);
            prefab.name = card.Key;
            prefab.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            prefab.SetActive(true);
            prefab.GetComponent<NetworkIdentity>().PrefabHash = card.NetworkId;
            Aircraft aircraft = prefab.GetComponent<Aircraft>();
            ((Unit)aircraft).definition = definition;
            definition.unitPrefab = prefab;
            definition.aircraftParameters = UnityEngine.Object.Instantiate(from.aircraftParameters);
            Describe(definition, card);
            aircraft.RCS = card.RadarSize;
            change(aircraft, definition, shelf.transform);
            definition.mass = definition.aircraftInfo.emptyWeight = Weigh(prefab); // the game can't weigh an aircraft that is switched off
            return definition;
        }
        catch
        {
            UnityEngine.Object.Destroy(shelf);
            throw;
        }
    }

    private static void Describe(AircraftDefinition definition, Card card)
    {
        definition.name = definition.jsonKey = definition.WorkshopTag = card.Key;
        definition.unitName = card.Name;
        definition.code = card.Code;
        definition.description = card.Description;
        definition.value = card.Price;
        definition.radarSize = card.RadarSize;
        definition.roleIdentity = card.Role;
        definition.length = card.Length;
        definition.width = card.Width;
        definition.height = card.Height;
        definition.aircraftInfo = new AircraftInfo { maxWeight = card.MaxWeight, maxSpeed = card.TopSpeed, stallSpeed = card.StallSpeed, maneuverability = card.GLimit };
        definition.aircraftParameters.name = card.Key + "_Parameters";
        definition.aircraftParameters.aircraftName = card.Name;
        definition.aircraftParameters.rankRequired = card.Rank;
        definition.aircraftParameters.aircraftGLimit = card.GLimit;
        definition.aircraftParameters.maxSpeed = card.TopSpeed / 3.6f;
    }

    internal static float Weigh(GameObject prefab) => prefab.GetComponentsInChildren<UnitPart>(true).Sum(part => part.GetMass());

    /// <summary>A carrier asks a drone's prefab for its weight. The game only adds up what is switched on, and the templates aren't.</summary>
    internal static bool BeforeWeigh(Unit __instance, ref float __result)
    {
        if (__instance.gameObject.activeInHierarchy || !Built.Any(one => one.unitPrefab == __instance.gameObject)) return true;
        __result = Weigh(__instance.gameObject);
        return false;
    }

    /// <summary>The G limit of the flight controls. The copy has controls of its own.</summary>
    internal static void Limit(Aircraft aircraft, float g)
    {
        object wire = Methods.Field(typeof(ControlsFilter), "flyByWire").GetValue(aircraft.GetControlsFilter());
        Methods.Field(wire.GetType(), "gLimitPositive").SetValue(wire, g);
    }

    /// <summary>Multiplies a number of every such component.</summary>
    internal static void Scale<T>(Aircraft aircraft, string field, float factor, Func<T, bool> which = null) where T : Component
    {
        System.Reflection.FieldInfo its = Methods.Field(typeof(T), field);
        foreach (T one in aircraft.GetComponentsInChildren<T>(true).Where(one => which == null || which(one))) its.SetValue(one, (float)its.GetValue(one) * factor);
    }

    internal static void Add(Component one, string field, float more)
    {
        System.Reflection.FieldInfo its = Methods.Field(one.GetType(), field);
        its.SetValue(one, (float)its.GetValue(one) + more);
    }

    /// <summary>What is left of the thrust at each speed.</summary>
    internal static void Engine(Aircraft aircraft, (float Speed, float Thrust)[] curve)
    {
        Turbofan engine = aircraft.GetComponentInChildren<Turbofan>(true) ?? throw new InvalidOperationException("no engine");
        Methods.Field(typeof(Turbofan), "speedThrust").SetValue(engine, new AnimationCurve(Prototype.Straight(curve)));
    }

    /// <summary>A place for weapons without doors or a pylon of its own.</summary>
    internal static Hardpoint Pylon(Transform at, UnitPart part)
    {
        var point = new Hardpoint { transform = at, part = part, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0] };
        System.Reflection.FieldInfo options = Methods.Field(typeof(Hardpoint), "pylonOptions");
        options.SetValue(point, Array.CreateInstance(options.FieldType.GetElementType(), 0));
        return point;
    }

    /// <summary>For the game's own pilots until Modpack Balance adds the pack's: one ready-made loadout.</summary>
    internal static void Standard(AircraftDefinition definition, Aircraft aircraft, string name, Func<HardpointSet, string> key)
    {
        Loadout loadout = Arms(aircraft, key);
        definition.aircraftParameters.StandardLoadouts = new[] { new StandardLoadout { Name = name, loadout = loadout, FuelRatio = 1f } };
        definition.aircraftParameters.DefaultPlayerLoadout = loadout;
    }

    internal static Loadout Arms(Aircraft aircraft, Func<HardpointSet, string> key) => new Loadout(aircraft.weaponManager.hardpointSets
        .Select(set => key(set) is string wanted ? new Loadout.Mount(Find(wanted)) : new Loadout.Mount(null)).ToList());

    private static WeaponMount Find(string key) => mounts.FirstOrDefault(mount => mount.jsonKey == key) ?? Encyclopedia.WeaponLookup[key];
}
