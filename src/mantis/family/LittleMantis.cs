using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// The MQ-53L: a Mantis that other aircraft carry and release. Underneath it is a Q-4D, whose size, wheels, folding wings and pilot fit the
/// bays that launch drones, with a small engine and the Mantis's model over it.
/// </summary>
internal static class LittleMantis
{
    internal const string Missiles = "MY_MQ53L_AGM", Rockets = "MY_MQ53L_AGR";

    private const string Gear = "gearHinge_", Missile = "AGM1_single", Pod = "RocketPod1_single";

    /// <summary>The Q-4D's rack for a bay, which ours follow.</summary>
    private const string Rack = "UCAV1_internal_A2G";

    private const float RackPrice = 6f;

    internal static AircraftDefinition Build(AircraftDefinition mantis, AircraftDefinition hammerhead)
    {
        SmallSkin skin = null;
        AircraftDefinition built = FamilyList.Copy(hammerhead, new FamilyList.Card
        {
            Key = FamilyList.Little, Name = "MQ-53L Mantis", Code = "MQ-53L", NetworkId = 1530531403, Price = RackPrice, Rank = 1, RadarSize = 0.03f,
            MaxWeight = 2850f, TopSpeed = 650f, StallSpeed = 200f, GLimit = 5f, Length = 8.1f, Width = 11.1f, Height = 2f,
            Role = new RoleIdentity { antiSurface = 0.5f, antiAir = 0.1f },
            Description = "A small Mantis that waits folded in the bay of a larger aircraft. Once released it spreads its wings, looks for ground units with its camera, "
                + "marks one target with its laser and attacks with two light missiles or rocket pods. It is slow and cannot fight aircraft, but it costs a third of a "
                + "Q-4D, and its carrier can take it back and launch it again."
        }, (aircraft, definition, shelf) => skin = Change(aircraft, definition, mantis.unitPrefab, shelf));
        Transform templates = built.unitPrefab.transform.parent;
        FamilyList.Offer(MakeRack(built, skin, templates, Missiles, "MQ-53L Mantis (AGM)", Missile));
        FamilyList.Offer(MakeRack(built, skin, templates, Rockets, "MQ-53L Mantis (AGR)", Pod));
        Look.Breakup.Try(built.unitName, () => Look.Breakup.FitSmall(built.unitPrefab.GetComponent<Aircraft>(), skin)); // the racks above show it whole
        // Left folded, as the Q-4D is: that is how it stands in the AC-91's hangars, which draw it from here. In flight WingFold turns them.
        Quaternion[] folded = FoldedSkin.Folded(Layout.Carried);
        for (int i = 0; i < 2; i++) skin.Hinges[i].localRotation = folded[i];
        return built;
    }

