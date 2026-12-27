// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace AirfieldLimits
{
    /// <summary>What Airfield Limits knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class MeasuredAircraft
    {
        /// <summary>The game's own aircraft, with the hangars it puts them in.</summary>
        internal static readonly Plane[] Game =
        {
            new Plane("COIN", "CI-22 Cricket", 11.6f, 100f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("trainer", "T/A-30 Compass", 12.1f, 300f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("VTOLTrainer1", "VT-7 Vagrant", 9.8f, 100f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large),
            new Plane("UCAV1", "Q-4D Hammerhead", 6f, 1200f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("CAS1", "A-19 Brawler", 19f, 500f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("Fighter1", "FS-12 Revoker", 11f, 1200f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("SmallFighter1", "FS-20 Vortex", 9.3f, 100f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("Multirole1", "KR-67 Ifrit", 14.3f, 1200f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("Darkreach", "SFB-81 Darkreach", 36.5f, 1200f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("FastBomber1", "Alkyon AB-4", 31.6f, 1200f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("EW1", "EW-25 Medusa", 18.1f, 150f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("CargoJet1", "C-75 Mercator", 75f, 900f, Hangars.Large),
        };

        /// <summary>Modded ones, with the hangars their mods put them in.</summary>
        internal static readonly Plane[] Modded =
        {
            new Plane("Aryx_PropAttacker1", "OA-27 Cavalier", 11.5f, 300f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("Aryx_LightFighter1", "F-99 Shrike", 8.4f, 500f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("qs46", "QS-46 Vandal", 15.1f, 400f, Hangars.Revetment),
            new Plane("A10E_Thunderbolt", "A-10E Thunderbolt II", 17.5f, 450f, Hangars.Revetment | Hangars.Medium),
            new Plane("Su25_Frogfoot", "Su-25 Frogfoot", 14.5f, 500f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("SuperBuccaneerS1A_Local", "SB-3 Super Buccaneer", 13.4f, 1090f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("JF17_Thunder", "JF-17 Thunder", 9.4f, 1200f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("MiG21K", "MiG-21K Koshchei", 7.2f, 1200f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("F4E_Phantom", "F-4E Phantom II", 11.8f, 500f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("mig29_Fulcrum", "MiG-29 Fulcrum", 11.4f, 1200f, Hangars.Medium),
            new Plane("Aryx_F16M_KingViper", "F-16M King Viper", 10.6f, 350f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("F16XL", "F-16XL Strike Viper", 11f, 1200f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("F15EX_MTD", "F-15EX Eagle II", 13.1f, 1200f, Hangars.Medium | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("1509_palafighter1", "KR-33 Agni", 12.8f, 600f, Hangars.Shelter | Hangars.Medium),
            new Plane("Su33_FlankerD", "Su-33M Flanker-D", 14.7f, 1200f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("Su35S", "Su-35S Flanker-E", 14.75f, 1200f, Hangars.Revetment | Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("MiG31B", "MiG-31B Foxhound", 13.5f, 1200f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("PALA_KR44_Revenant", "KR-44 Revenant", 14.1f, 1200f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("P_Trisurface1", "FS-3 Ternion", 14.6f, 1200f, Hangars.Medium | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("kestrel", "FQ-106 Kestrel", 9.3f, 100f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("P220Primrose", "P-220 Primrose", 35.1f, 1800f, Hangars.Medium),
            new Plane("Su57_Felon", "Su-57 Felon", 14f, 1100f, Hangars.Medium | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("Aryx_F22E_StrikeRaptor", "F-22E Strike Raptor", 13.6f, 350f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("AC7_YF23_BlackWidowII", "YF-23 Black Widow II", 13.3f, 600f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("F35A_Vector2080", "F-35A Lightning II", 11f, 1200f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("J20_NativeMinimum", "J-20A Weilong", 13.3f, 1200f, Hangars.Revetment | Hangars.Medium),
            new Plane("Eroge_J36_Yulong", "J-36 Yulong", 23f, 1200f, Hangars.Medium),
            new Plane("Aryx_Interceptor1", "FS-41 Eclipse", 17.6f, 500f, Hangars.Shelter | Hangars.Medium | Hangars.Large | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("A55BEvictor_Local", "A-55B Evictor", 20f, 1200f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("PB22Trident", "PB-22 Trident", 27.4f, 1800f, Hangars.Medium),
            new Plane("B1B_Lancer", "B-1B Lancer", 41.8f, 1200f, Hangars.Medium),
            new Plane("B52J", "B-52J Stratofortress", 56.4f, 2200f, Hangars.Medium | Hangars.Large),
            new Plane("NukeOps_Huntsmen", "FR-80 Huntsman", 19.2f, 1200f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("baanish_centurion", "MRB-100 Centurion", 43.6f, 1907f, Hangars.Medium),
            new Plane("baanish_praetor", "SB-150 Praetor", 77.2f, 1907f, Hangars.Large),
            new Plane("P5_Mako", "P-5 Mako", 36.95f, 1200f, Hangars.Large),
            new Plane("EA36_AC8", "EA-36", 14.1f, 1200f, Hangars.Medium | Hangars.BunkerSmall | Hangars.BunkerMedium),
            new Plane("E9_Blackout", "E-9 Blackout", 44.2f, 1200f, Hangars.Large),
            new Plane("YAL1", "YAL-1 Airborne Laser", 64.4f, 900f, Hangars.Large),
            new Plane("Aryx_CargoPlane1", "MC-260 Chimera", 40.2f, 800f, Hangars.Medium | Hangars.Large | Hangars.BunkerMedium),
            new Plane("C31F_Transport", "C-31F Heavy Transport", 102f, 1200f, Hangars.Medium | Hangars.Large),
            new Plane("CFA44_Nosferatu", "CFA-44 Nosferatu", 14.6f, 1200f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("ADA01B_Adler", "ADA-01B Adler", 32f, 1200f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("XFA27_Scarface", "XFA-27 Scarface", 14f, 950f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("ADFX02_Morgan", "ADFX-02 Morgan", 15.8f, 1200f, Hangars.Medium | Hangars.BunkerMedium),
            new Plane("ADF11F_Raven", "ADF-11F Raven", 18.7f, 420f, Hangars.Medium),
            new Plane("MY_FR88_Peregrine", "FR-88 Peregrine", 22.1f, 1200f, Hangars.Revetment | Hangars.Shelter | Hangars.Medium),
            new Plane("PWMK1", "PW-Mk.I", 14.3f, 0f, Hangars.Medium),
        };

        /// <summary>Aircraft that a mod offers on some ship, and whether they fly from ships.</summary>
        internal static readonly (string Key, float Takeoff, bool Vertical, bool Hook, bool FromShips)[] Offered =
        {
            ("COIN", 100f, false, false, true),
            ("Aryx_PropAttacker1", 300f, false, false, true),
            ("P_MiniDrone1", 40f, false, true, true),
            ("Aryx_LightFighter1", 500f, false, true, true),
            ("qs46", 400f, false, false, true),
            ("AH16N_LittleOwl", 0f, true, false, true),
            ("Aryx_LightHelicopter1", 0f, true, false, true),
            ("AH31_Kukri", 0f, true, false, true),
            ("SuperBuccaneerS1A_Local", 1090f, false, true, true),
            ("JF17_Thunder", 1200f, false, false, false),
            ("Aryx_F16M_KingViper", 350f, false, true, false),
            ("F15C_Eagle", 1200f, false, false, false),
            ("F15E_StrikeEagle", 1200f, false, false, false),
            ("F15EX_MTD", 1200f, false, false, false),
            ("1509_palafighter1", 600f, false, false, false),
            ("RafaleM_AC8", 1200f, false, true, true),
            ("Su33_FlankerD", 1200f, false, true, true),
            ("PALA_KR44_Revenant", 1200f, false, false, false),
            ("JP_FS20_CTOL", 800f, false, true, true),
            ("JP_FS20_E", 800f, false, false, false),
            ("JP_EF20_G", 800f, false, false, false),
            ("JP_FQ20_AN", 800f, false, false, false),
            ("kestrel", 100f, false, true, true),
            ("Multirole1", 1200f, false, true, true),
            ("JP_KR67_B", 1200f, false, true, true),
            ("JP_KRB67_A", 1200f, false, true, true),
            ("JP_KR67_X2", 1200f, false, true, true),
            ("Aryx_F22E_StrikeRaptor", 350f, false, true, true),
            ("AC7_YF23_BlackWidowII", 600f, false, false, false),
            ("F35A_Vector2080", 1200f, false, false, false),
            ("J20_NativeMinimum", 1200f, false, false, false),
            ("Aryx_Interceptor1", 500f, false, true, true),
            ("ASFX_ShindenII", 100f, true, false, true),
            ("NukeOps_Huntsmen", 1200f, false, true, true),
            ("EA36_AC8", 1200f, false, true, true),
            ("CFA44_Nosferatu", 1200f, false, true, true),
            ("X02S_StrikeWyvern", 1200f, false, false, false),
            ("XFA27_Scarface", 950f, false, false, true),
            ("ADFX02_Morgan", 1200f, false, false, true),
            ("MY_FR88_Peregrine", 1200f, false, true, true),
        };
    }
}
