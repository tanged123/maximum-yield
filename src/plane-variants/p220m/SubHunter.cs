using System.Linq;
using UnityEngine;

namespace PlaneVariants.P220m;

/// <summary>
/// The P-220M, a patrol plane that hunts submarines and ships. It has a radar for the sea all around in place of the Primrose's radar dish,
/// a boom that feels a submarine's iron in place of the tail laser, and a second pair of pylons.
/// </summary>
internal sealed class SubHunter : Variant
{
    internal const string Inner = "Wing Pylons", Outer = "Outer Wing Pylons";

    internal override string From => "P220Primrose";

    /// <summary>The Primrose's mod and our Looks know their aircraft by how its name begins, so this one stays one of them.</summary>
    internal override string Key => "P220PrimroseM";

    internal override string Name => "P-220M Petunia";
    internal override int NetworkId => 1530531412;
    internal override string OwnPaint => "Naval Grey";
    internal override string Summary => "Adds the P-220M, a sea patrol plane, made from the installed P-220 Primrose.";

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "P-220M";
        definition.description = "Primeva's sea patrol plane, built from the P-220. The radar under its belly finds ships all around from 90 km away, and its bays hold sonobuoys and "
            + "torpedoes against submarines. Two pairs of pylons take anti-ship missiles. It has no radar dish and no laser, and it cannot dodge, so keep it away from fighters.";
        definition.value = 110f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.8f, antiAir = 0.1f, antiRadar = 0.1f };
        definition.aircraftParameters.rankRequired = 3;

        Equipment.Drop(aircraft, definition.aircraftParameters, "Dorsal Radar", "Rear Bay (combined)", "Tail Laser");
        Equipment.Pylons(aircraft, Outer, new Vector3(-11.9f, -0.43f, -0.95f), Equipment.Part(aircraft, "wing2_L"), Equipment.Part(aircraft, "wing2_R"));

        Equipment.Part(aircraft, "fuselage_F").mass += 600f;
        Equipment.Part(aircraft, "fuselage_R").mass += 500f;
        Equipment.Part(aircraft, "tail").mass += 250f;
        Equipment.Part(aircraft, "fuselage_F").dragArea += 0.25f;

        // Lower than the Primrose's radar and made for the sea, so waves hide less, but an aircraft above it is hard to see.
        Radar radar = Equipment.Only<Radar>(aircraft);
        radar.RadarParameters = new RadarParams(90000f, 4f, 0.5f, 0.06f, 0.05f);
        Methods.Set(radar, "radarCone", 180f);
        TargetDetector camera = aircraft.GetComponents<TargetDetector>().First(one => one is not Radar);
        Methods.Set(camera, "visualRange", 15000f);
        Methods.Set(camera, "magnification", 2f);
    }

    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        Equipment.Offer(aircraft, original);
        Equipment.Offer(Equipment.Station(aircraft, Outer), Equipment.Station(original, Inner).weaponOptions);
    }
}
