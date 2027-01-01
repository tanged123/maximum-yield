using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace PalisadeFixes;

/// <summary>
/// Makes the mod's aircraft into a flying ship, once, before the first one flies: fixed weapons, armour part by part, fires where it is
/// hit, and our <see cref="Captain"/> and <see cref="Wreck"/> aboard.
/// </summary>
internal static class Refit
{
    /// <summary>
    /// Under the chin to both sides, under the stern looking aft, and two on the back: from below, the hull hides everything that comes from
    /// more than a few degrees above, such as a long-range missile at the end of its climb. At.y is the hull's skin there,
    /// measured on the mod's model; <see cref="Seat"/> puts the top of the mount against it.
    /// </summary>
    internal static readonly (string Name, string Part, Vector3 At, float Yaw, bool OnTop)[] Lasers =
    {
        ("Port bow laser", "BOW", new Vector3(-3f, BowSkin, 48f), 0f, false), ("Starboard bow laser", "BOW", new Vector3(3f, BowSkin, 48f), 0f, false),
        ("Port stern laser", "STERN", new Vector3(-12f, SternSkin, -31f), 180f, false), ("Starboard stern laser", "STERN", new Vector3(12f, SternSkin, -31f), 180f, false),
        ("Forward dorsal laser", "BOW", new Vector3(0f, 10.78f, 40f), 0f, true), ("Aft dorsal laser", "STERN", new Vector3(0f, 6.37f, -20f), 180f, true)
    };
    private const float BowSkin = -5.4f, SternSkin = -3.15f;

    /// <summary>The same for the pods at the mod's own stations 1 to 4: ECM and jammer under each wing root.</summary>
    private static readonly float[] podSkin = { -2.95f, -2.4f, -2.95f, -2.4f };

    /// <summary>The mod's five stations in its order, then the lasers.</summary>
    private static readonly string[] stores = { "Radar_CJ1", "ECMPod1", "JammingPod1", "ECMPod1", "JammingPod1", Laser, Laser, Laser, Laser, Laser, Laser };
    private const string Laser = "laser_CargoJet1";

    /// <summary>
    /// How much blast each part stands, as the game's blast tolerance (the C-75 has 40). About six medium missiles put out the engines of
    /// one side, a dozen in the middle break the keel. Parts that aren't named keep the C-75's.
    /// </summary>
    private static readonly Dictionary<string, float> tolerance = new Dictionary<string, float>
    {
        ["KEEL"] = 160f, ["BOW"] = 160f, ["STERN"] = 200f, ["PLENUM"] = 60f, ["ROOT"] = 60f, ["MID"] = 60f, ["ENGINE"] = 14f, ["BAY"] = 30f
    };

    /// <summary>Where the C-75's engine fires may break out.</summary>
    private static readonly string[] burning = { "BOW", "STERN", "PLENUM", "ENGINE", "BAY", "ROOT" };

    private static bool done;

