using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mantis.Family;

/// <summary>
/// The RQ-53: the Mantis as an unarmed radar picket. Wings half as long again carry it to 8,000 m, and a radar under its tail sees all round.
/// </summary>
internal static class HighMantis
{
    internal const string RadarKey = "MY_RQ53_Radar";

    /// <summary>The Medusa's radar, which ours follows in everything but its range.</summary>
    private const string Medusa = "Radome1";

    internal static AircraftDefinition Build(AircraftDefinition mantis, AircraftDefinition hammerhead) => FamilyList.Copy(mantis, new FamilyList.Card
    {
        Key = FamilyList.High, Name = "RQ-53 Mantis", Code = "RQ-53", NetworkId = 1530531402, Price = 60f, Rank = 3, RadarSize = 0.15f,
        MaxWeight = 6000f, TopSpeed = 560f, StallSpeed = 135f, GLimit = 3f, Length = mantis.length, Width = 34.9f, Height = mantis.height,
        Role = new RoleIdentity { antiSurface = 0.05f, antiAir = 0.05f },
        Description = "The Mantis with 35 m wings, for the watch from high up. Its radar sees aircraft all round from 80 km away and shares them with its side, and "
            + "it can stay there for over two hours. It carries no weapons and nothing to hide behind, so keep it well behind the front and away from fighters."
    }, (aircraft, definition, shelf) =>
    {
        Change(aircraft, definition, shelf);
        Look.Breakup.Try(definition.unitName, () => Look.Breakup.Fit(aircraft, hammerhead.unitPrefab.GetComponent<Aircraft>(), Layout.LongWings.X(Look.TearLines.Wing)));
    });

    private static void Change(Aircraft aircraft, AircraftDefinition definition, Transform shelf)
    {
        Transform prefab = aircraft.transform;
        Wings(prefab);

        Skins.Hide(prefab, "Lower beacon", "Dorsal antenna", "Dorsal swept");
        Transform visuals = Skins.Body(prefab).transform.parent;
        Skins.Piece("Radar dome", visuals, Skins.Make(Layout.HighDome, "RQ53_Dome"), new[] { Skins.Paint(prefab, "Radome") });
        Skins.Piece("Aerial hump", visuals, Skins.Make(Look.PaintMap.Onto(Layout.HighHump, System.Numerics.Matrix4x4.Identity), "RQ53_Hump"),
            new[] { Look.Paint.Of(Skins.Paint(prefab, "Airframe"), 3, Skins.Body(prefab).GetComponent<MeshRenderer>().sharedMaterials[0]) });
        foreach ((MeshRenderer piece, _) in Skins.Pieces(prefab).Where(one => one.Piece.name.Contains("Upper beacon base")).ToArray())
            piece.transform.position += Vector3.up * Layout.BeaconUp;

        foreach (AeroPart part in aircraft.GetComponentsInChildren<AeroPart>(true))
        {
            bool body = part.transform == prefab, wing = part.name.StartsWith("Wing_");
            part.mass += body ? 150f : wing ? 200f : 0f;
            if (wing) FamilyList.Add(part, "wingArea", part.WingArea * 0.5f);
            if (body) part.dragArea += 0.35f; // dome and hump
        }
        foreach (FuelTank tank in aircraft.GetComponentsInChildren<FuelTank>(true))
            FamilyList.Add(tank, "fuelCapacity", tank.transform == prefab ? 400f : 200f);
        FamilyList.Engine(aircraft, Rules.HighEngine);
        FamilyList.Limit(aircraft, 3f);
        definition.aircraftParameters.landingSpeed = 46f;
        definition.aircraftParameters.shortLandingSpeed = 45f;
        definition.aircraftParameters.takeoffSpeed = 50f;

        var at = new GameObject("Radar").transform;
        at.SetParent(prefab, false);
        at.localPosition = Skins.Real(Layout.HighDomeEye);
        aircraft.weaponManager.hardpointSets = new[]
        {
            new HardpointSet
            {
                name = "Radar", SymmetryName = "", precludingHardpointSets = new List<byte>(), weaponOptions = new List<WeaponMount> { Radar(shelf) },
                hardpoints = new List<Hardpoint> { FamilyList.Pylon(at, aircraft.cockpit) }
            }
        };
        FamilyList.Standard(definition, aircraft, "AWACS", _ => RadarKey);
    }

    /// <summary>As a piece of equipment rather than built in, so that the hangar lists it and loadouts for radar planes find it.</summary>
    private static WeaponMount Radar(Transform shelf)
    {
        WeaponMount like = Encyclopedia.WeaponLookup[Medusa];
        Radar its = like.prefab.GetComponentInChildren<Radar>(true) ?? throw new InvalidOperationException("the Medusa's dome has no radar");
        RadarParams sees = its.RadarParameters;
        sees.maxRange = 80000f;
        var prefab = new GameObject(RadarKey);
        Radars.Fit(prefab, shelf, Vector3.zero, null, sees, cone: 180f, interval: 4f, jamTolerance: 0.9f, power: 4f);
        WeaponMount mount = FamilyList.Mount(like, RadarKey, "Belly Radar", "All-round radar that finds aircraft from 80 km away and shares them with its side.", prefab);
        mount.colorable = false;
        FamilyList.Offer(mount);
        return mount;
    }

    /// <summary>Longer wings: the large surface corner by corner, the solid wings with their flaps as a whole, and the lights moved out.</summary>
    private static void Wings(Transform prefab)
    {
        Layout.Span span = Layout.LongWings;
        MeshFilter body = Skins.Body(prefab);
        (MeshRenderer Piece, Vector3 Middle)[] pieces = Skins.Pieces(prefab).ToArray();
        body.sharedMesh = Skins.Make(span.Apply(Skins.Read(body.sharedMesh)), "RQ53_Body", readable: true);
        foreach (string name in new[] { "Wing_L", "Wing_R" })
        {
            Transform wing = prefab.Find(name) ?? throw new InvalidOperationException($"the Mantis has no {name}");
            wing.localPosition = new Vector3(span.X(wing.localPosition.x), wing.localPosition.y, wing.localPosition.z);
            wing.localScale = new Vector3(wing.localScale.x * span.Factor, wing.localScale.y, wing.localScale.z);
        }
        var moved = new HashSet<Transform>();
        foreach ((MeshRenderer piece, Vector3 middle) in pieces)
        {
            if (piece.transform == body.transform || !span.Changes(new System.Numerics.Vector3(middle.x, middle.y, middle.z))) continue;
            if (Skins.IsUnder(piece.transform, "Wing_L") || Skins.IsUnder(piece.transform, "Wing_R") || Skins.IsUnder(piece.transform, "Landing Gear")) continue;
            if (Skins.IsIn(piece.transform, moved)) continue;
            piece.transform.position += Vector3.right * (span.X(middle.x) - middle.x);
            moved.Add(piece.transform);
        }
    }
}
