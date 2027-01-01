// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace AirfieldLimits
{
    /// <summary>What Airfield Limits knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The game's own aircraft. Their places are the benchmark and stay as they are.</summary>
        internal static readonly HashSet<string> Vanilla = new HashSet<string>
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

        /// <summary>Aircraft of an ordinary span that still don't fit a medium hangar. They fly from the large one, and <see cref="Guests"/> adds them to it.</summary>
        internal static readonly HashSet<string> LargeHangarOnly = new HashSet<string>
        {
            "B52J",
        };

        /// <summary>Aircraft that fly from helipads although their pilots aren't helicopter pilots. <see cref="Guests"/> adds them there.</summary>
        internal static readonly HashSet<string> HelipadOnly = new HashSet<string>
        {
            "BS_RH68Sparrowhawk",
        };

        /// <summary>Aircraft that belong on ships although no tail hook can be selected for them.</summary>
        internal static readonly HashSet<string> CarrierBased = new HashSet<string>
        {
            "Aryx_PropAttacker1",
            "qs46",
            "XFA27_Scarface",
            "ADFX02_Morgan",
        };

        /// <summary>Aircraft whose mod gives them a tail hook, but whose real model never flew from a ship.</summary>
        internal static readonly HashSet<string> LandBased = new HashSet<string>
        {
            "Aryx_F16M_KingViper",
            "J16_StrikeFlanker",
            "KF21_Boramae",
        };
    }
}