    /// <summary>The mod registers its aircraft some time after the game has read its list, so this asks until it is there.</summary>
    internal static void Tick()
    {
        if (done || Encyclopedia.Lookup == null || !Encyclopedia.Lookup.TryGetValue(Mod.Key, out UnitDefinition found) || found?.unitPrefab == null) return;
        done = true;
        try
        {
            Install((AircraftDefinition)found);
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The AC-91 stays as its author made it, without our weapons and crew: {e}");
        }
    }

    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)),
            prefix: new HarmonyMethod(typeof(Refit), nameof(BeforeFitting)) { priority = Priority.First });

    private static void Install(AircraftDefinition ship)
    {
        Aircraft prefab = ship.unitPrefab.GetComponent<Aircraft>();
        Dictionary<string, AeroPart> parts = Parts(prefab);
        bool whole = Step("its weapons", () => Arm(ship, prefab, parts));
        whole &= Step("its lasers' numbers in the log", () => Plugin.Log.LogInfo($"AC-91 lasers, {Lasers.Length} of the C-75's: {PointDefence.Numbers(Encyclopedia.WeaponLookup[Laser])}."));
        whole &= Step("its armour", () => Armour(parts));
        whole &= Step("its fires", () => Fires(parts));
        whole &= Step("all that its crew needs", () => Captain.Check(parts));
        whole &= Step("its wreck and crew", () => { ship.unitPrefab.AddComponent<PointDefence>(); ship.unitPrefab.AddComponent<Wreck>(); ship.unitPrefab.AddComponent<Captain>(); });
        ship.description = "A flying carrier with eight engines and a span of 268 m. It circles behind the front with 48 drones aboard, fires missiles at ships, bases and aircraft, and shoots down what is fired at it. "
            + "Its engines, hangars, launchers, lasers and radar can be destroyed one by one. It goes down once five engines or a wing are lost, or its keel or bow breaks.";
        if (whole) Plugin.Log.LogInfo($"{ship.unitName} is a flying ship now: {prefab.weaponManager.hardpointSets.Length} stations, {parts.Count} parts.");
    }

    /// <summary>One step that fails leaves the others alone: without its lasers it can still fight and fall.</summary>
    private static bool Step(string what, Action step)
    {
        try
        {
            step();
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.LogError($"The AC-91 goes without {what}: {e}");
            return false;
        }
    }

    /// <summary>By the names that the mod gives them. The hull's middle is the aircraft itself.</summary>
    internal static Dictionary<string, AeroPart> Parts(Aircraft aircraft) => aircraft.GetComponentsInChildren<AeroPart>(true)
        .GroupBy(part => part.gameObject == aircraft.gameObject ? "KEEL" : part.name).ToDictionary(same => same.Key, same => same.First());

    /// <summary>ENGINE for ENGINE.S.01.</summary>
    internal static string Kind(string part) => part.Split('.')[0];

    // ---------- weapons ----------

    private static void Arm(AircraftDefinition ship, Aircraft prefab, Dictionary<string, AeroPart> parts)
    {
        WeaponManager weapons = prefab.weaponManager; // not on the same object as the aircraft
        if (weapons.hardpointSets.Length != stores.Length - Lasers.Length) throw new InvalidOperationException($"it has {weapons.hardpointSets.Length} stations instead of {stores.Length - Lasers.Length}");
        WeaponMount[] mounts = stores.Select(key => Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) ? mount : throw new KeyNotFoundException(key)).ToArray();
        weapons.hardpointSets = weapons.hardpointSets.Concat(Lasers.Select(laser => Station(laser.Name, prefab.transform, parts[laser.Part], laser.At, Quaternion.Euler(0f, laser.Yaw, laser.OnTop ? 180f : 0f), weapons.hardpointSets[0]))).ToArray();
        for (int i = 1; i < mounts.Length; i++)
        {
            int laser = i - 1 - podSkin.Length;
            if (laser < 0) Seat(weapons.hardpointSets[i], mounts[i], prefab.transform, podSkin[i - 1], 0.1f, false);
            else Seat(weapons.hardpointSets[i], mounts[i], prefab.transform, Lasers[laser].At.y, 0.6f, Lasers[laser].OnTop);
        }
        for (int i = 0; i < mounts.Length; i++) weapons.hardpointSets[i].weaponOptions = new List<WeaponMount> { mounts[i] };
        var loadout = new Loadout(mounts.Select(mount => new Loadout.Mount(mount)).ToList());
        AircraftParameters its = ship.aircraftParameters;
        its.DefaultPlayerLoadout = loadout;
        its.StandardLoadouts = new[] { new StandardLoadout { Name = "Flying ship", loadout = loadout, FuelRatio = 0.8f } };
        prefab.loadout = loadout;
    }

    private static HardpointSet Station(string name, Transform ship, UnitPart part, Vector3 at, Quaternion turn, HardpointSet like)
    {
        Transform place = new GameObject("PalisadeFixes " + name).transform;
        place.SetParent(part.transform, false);
        place.SetPositionAndRotation(ship.TransformPoint(at), ship.rotation * turn);
        var point = new Hardpoint { transform = place, part = part, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0], HardpointIndex = -1 };
        var pylons = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        pylons.SetValue(point, Array.CreateInstance(pylons.FieldType.GetElementType(), 0));
        return new HardpointSet
        {
            name = name, SymmetryName = "", precludingHardpointSets = new List<byte>(), dimensions = like.dimensions, massLimit = like.massLimit,
            hardpoints = new List<Hardpoint> { point }
        };
    }

    /// <summary>Moves a station up or down until the top of what hangs there is so many metres inside the hull. A round laser turret needs more than a
    /// pylon, or it touches the hull in one point and seems to float.</summary>
    private static void Seat(HardpointSet station, WeaponMount mount, Transform ship, float skin, float inside, bool onTop)
    {
        Transform place = station.hardpoints[0].transform, root = mount.prefab.transform;
        float top = float.MinValue, bottom = float.MaxValue;
        foreach (MeshFilter shape in mount.prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (shape.sharedMesh == null || !(shape.GetComponent<MeshRenderer>() is MeshRenderer seen) || !seen.enabled) continue;
            Bounds box = shape.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                float y = root.InverseTransformPoint(shape.transform.TransformPoint(box.center + Vector3.Scale(box.extents, sign))).y;
                top = Mathf.Max(top, y);
                bottom = Mathf.Min(bottom, y);
            }
        }
        Vector3 at = ship.InverseTransformPoint(place.position);
        float before = at.y;
        if (top < bottom || top - bottom > 8f)
        {
            Plugin.Log.LogWarning($"AC-91 {station.name}: {mount.name} isn't seated, its shape runs from {bottom:0.0} to {top:0.0} m.");
            return;
        }
        at.y = onTop ? skin - inside + top : skin + inside - top; // on top it hangs upside down
        place.position = ship.TransformPoint(at);
        Plugin.Log.LogInfo($"AC-91 {station.name}: {mount.name} ({bottom:0.0} to {top:0.0} m) sits at {at.y:0.0} m instead of {before:0.0} m, the hull is at {skin:0.0} m.");
    }

    /// <summary>Whatever a mission or a menu gives it, it flies with its own weapons.</summary>
    private static void BeforeFitting(Aircraft ___aircraft)
    {
        if (Mod.Is(___aircraft) && ___aircraft.definition.aircraftParameters.DefaultPlayerLoadout is Loadout own) ___aircraft.Networkloadout = own;
    }

    // ---------- armour and fires ----------

    private static void Armour(Dictionary<string, AeroPart> parts)
    {
        var armour = AccessTools.Field(typeof(UnitPart), "armorProperties");
        foreach (var (name, part) in parts.Select(one => (one.Key, one.Value)))
        {
            if (!tolerance.TryGetValue(Kind(name), out float blast)) continue;
            ArmorProperties old = part.GetArmorProperties();
            armour.SetValue(part, new ArmorProperties
            {
                pierceArmor = old.pierceArmor, blastArmor = old.blastArmor, fireArmor = old.fireArmor, overpressureLimit = old.overpressureLimit,
                pierceTolerance = old.pierceTolerance * blast / Mathf.Max(old.blastTolerance, 0.01f), blastTolerance = blast, fireTolerance = old.fireTolerance * 4f
            });
        }
    }

    /// <summary>Its author took all damage effects away. These are the C-75's own engine fires, at most two for one part.</summary>
    private static void Fires(Dictionary<string, AeroPart> parts)
    {
        DamageEffect[] fires = Encyclopedia.Lookup["CargoJet1"].unitPrefab.GetComponentsInChildren<UnitPart>(true)
            .Where(part => part.GetDamageEffects() != null).OrderByDescending(part => part.name.IndexOf("engine", StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(part => part.GetDamageEffects().Where(effect => effect?.prefab != null).OrderBy(effect => effect.threshold).Take(2).ToArray()).FirstOrDefault(some => some.Length > 0);
        if (fires == null)
        {
            Plugin.Log.LogWarning("The C-75 has no fires to borrow, so the AC-91 doesn't burn.");
            return;
        }
        foreach (string name in parts.Keys.Where(name => burning.Contains(Kind(name))))
            parts[name].GetDamageEffects().AddRange(fires.Select((fire, i) => new DamageEffect { prefab = fire.prefab, threshold = i == 0 ? 0f : 45f }));
    }
}