    private static SmallSkin Change(Aircraft aircraft, AircraftDefinition definition, GameObject mantis, Transform shelf)
    {
        Transform prefab = aircraft.transform;
        Strip(prefab);
        var skin = new SmallSkin(mantis, shelf);
        skin.Root.SetParent(prefab, false);
        aircraft.gameObject.AddComponent<WingFold>().Set(aircraft, skin.Hinges, FoldedSkin.Folded(Layout.Carried), prefab.GetComponentsInChildren<FoldingWing>(true).First());
        aircraft.gameObject.AddComponent<HiddenGear>().Set(aircraft, prefab.GetComponentsInChildren<MeshRenderer>(true).Where(IsGear).ToArray());
        Move(prefab, "navlight_R_effects", skin.Hinges[0], 11.45f);
        Move(prefab, "navlight_L_effects", skin.Hinges[1], -11.45f);
        Look.Exhaust.Haze(aircraft.GetComponentInChildren<JetNozzle>(true), 0.3f, 0.45f, 0.22f, 0.16f);
        Find(prefab, "HeatBlur_R").position = SmallSkin.Place(0f, Look.Nozzle.Height, Look.Nozzle.Lip - Look.Nozzle.HazeBehind);
        Find(prefab, "cockpitViewPoint").position = SmallSkin.Place(0f, -0.9f, 4.8f);

        foreach (UnitPart part in prefab.GetComponentsInChildren<UnitPart>(true)) part.mass *= Rules.LittleMass;
        FamilyList.Scale<LandingGear>(aircraft, "springRate", Rules.LittleMass);
        FamilyList.Scale<LandingGear>(aircraft, "dampingRate", Rules.LittleMass);
        FamilyList.Scale<Turbofan>(aircraft, "staticThrust", Rules.LittleThrust / Rules.HammerheadThrust);
        FamilyList.Scale<Turbofan>(aircraft, "fuelConsumptionMin", 0.5f);
        FamilyList.Scale<Turbofan>(aircraft, "fuelConsumptionMax", 0.5f);
        FamilyList.Engine(aircraft, Rules.LittleEngine);
        FamilyList.Limit(aircraft, 5f);
        aircraft.GetComponentInChildren<FlareEjector>(true).ammo = 16;
        UnityEngine.Object.DestroyImmediate(aircraft.GetComponentInChildren<RadarJammer>(true));

        var eye = (TargetDetector)aircraft.EOTS;
        Methods.Field(typeof(TargetDetector), "visualRange").SetValue(eye, 12000f);
        Methods.Field(typeof(TargetDetector), "magnification").SetValue(eye, 2f);
        Transform ball = New("Camera", prefab, SmallSkin.Place(0f, -1.05f + Layout.BallUp, 4.2f));
        var laser = ball.gameObject.AddComponent<LaserDesignator>();
        Methods.Field(typeof(LaserDesignator), "unitPart").SetValue(laser, aircraft.cockpit);
        Methods.Field(typeof(LaserDesignator), "aircraft").SetValue(laser, aircraft);
        Methods.Field(typeof(LaserDesignator), "maxTargets").SetValue(laser, 1);
        Methods.Field(typeof(LaserDesignator), "range").SetValue(laser, 10000f);

        UnitPart hull = prefab.GetComponent<UnitPart>();
        aircraft.weaponManager.hardpointSets = new[]
        {
            new HardpointSet
            {
                name = "Wing roots", SymmetryName = "", precludingHardpointSets = new List<byte>(),
                weaponOptions = new List<WeaponMount> { null, Encyclopedia.WeaponLookup[Missile], Encyclopedia.WeaponLookup[Pod] },
                hardpoints = Pylons.Select((at, i) => FamilyList.Pylon(New("pylon" + i, prefab, at), hull)).ToList()
            }
        };
        FamilyList.Standard(definition, aircraft, "Close support", _ => Missile);
        definition.aircraftParameters.liveries = mantis.GetComponent<Aircraft>().definition.aircraftParameters.liveries.ToList();
        definition.aircraftParameters.maxSpeed = Rules.LittleTopSpeed;
        return skin;
    }

    /// <summary>Under the wings' roots, where the hull is wide and the folded wings leave room.</summary>
    private static readonly Vector3[] Pylons = { new Vector3(1.02f, -0.28f, 0.7f), new Vector3(-1.02f, -0.28f, 0.7f) };

