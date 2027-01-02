using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mantis;

/// <summary>
/// Finishes the author's prototype in memory, before the first one flies. It comes without a price, eyes, countermeasures, armour and
/// loadouts, and its description says so itself. What is fitted here is the game's own equipment. Price, rank and radar signature come
/// from units/aircraft.toml through Modpack Balance.
/// </summary>
internal static class Prototype
{
    internal const string Key = "MQ53Mantis";

    /// <summary>The Q-4D, for its flares and hit sound.</summary>
    private const string Donor = "UCAV1";

    internal const string Inner = "Inner wings", Outer = "Outer wings";

    private const string Description =
        "A large, slow drone that stays up for hours. Its camera finds ground units from 18 km away, its laser marks three targets at once, and it "
        + "carries up to 1,500 kg of missiles, guided rockets and bombs under its wings. It cannot dogfight and turns gently, so it works "
        + "from a distance and at medium height, where there is no strong air defence. Rockets in its belly can shorten take-off and landing.";

    /// <summary>What each pair of pylons takes. Up to 540 kg inside, 290 kg outside; the long wings would carry no more at their ends.</summary>
    private static readonly (string Station, string[] Keys)[] weapons =
    {
        (Inner, new[]
        {
            "AGM1_single", "AGM1_double", "AGM1_triple", "AGM2_6Pod", "AGM_heavy_single", "AGM_heavyx2", "AGM_scanner1_double_compact", "RocketPod1_single",
            "Rocket2_4Pod", "bomb_125_double", "bomb_125_triple", "bomb_250_single", "bomb_250_glide_single", "bomb_250_glide_double", "bomb_500_single",
            "bomb_500_glide_single", "bomb_glide1_double", "bomb_glide1_triple"
        }),
        (Outer, new[]
        {
            "AGM1_single", "AGM1_double", "AGM_heavy_single", "AGM_scanner1_double_compact", "RocketPod1_single", "Rocket2_4Pod", "bomb_125_single",
            "bomb_125_double", "bomb_250_single", "bomb_250_glide_single", "bomb_glide1_single", "bomb_glide1_double", "IRMS1_single", "IRMS1_double"
        })
    };

    /// <summary>For computer pilots until Modpack Balance adds the pack's own: inner and outer pylons.</summary>
    private const string FirstInner = "AGM_heavy_single", FirstOuter = "AGM1_double";

    /// <summary>Does every step that it can. One that fails is named in the log and leaves the others alone.</summary>
    internal static void Finish(AircraftDefinition drone, Aircraft donor)
    {
        Aircraft prefab = drone.unitPrefab.GetComponent<Aircraft>();
        bool whole = Step("its numbers", () => Numbers(drone, prefab));
        whole &= Step("its engine", () => Engine(prefab));
        whole &= Step("its landing gear", () => Gear(prefab));
        whole &= Step("its armour", () => Armour(prefab, donor));
        whole &= Step("its camera", () => Camera(prefab));
        whole &= Step("its laser", () => Laser(prefab));
        whole &= Step("its flares", () => Flares(prefab, donor));
        whole &= Step("its weapons", () => Arm(drone, prefab));
        whole &= Step("its new exhaust", () => Look.Exhaust.Put(prefab));
        whole &= Step("its new paint", () => Look.Paint.Put(prefab, donor));
        if (whole) Plugin.Log.LogInfo($"{drone.unitName} is finished: camera, laser, flares, armour, weapons, exhaust and paint fitted");
    }

    private static bool Step(string what, Action step)
    {
        try
        {
            step();
            return true;
        }
        catch (Exception problem)
        {
            Plugin.Log.LogError($"The MQ-53 goes without {what}: {problem}");
            return false;
        }
    }

