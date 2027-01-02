namespace PlaneVariants.Mig29k;

/// <summary>The MiG-29K, the MiG-29 for carriers: a stronger hull and landing gear, more thrust and lift for a short deck, and a radar that sees further.</summary>
internal sealed class SeaFulcrum : Variant
{
    private const string Hook = "Tail Hook";

    internal override string From => "mig29smt_Fulcrum";
    internal override string Key => "MY_MiG29K";
    internal override string Name => "MiG-29K Fulcrum";
    internal override int NetworkId => 1530531411;
    internal override string OwnPaint => "Navy Blue-Grey";
    internal override string Summary => "Adds the MiG-29K, a carrier fighter, made from the installed MiG-29SMT.";

    internal override void Change(AircraftDefinition definition, Aircraft aircraft)
    {
        // The MiG-29SMT has the station for it already, which the game's carriers need.
        if (!Equipment.Station(aircraft, Hook).weaponOptions.Exists(mount => mount != null && mount.tailHook)) throw new System.InvalidOperationException("its original has no tail hook");

        definition.code = "MiG-29K";
        definition.description = "The MiG-29 for aircraft carriers, with a tail hook, a stronger landing gear and more thrust for a short deck. Its radar sees a little further than the "
            + "MiG-29SMT's and it takes the same missiles, among them two kinds against ships. The stronger hull makes it heavier, so it turns a little worse.";
        definition.value = 78f;
        definition.roleIdentity = new RoleIdentity { antiSurface = 0.6f, antiAir = 1f, antiRadar = 0.33f };
        definition.aircraftInfo.maxWeight = 24500f;
        definition.aircraftParameters.rankRequired = 3;

        // A hull for hard landings, and bigger flaps.
        Equipment.Part(aircraft, "forward_fuselage").mass += 200f;
        Equipment.Part(aircraft, "centre_wing_L").mass += 350f;
        Equipment.Part(aircraft, "centre_wing_R").mass += 350f;
        Equipment.Scale<HighLiftDevice>(aircraft, "deployedArea", 1.25f);
        Equipment.Scale<LandingGear>(aircraft, "dampingRate", 1.4f);
        // The RD-33MK engines.
        Equipment.Scale<Turbojet>(aircraft, "maxThrust", 1.09f);
        definition.aircraftParameters.takeoffSpeed = 70f;
        definition.aircraftParameters.landingSpeed = 70f;

        Radar radar = Equipment.Only<Radar>(aircraft);
        RadarParams sees = radar.RadarParameters;
        sees.maxRange = 80000f;
        radar.RadarParameters = sees;
    }

    internal override void Stock(Aircraft aircraft, Aircraft original) => Equipment.Offer(aircraft, original);
}