    /// <summary>Takes the Q-4D's look off, all but its landing gear. The parts under it, which fly and collide, stay.</summary>
    private static void Strip(Transform prefab)
    {
        foreach (LODGroup group in prefab.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(group);
        foreach (MeshRenderer piece in prefab.GetComponentsInChildren<MeshRenderer>(true).Where(piece => !IsGear(piece)))
        {
            MeshFilter shape = piece.GetComponent<MeshFilter>();
            UnityEngine.Object.DestroyImmediate(piece);
            if (shape != null) UnityEngine.Object.DestroyImmediate(shape);
        }
        // Liveries are painted onto these, and the game doesn't expect one to be missing.
        foreach (UnitPart part in prefab.GetComponentsInChildren<UnitPart>(true))
            ((DamageMaterial)Methods.Field(typeof(UnitPart), "damageMaterial").GetValue(part)).renderers.Clear();
    }

    private static bool IsGear(MeshRenderer piece)
    {
        for (Transform at = piece.transform; at != null; at = at.parent)
            if (at.name.StartsWith(Gear)) return true;
        return false;
    }

    private static Transform Find(Transform prefab, string name) =>
        prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(place => place.name == name) ?? throw new InvalidOperationException($"the Q-4D has no {name}");

    /// <summary>The lights go to the ends of the new wings and fold with them.</summary>
    private static void Move(Transform prefab, string light, Transform hinge, float x)
    {
        Transform its = Find(prefab, light);
        its.SetParent(hinge, true);
        its.position = SmallSkin.Place(x, 0.24f, -2.4f);
    }

    private static Transform New(string name, Transform parent, Vector3 at)
    {
        Transform place = new GameObject(name).transform;
        place.SetParent(parent, false);
        place.localPosition = at;
        return place;
    }

    /// <summary>
    /// The drone as it hangs in a bay. The game would copy its look from the drone, but it finds nothing on one that is switched off, as ours
    /// is. So the look hangs on the rack itself, folded.
    /// </summary>
    private static WeaponMount MakeRack(AircraftDefinition drone, SmallSkin skin, Transform shelf, string key, string name, string weapon)
    {
        WeaponMount like = Encyclopedia.WeaponLookup[Rack];
        GameObject prefab = UnityEngine.Object.Instantiate(like.prefab, shelf, false);
        prefab.name = key;
        MountedUnit hangs = prefab.GetComponentInChildren<MountedUnit>(true) ?? throw new InvalidOperationException("the Q-4D's rack is empty");

        WeaponMount mount = FamilyList.Mount(like, key, name, drone.description, prefab);
        WeaponInfo info = UnityEngine.Object.Instantiate(like.info);
        info.name = key;
        info.weaponName = name;
        info.shortName = drone.code;
        info.description = drone.description;
        info.costPerRound = RackPrice;
        info.massPerRound = drone.mass;
        info.effectiveness = new RoleIdentity();
        mount.info = info;
        mount.ammo = 1;
        mount.mass = drone.mass;
        hangs.info = info;
        hangs.definition = drone;
        Aircraft its = drone.unitPrefab.GetComponent<Aircraft>();
        Methods.Field(typeof(MountedUnit), "loadout").SetValue(hangs, FamilyList.Arms(its, _ => weapon));

        Transform pose = New("pose", hangs.transform, drone.spawnOffset);
        Transform look = UnityEngine.Object.Instantiate(skin.Root.gameObject, pose, false).transform;
        Transform[] hinges = { look.Find(skin.Hinges[0].name), look.Find(skin.Hinges[1].name) };
        Quaternion[] folded = FoldedSkin.Folded(Layout.Carried);
        for (int i = 0; i < 2; i++) hinges[i].localRotation = folded[i];
        foreach (Vector3 at in Pylons) Show(Encyclopedia.WeaponLookup[weapon].prefab.transform, New("store", pose, at));
        hangs.gameObject.AddComponent<MountedPose>().Set(pose, hinges);
        return mount;
    }

    /// <summary>A weapon as one sees it, without anything that works.</summary>
    private static void Show(Transform weapon, Transform parent)
    {
        foreach (MeshRenderer piece in weapon.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!piece.enabled || !piece.TryGetComponent(out MeshFilter shape) || shape.sharedMesh == null) continue;
            Transform copy = Skins.Piece(piece.name, parent, shape.sharedMesh, piece.sharedMaterials).transform;
            copy.localPosition = weapon.InverseTransformPoint(piece.transform.position);
            copy.localRotation = Quaternion.Inverse(weapon.rotation) * piece.transform.rotation;
            copy.localScale = piece.transform.lossyScale;
        }
    }
}
