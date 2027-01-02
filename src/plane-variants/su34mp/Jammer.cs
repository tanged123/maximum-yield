using System.Linq;

namespace PlaneVariants.Su34mp;

/// <summary>The Su-34MP, which blinds radars: jamming pods under its wings, one of its own under the belly in place of the bombs there, and the power for them.</summary>
internal sealed class Jammer : Variant
{
    private const string Pod = "JammingPod1";

    internal override string From => "Su34_Fullback";
    internal override string Key => "MY_Su34MP";
    internal override string Name => "Su-34MP Fullback";
    internal override int NetworkId => 1530531416;
    internal override string OwnPaint => "Two-Tone Grey";
    internal override string Summary => "Adds the Su-34MP, a radar jammer, made from the installed Su-34.";

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        definition.code = "Su-34MP";
        definition.description = "The Su-34 rebuilt to open the way for others. Pods under its wings blind the radars that you point it at, the one under its belly protects it from radar missiles, "
            + "and it takes missiles that hunt radars. It gave up the bombs under its belly for that. It can defend itself, but not as well as a fighter.";
        definition.value = 110f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.4f, antiAir = 0.3f, antiRadar = 1f };
        definition.aircraftParameters.rankRequired = 4;

        Equipment.Drop(aircraft, definition.aircraftParameters, "Forward Weapon Bay", "Rear Weapon Bay");
        Equipment.Part(aircraft, "fuselage_F").mass += 500f;
        Equipment.Part(aircraft, "fuselage_F").dragArea += 0.15f;
        Equipment.Scale<RadarJammer>(aircraft, "jammingIntensity", 1.6f);
        foreach (string field in new[] { "maxCharge", "maxPower", "chargePerRPM" }) Equipment.Scale<PowerSupply>(aircraft, field, 2f);
    }

    /// <summary>Pods go under the wings only, so that there are never more than on the Medusa.</summary>
    internal override void Stock(Aircraft aircraft, Aircraft original)
    {
        Equipment.Offer(aircraft, original);
        foreach (HardpointSet station in aircraft.weaponManager.hardpointSets.Where(one => one.name.StartsWith("Outer Wing Pylons"))) Equipment.Offer(station, Equipment.Installed(Pod));
    }
}
