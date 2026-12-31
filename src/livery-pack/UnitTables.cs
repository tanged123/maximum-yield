// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace LiveryPack
{
    /// <summary>What Livery Pack knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The game's own aircraft. The game paints them as it means to.</summary>
        internal static readonly HashSet<string> VanillaAircraft = new HashSet<string>
        {
            "COIN",
            "trainer",
            "VTOLTrainer1",
            "UCAV1",
            "UtilityHelo1",
            "AttackHelo1",
            "QuadVTOL1",
            "CAS1",
            "Fighter1",
            "SmallFighter1",
            "Multirole1",
            "Darkreach",
            "FastBomber1",
            "EW1",
            "CargoJet1",
            "UFO",
        };
    }
}