    private static void Numbers(AircraftDefinition drone, Aircraft prefab)
    {
        drone.description = Description;
        // Good against the ground, hardly any against aircraft. The game's computers weigh their targets and their own purchases by this.
        drone.roleIdentity = new RoleIdentity { antiSurface = 0.7f, antiAir = 0.1f };
        drone.armorTier = 1f;
        drone.damageTolerance = 1f;
        drone.manpower = 1f;
        drone.iconSize = 1f;
        drone.mapIconSize = 1.2f;
        drone.maxEditorHeight = 10000f;
        drone.aircraftInfo.maxSpeed = Rules.TopSpeed;
        drone.aircraftInfo.stallSpeed = Rules.StallSpeed;
        drone.aircraftInfo.maneuverability = Rules.GLimit;
        drone.aircraftInfo.maxWeight = Rules.MaxWeight;

        AircraftParameters its = drone.aircraftParameters;
        its.aircraftGLimit = Rules.GLimit;
        its.maxSpeed = Rules.TopSpeed / 3.6f;
        // For the full weight: it stalls at 47 m/s then. The game lowers the landing speed for a lighter one.
        its.takeoffSpeed = 55f;
        its.landingSpeed = 52f;
        its.shortLandingSpeed = 50f;
        its.approachSpeed = 65f;
        its.takeoffDistance = 600f; // 525 by the sum, with everything aboard

        ControlsFilter controls = prefab.GetControlsFilter();
        object wire = Methods.Field(typeof(ControlsFilter), "flyByWire").GetValue(controls);
        Methods.Field(wire.GetType(), "gLimitPositive").SetValue(wire, Rules.GLimit);

        Methods.Field(typeof(CountermeasureManager), "aircraft").SetValue(prefab.countermeasureManager, prefab);
    }

    private static void Engine(Aircraft prefab) =>
        Methods.Field(typeof(Turbofan), "speedThrust").SetValue(Only<Turbofan>(prefab), new AnimationCurve(Straight(Rules.Engine)));

    /// <summary>Keys whose slopes make straight lines between the points.</summary>
    internal static Keyframe[] Straight((float X, float Y)[] points)
    {
        float Slope(int i) => i < 0 || i >= points.Length - 1 ? 0f : (points[i + 1].Y - points[i].Y) / (points[i + 1].X - points[i].X);
        return points.Select((point, i) => new Keyframe(point.X, point.Y, Slope(i - 1), Slope(i))).ToArray();
    }

    private static void Gear(Aircraft prefab)
    {
        FieldInfo limit = Methods.Field(typeof(LandingGear), "maxCompression"), steering = Methods.Field(typeof(LandingGear), "steering");
        LandingGear[] legs = prefab.GetComponentsInChildren<LandingGear>(true);
        if (legs.Length != 3) throw new InvalidOperationException($"{legs.Length} legs instead of 3");
        foreach (LandingGear leg in legs)
        {
            float travel = (bool)steering.GetValue(leg) ? Rules.NoseGearTravel : Rules.MainGearTravel;
            if ((float)limit.GetValue(leg) < travel) limit.SetValue(leg, travel);
        }
    }

    private static void Armour(Aircraft prefab, Aircraft donor)
    {
        FieldInfo armour = Methods.Field(typeof(UnitPart), "armorProperties"), sound = Methods.Field(typeof(UnitPart), "hitSound"), impact = Methods.Field(typeof(UnitPart), "impactDamage");
        object heard = sound.GetValue(donor.cockpit);
        foreach (AeroPart part in prefab.GetComponentsInChildren<AeroPart>(true))
        {
            bool body = part.gameObject == prefab.gameObject;
            armour.SetValue(part, new ArmorProperties
            {
                pierceArmor = body ? 15f : 5f, blastArmor = body ? 40f : 20f, pierceTolerance = body ? 10f : 5f, blastTolerance = 5f, overpressureLimit = body ? 10f : 5f
            });
            sound.SetValue(part, heard);
            if (body) impact.SetValue(part, new ImpactDamage { threshold = 20f, multiplier = 1f }); // as on the Q-4D: a crash counts
        }
    }

