using System.Collections.Generic;
using System.Linq;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// The MQ-53N: the Mantis for carriers. Its wings fold up on deck, it has a tail hook and a radar for ships in a dome where the Mantis has
/// its landing rockets, and its inner pylons also take one anti-ship missile or torpedo each.
/// </summary>
internal static class SeaMantis
{
    private const string Hook = "TailHook_Trainer", Landing = "JAL Assist", Heavy = "AShM2_single";

    /// <summary>Weapons of other mods, in case they are there: the JSM, the SEA BREAKER and the MK 54 MAKO.</summary>
    private static readonly string[] Naval = { "EWP_JSM", "EWP_SEABREAKER", "ASW_MK54_1" };

    private static AircraftDefinition built;

    internal static AircraftDefinition Build(AircraftDefinition mantis, AircraftDefinition hammerhead) => built = FamilyList.Copy(mantis, new FamilyList.Card
    {
        Key = FamilyList.Sea, Name = "MQ-53N Sea Mantis", Code = "MQ-53N", NetworkId = 1530531401, Price = 26f, Rank = 2, RadarSize = 0.12f,
        MaxWeight = 6300f, TopSpeed = 590f, StallSpeed = 145f, GLimit = 4.5f, Length = mantis.length, Width = mantis.width, Height = mantis.height,
        Role = new RoleIdentity { antiSurface = 0.8f, antiAir = 0.1f, antiRadar = 0.1f },
        Description = "The Mantis for aircraft carriers, with a stronger hull, a tail hook and wings that fold up on deck. A radar in its belly finds ships from "
            + "40 km away, and under each inner wing it takes an anti-ship missile or a torpedo in place of the Mantis's other weapons. Like the Mantis it stays "
            + "up for hours, cannot dogfight and works best where there is no strong air defence."
    }, (aircraft, definition, shelf) =>
    {
        Change(aircraft, definition, shelf);
        Look.Breakup.Try(definition.unitName, () => Look.Breakup.Fit(aircraft, hammerhead.unitPrefab.GetComponent<Aircraft>()));
    });

    private static void Change(Aircraft aircraft, AircraftDefinition definition, Transform shelf)
    {
        Transform prefab = aircraft.transform;
        Wings(aircraft, prefab);

        Skins.Hide(prefab, "JAL_");
        GameObject dome = Skins.Piece("Surface radar", Skins.Body(prefab).transform.parent, Skins.Make(Layout.SeaDome, "MQ53N_Dome"), new[] { Skins.Paint(prefab, "Radome") });
        Radars.Fit(new GameObject("Scanner"), dome.transform, Skins.Real(Layout.SeaDomeEye), aircraft,
            new RadarParams(40000f, 4f, 0.5f, 0.15f, 0.05f), cone: 180f, interval: 4f, jamTolerance: 0.5f, power: 3f);

        foreach (UnitPart part in aircraft.GetComponentsInChildren<UnitPart>(true))
            if (part.transform == prefab) part.mass += 200f;
            else if (part.name.StartsWith("Wing_")) part.mass += 70f;
        // It starts from a short deck, so its fan pushes harder while it is slow.
        FamilyList.Engine(aircraft, Rules.NavalEngine);
        // And it comes down hard.
        FamilyList.Scale<LandingGear>(aircraft, "dampingRate", Rules.NavalDamping);
        definition.aircraftParameters.takeoffSpeed = 50f;

        List<HardpointSet> sets = aircraft.weaponManager.hardpointSets.Where(set => set.name != Landing).ToList();
        var at = new GameObject("Hook").transform;
        at.SetParent(prefab, false);
        at.localPosition = new Vector3(0f, 0.13f, -2.9f);
        sets.Add(new HardpointSet
        {
            name = "Tail Hook", SymmetryName = "", precludingHardpointSets = new List<byte>(), weaponOptions = new List<WeaponMount> { Encyclopedia.WeaponLookup[Hook] },
            hardpoints = new List<Hardpoint> { FamilyList.Pylon(at, aircraft.cockpit) }
        });
        aircraft.weaponManager.hardpointSets = sets.ToArray();
        sets.First(set => set.name == Prototype.Inner).weaponOptions.Add(Encyclopedia.WeaponLookup[Heavy]);
        FamilyList.Standard(definition, aircraft, "Anti-ship", set => set.name == "Tail Hook" ? Hook : set.name == Prototype.Inner ? Heavy : set.name == Prototype.Outer ? "AGM1_double" : null);
    }

    /// <summary>Cuts both wings at the hinge. What is further out turns with them, and the ailerons, which the game moves itself, ride along.</summary>
    private static void Wings(Aircraft aircraft, Transform prefab)
    {
        (MeshRenderer Piece, Vector3 Middle)[] pieces = Skins.Pieces(prefab).ToArray();
        Transform[] hinges = FoldedSkin.Cut(Skins.Body(prefab), Layout.Carrier, sheet => sheet, "MQ53N");
        var riders = new List<(Transform, int)>();
        foreach ((MeshRenderer piece, Vector3 middle) in pieces.Where(one => Mathf.Abs(one.Middle.x) > Layout.Carrier.At.X && one.Middle.z > Layout.Tail))
        {
            int side = middle.x > 0f ? 0 : 1;
            Transform surface = Skins.Above(piece.transform, "HingeAxis", prefab);
            if (surface == null) piece.transform.SetParent(hinges[side], true);
            else if (!riders.Any(rider => rider.Item1 == surface)) riders.Add((surface, side));
        }
        var fold = prefab.gameObject.AddComponent<WingFold>();
        fold.Set(aircraft, hinges, FoldedSkin.Folded(Layout.Carrier));
        fold.Carry(riders.ToArray(), prefab.GetComponentsInChildren<MeshCollider>(true).Where(solid => solid.name.StartsWith("Wing_") || solid.name.StartsWith("Aileron_")).ToArray());
    }

    /// <summary>Other mods enter their weapons later than the game does, so this runs again at the end of each time that the list is filled.</summary>
    internal static void Stock()
    {
        if (built == null) return;
        List<WeaponMount> options = built.unitPrefab.GetComponent<Aircraft>().weaponManager.hardpointSets.First(set => set.name == Prototype.Inner).weaponOptions;
        foreach (string key in Naval)
            if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) && mount != null && !options.Contains(mount)) options.Add(mount);
    }
}
