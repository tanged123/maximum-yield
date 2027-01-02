// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace Winchester
{
    /// <summary>What Winchester knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>Aircraft with work to do when their missiles are gone: attack planes with a gun for it, gunships, jammers and radar planes. Helicopters and drones are here too, because they have ways of their own.</summary>
        internal static readonly HashSet<string> FightsOn = new HashSet<string>
        {
            "COIN",
            "CI-39",
            "CI-41",
            "VTOLTrainer1",
            "Aryx_PropAttacker1",
            "UCAV1",
            "P_MiniDrone1",
            "qs46",
            "ms17poacher",
            "MQ53Mantis",
            "MY_MQ53N",
            "MY_RQ53",
            "MY_MQ53L",
            "OH58D_Kiowa",
            "AH16N_LittleOwl",
            "UtilityHelo1",
            "AttackHelo1",
            "Aryx_LightHelicopter1",
            "AH31_Kukri",
            "BlueThunder",
            "SAH24_WildVepr",
            "BS_RH68Sparrowhawk",
            "SAH10A_Adder",
            "SolFaith_TankHelo1",
            "Behemoth_BigVepr",
            "ka50_blackshark",
            "UT_Angler",
            "CAS1",
            "A10E_Thunderbolt",
            "Su25_Frogfoot",
            "MY_Su39",
            "BS_FS9BLawin",
            "baanish_varun",
            "KY_A-6",
            "JP_EF20_G",
            "JP_FQ20_AN",
            "kestrel",
            "P220Primrose",
            "MY_Su34MP",
            "baanish_centurion",
            "EW1",
            "KY_EA-6B",
            "EA36_AC8",
            "E9_Blackout",
            "YAL1",
            "MY_AC48",
            "JP_KC75",
            "CargoJet1",
            "Aryx_CargoPlane1",
            "JP_AC75",
            "C31F_Transport",
            "AC91_Palisade",
            "HeavyLiftTandem1",
            "ADF11F_WeaponUAV",
            "JP_FQ20_A",
        };
    }
}