    private static void Camera(Aircraft prefab)
    {
        var eye = prefab.gameObject.AddComponent<TargetDetector>();
        Set(eye, "attachedUnit", prefab);
        Set(eye, "scanner", Place(prefab, "Sensor"));
        Set(eye, "checkInterval", 2f);
        Set(eye, "alertCheckInterval", 2f);
        Set(eye, "visualRange", Rules.SightRange);
        Set(eye, "magnification", Rules.Magnification);
        Set(eye, "maxSpeed", 2000f);
        FieldInfo rotators = Methods.Field(typeof(TargetDetector), "rotators");
        rotators.SetValue(eye, Array.CreateInstance(rotators.FieldType.GetElementType(), 0));
        prefab.EOTS = eye;
    }

    private static void Laser(Aircraft prefab)
    {
        // It points from the object that it sits on, so it sits at the camera under the nose.
        var laser = Place(prefab, "Sensor").gameObject.AddComponent<LaserDesignator>();
        Set(laser, "unitPart", prefab.cockpit);
        Set(laser, "aircraft", prefab);
        Set(laser, "maxTargets", Rules.LaserTargets);
        Set(laser, "range", Rules.LaserRange);
    }

    private static void Flares(Aircraft prefab, Aircraft donor)
    {
        FlareEjector from = donor.GetComponentInChildren<FlareEjector>(true) ?? throw new InvalidOperationException("the Q-4D has no flares");
        var flares = prefab.gameObject.AddComponent<FlareEjector>();
        foreach (string same in new[] { "flarePrefab", "ejectionVelocity", "ejectionVelocityVariance", "ejectionInterval", "ejectionSound", "ejectionVolume" })
        {
            FieldInfo field = Methods.Field(typeof(FlareEjector), same);
            field.SetValue(flares, field.GetValue(from));
        }
        flares.displayName = from.displayName;
        flares.displayImage = from.displayImage;
        flares.ammo = Rules.Flares;
        flares.aircraft = prefab;
        Set(flares, "ejectionGrouping", 2);
        FieldInfo doors = Methods.Field(typeof(FlareEjector), "flareDoors");
        doors.SetValue(flares, Array.CreateInstance(doors.FieldType.GetElementType(), 0));
        // The rear camera's place above the exhaust, which looks back.
        Set(flares, "ejectionPoints", new[] { new FlareEjector.EjectionPoint { part = prefab.cockpit, transform = Place(prefab, "camMountRear") } });
    }

    private static void Arm(AircraftDefinition drone, Aircraft prefab)
    {
        HardpointSet[] sets = prefab.weaponManager.hardpointSets;
        foreach ((string station, string[] keys) in weapons)
        {
            HardpointSet set = sets.FirstOrDefault(one => one.name == station) ?? throw new InvalidOperationException($"no station {station}");
            WeaponMount[] found = keys.Select(Mount).ToArray();
            set.weaponOptions = new List<WeaponMount> { null }.Concat(found).ToList(); // null is the empty pylon
        }
        // The game's own pilots take one of these. Everybody else is offered the pack's.
        var first = new Loadout(sets.Select(set => new Loadout.Mount(set.name == Inner ? Mount(FirstInner) : set.name == Outer ? Mount(FirstOuter) : null)).ToList());
        drone.aircraftParameters.StandardLoadouts = new[] { new StandardLoadout { Name = "Close support", loadout = first, FuelRatio = 1f } };
        drone.aircraftParameters.DefaultPlayerLoadout = first;
    }

    private static WeaponMount Mount(string key) =>
        Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) ? mount : throw new KeyNotFoundException($"the game has no weapon {key}");

    private static T Only<T>(Aircraft prefab) where T : Component => prefab.GetComponentInChildren<T>(true) ?? throw new InvalidOperationException($"no {typeof(T).Name}");

    private static Transform Place(Aircraft prefab, string name) =>
        prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(place => place.name == name) ?? throw new InvalidOperationException($"no place named {name}");

    private static void Set(object owner, string field, object value) => Methods.Field(owner.GetType(), field).SetValue(owner, value);
}
