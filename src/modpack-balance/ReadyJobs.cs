using System.Collections.Generic;

namespace ModpackBalance
{
    /// <summary>
    /// The ready-made loadouts of each aircraft by job. The first shows off what the aircraft is best at and is what the
    /// hangar starts with; the others are its further jobs. <see cref="LoadoutPlanner.All"/> explains the text.
    /// </summary>
    internal static class ReadyJobs
    {
        /// <summary>Aircraft that carry as much as fits. A fighter carries what it can still turn with.</summary>
        internal static readonly HashSet<string> Heavy = new HashSet<string>
        {
            "Darkreach", "FastBomber1", "PB22Trident", "B1B_Lancer", "B52J", "baanish_centurion", "baanish_praetor", "NukeOps_Huntsmen", "CargoJet1", "Aryx_CargoPlane1",
            "C31F_Transport", "P5_Mako", "jp_superheavy_ground_test", "jp_bg280_bomber", "JP_AC75", "JP_KC75", "QuadVTOL1", "OH58D_Kiowa", "AH16N_LittleOwl", "UtilityHelo1", "AttackHelo1",
            "Aryx_LightHelicopter1", "AH31_Kukri", "BlueThunder", "SAH24_WildVepr", "ka50_blackshark", "UT_Angler", "UT_Skua"
        };

        /// <summary>Real aircraft without a list of chosen weapons in <see cref="Arsenal.Chosen"/>. They prefer real weapons too.</summary>
        internal static readonly HashSet<string> AlsoReal = new HashSet<string> { "F16XL", "A10E_Thunderbolt", "ASFX_ShindenII", "MiG21K", "Su25_Frogfoot", "ka50_blackshark" };

        internal static readonly Dictionary<string, string> Wanted = new Dictionary<string, string>
        {
            // Light aircraft, trainers and drones
            ["COIN"] = "Close support; Bombing; Air to air",
            ["trainer"] = "Multirole; Air to air; Strike; Anti-ship",
            ["VTOLTrainer1"] = "Close support; Strike; Air to air",
            ["Aryx_PropAttacker1"] = "Close support: @Rocket | @Antitank; Bombing; Air to air",
            ["UCAV1"] = "Stealth; Close support",
            ["P_MiniDrone1"] = "Stealth; Strike",
            ["Aryx_LightFighter1"] = "Air to air; Multirole; Strike; Anti-ship",
            ["qs46"] = "Close support; Strike; Air to air",
            ["ms17poacher"] = "Close support: AGM-14/AGM-13/@Antitank | @Rocket; Air to air",

            // Helicopters and tiltrotors
            ["OH58D_Kiowa"] = "Close support: @Antitank | @Rocket; Gunship; Air to air",
            ["AH16N_LittleOwl"] = "Close support: @Rocket | @Antitank; Gunship; Troops; Air to air",
            ["UtilityHelo1"] = "Troops; Supplies; Close support; Gunship; Submarine hunt",
            ["AttackHelo1"] = "Close support: @Antitank | @Rocket; Gunship; Air to air; Submarine hunt",
            ["Aryx_LightHelicopter1"] = "Stealth: @Antitank; Close support; Air to air",
            ["AH31_Kukri"] = "Close support: @Antitank | @Rocket; Gunship; Air to air",
            ["BlueThunder"] = "Gunship; Close support; Air to air",
            ["SAH24_WildVepr"] = "Close support: @Rocket | @Antitank; Gunship; Troops; Bombing; Submarine hunt",
            ["ka50_blackshark"] = "Close support: Vikhr | @Rocket; Gunship: S-13T | S-8KOM; Bombing",
            ["UT_Angler"] = "Submarine hunt: LT-324 ASW torpedo/LT-324/@Torpedo | DCB-200 depth charge/DCB-200/@Sonobuoy; Close support",
            ["QuadVTOL1"] = "Supplies; Vehicles; Close support; Air defence; Submarine hunt",

            // Ground attack
            ["CAS1"] = "Close support; Strike: @Guided | @Glide; Bombing; Anti-ship",
            ["A10E_Thunderbolt"] = "Close support: AGM-68 | @Rocket | @Guided; Bombing; Strike",
            ["Su25_Frogfoot"] = "Close support: @Rocket | @Antitank; Bombing; Strike",
            ["SuperBuccaneerS1A_Local"] = "Anti-ship; Strike; Bombing; SEAD",

            // Fighters
            ["JF17_Thunder"] = "Multirole; Air to air; Anti-ship; SEAD",
            ["MiG21K"] = "Air to air: @Short; Strike; Bombing",
            ["F4E_Phantom"] = "Air to air: AIM-7M; Bombing: BLU-27/B Napalm/@Bomb; Strike: GBU-12 Paveway II | AGM-62A Walleye II; SEAD: AGM-88C HARM",
            ["mig29_Fulcrum"] = "Air to air; Strike; Close support",
            ["mig29smt_Fulcrum"] = "Multirole; Air to air; Strike; Anti-ship",
            ["Fighter1"] = "Stealth; Multirole; Air to air; Strike; SEAD",
            ["Aryx_F16M_KingViper"] = "Multirole; Air to air; Strike; SEAD",
            ["F16XL"] = "Strike: GBU-54B LJDAM/@Guided; Air to air; Bombing; SEAD",
            ["F15C_Eagle"] = "Air to air; Strike",
            ["F15E_StrikeEagle"] = "Strike: GBU-31V2/B/GBU-64 JDAM-ER | @Glide; Air to air; Cruise missiles; SEAD",
            ["F15EX_MTD"] = "Long range: AIM-174B | AIM-120D; Strike; Cruise missiles; SEAD",
            ["1509_palafighter1"] = "Multirole; Air to air; Strike; Anti-ship",
            ["RafaleM_AC8"] = "Multirole: AASM 250 HAMMER | MICA-EM; Air to air: MICA-EM; Strike: AASM 250 HAMMER | GBU-12 Paveway II; Anti-ship",
            ["Su33_FlankerD"] = "Air to air: R-77-1 | R-27ER; Long range: R-27ER | R-77-1; Anti-ship; Strike",
            ["Su35S"] = "Air to air: R-77-1 | R-27ER; Strike: Kh-38MT | KAB-500Kr-M; Anti-ship: Kh-31AD; SEAD: Kh-31PD; Cruise missiles: Kh-69",
            ["MiG31B"] = "Long range; Strike; SEAD",
            ["PALA_KR44_Revenant"] = "Air to air; Strike; Anti-ship; SEAD",
            ["SmallFighter1"] = "Stealth; Air to air; Strike; Anti-ship",
            ["JP_FS20_CTOL"] = "Stealth; Air to air; Multirole; Strike; Anti-ship",
            ["JP_FS20_E"] = "Stealth: @Glide; Strike; Air to air; Anti-ship",
            ["JP_EF20_G"] = "Stealth: @Antiradar/@Medium; SEAD; Jamming; Air to air; Strike",
            ["P_Trisurface1"] = "Multirole; Air to air; Strike; Anti-ship",
            ["kestrel"] = "Stealth; Air to air; Strike",
            ["P220Primrose"] = "AWACS; Strike; Anti-ship",
            ["Su57_Felon"] = "Stealth; Air to air; Strike; SEAD",
            ["Multirole1"] = "Stealth; Multirole; Air to air; Strike; Anti-ship",
            ["JP_KR67_B"] = "Stealth: @Glide; Strike; Air to air; Anti-ship; SEAD",
            ["JP_KRB67_A"] = "Stealth: @Glide; Strike; Bombing; Anti-ship; Air to air",
            ["JP_KR67_X2"] = "Stealth: @Long; Long range; Air to air; Strike; Anti-ship",
            ["Aryx_F22E_StrikeRaptor"] = "Stealth; Air to air; Strike; SEAD",
            ["AC7_YF23_BlackWidowII"] = "Stealth; Long range; Strike; SEAD",
            ["F35A_Vector2080"] = "Stealth: GBU-53/B SDB II/@Glide; Air to air; Strike; SEAD",
            ["J20_NativeMinimum"] = "Stealth: PL-15E; Long range: PL-17E | PL-16E | PL-15E; Strike; SEAD",
            ["Eroge_J36_Yulong"] = "Stealth: PL-15E; Long range: PL-17E | PL-15E; Air to air: PL-15E; Anti-ship",
            ["Aryx_Interceptor1"] = "Stealth: @Long; Long range; Air to air; Strike; Anti-ship",
            ["ASFX_ShindenII"] = "Stealth; Air to air: AAM-4/@Medium; Anti-ship: ASM-2/@Antiship; Strike",

            // Strike aircraft and bombers
            ["Su34_Fullback"] = "Strike: Kh-38MT/Kh-38ML | KAB-1500L/KAB-500Kr; Bombing; Anti-ship; SEAD",
            ["A55BEvictor_Local"] = "Strike; Cruise missiles; Anti-ship; SEAD",
            ["PB22Trident"] = "Bombing; Cruise missiles; Anti-ship; SEAD",
            ["Darkreach"] = "Bombing; Cruise missiles; Anti-ship; Strike",
            ["FastBomber1"] = "Stealth: @Cruise; Cruise missiles; Bombing; Anti-ship; SEAD",
            ["B1B_Lancer"] = "Cruise missiles: AGM-158 JASSM; Bombing; Strike: GBU-64 JDAM-ER/@Glide; Anti-ship",
            ["B52J"] = "Bombing: Mk 82 | Mk 84; Cruise missiles: AGM-158B JASSM-ER; Anti-ship: AGM-158C LRASM; Strike: GBU-31 JDAM | GBU-38 JDAM",
            ["NukeOps_Huntsmen"] = "Stealth: @Glide; Strike; Anti-ship; Long range; Air to air; Cruise missiles: AGM-XH Helios",
            ["baanish_centurion"] = "Bombing; Strike; Cruise missiles; Anti-ship; AWACS",
            ["baanish_praetor"] = "Bombing; Strike; Anti-ship; Drones",
            ["UT_Skua"] = "Submarine hunt: LT-324 ASW torpedo/LT-324/@Torpedo | @Sonobuoy; Anti-ship; Air to air",
            ["P5_Mako"] = "Submarine hunt; Anti-ship; SEAD",

            // Support and transports. A transport starts with containers, which every base has.
            ["EW1"] = "Jamming; SEAD; AWACS; Air to air; Strike",
            ["EA36_AC8"] = "Jamming; SEAD; Air to air; Strike",
            ["E9_Blackout"] = "AWACS",
            ["YAL1"] = "Missile defence",
            ["JP_KC75"] = "Refuelling; AWACS",
            ["CargoJet1"] = "Supplies; Vehicles; AWACS; Air defence; Cruise missiles: Rapid Dragon; Bombing: PAB-3000LR/@Bomb",
            ["Aryx_CargoPlane1"] = "Supplies; Vehicles; Gunship; AWACS; Submarine hunt; Cruise missiles: Rapid Dragon",
            ["JP_AC75"] = "Gunship; AWACS",
            ["C31F_Transport"] = "Supplies; Vehicles; Drones; AWACS; Air defence; Cruise missiles: Rapid Dragon",
            ["HeavyLiftTandem1"] = "Supplies; Vehicles; Troops; Air defence",
            ["jp_bg280_bomber"] = "Bombing; Cruise missiles; Anti-ship; Strike",
            ["jp_superheavy_ground_test"] = "Supplies; Vehicles; Air defence; Bombing; Cruise missiles: Rapid Dragon; Anti-ship",

            // Superplanes. The dearest missiles are for players only, so each also has a loadout that aces can use.
            ["UFO"] = "Multirole: ???",
            ["CFA44_Nosferatu"] = "Air to air; Long range: @Long; Strike: Electromagnetic Launcher/@Glide; Anti-ship",
            ["X02S_StrikeWyvern"] = "Stealth: @Long; Air to air; Strike: Arclight EML/@Glide; Anti-ship; Long range: @Long",
            ["ADA01B_Adler"] = "Strike; Bombing; Air to air; Anti-ship",
            ["ADF01_FALKEN"] = "Long range; Air to air; Strike; Anti-ship",
            ["XFA27_Scarface"] = "Air to air; Multirole; Strike; Anti-ship",
            ["ADFX02_Morgan"] = "Long range: @Long; Air to air; Strike; Anti-ship",
            ["ADF11F_Raven"] = "Long range; Air to air; Strike; Anti-ship",
            ["XFA33B_Fenrir"] = "Long range; Air to air; Strike; Anti-ship",
            // One weapon for each station, apart from the nuclear bomb. The names are from Mk.1 Fixes.
            ["PWMK1"] = "Multirole: Cordium Railgun | BML-U Burst Missile Launcher | RAM-45D"
        };

        /// <summary>What most superplanes share.</summary>
        private const string Superplane = "Short: AAM-I; Medium: AAM-I; Long: Darkfire; Antiship: Starfire; Guided: UAV-45 Malgebolg";

        /// <summary>
        /// The special weapons that an aircraft's own mod brings along, by the kinds in <see cref="LoadoutPlanner.Kinds"/>,
        /// the best first. Its loadouts take these wherever a job asks for the kind, and others only where a station has none
        /// of them. Weapon packs that serve many aircraft don't count, and nuclear weapons never belong here.
        /// </summary>
        internal static readonly Dictionary<string, string> Own = new Dictionary<string, string>
        {
            ["NukeOps_Huntsmen"] = "Short: AIM-Y Archangel; Medium: AIM-X Stratos/AIM-Y Archangel; Long: AIM-X Stratos; Glide: AGM-X Maul/AGM-X Maul-250; Guided: AGM-X Maul-250/AGM-X Maul; Antiship: AShM-X Sea Wraith",
            ["Aryx_Interceptor1"] = "Long: AAM-45 Sabre",
            ["1509_palafighter1"] = "Short: 3S-RMM",
            ["Su35S"] = "Short: R-74M2; Medium: R-77-1; Long: R-27ER; Guided: KAB-500Kr-M/KAB-500LG; Glide: Grom-1/Grom-2; Bomb: KAB-500Kr-M; Cruise: Kh-69; Antiship: Kh-31AD; Antiradar: Kh-31PD",
            ["F4E_Phantom"] = "Bomb: BLU-27/B Napalm",
            ["JP_FS20_CTOL"] = "Medium: AAM-98i CinderSpear",
            ["JP_FS20_E"] = "Medium: AAM-98i CinderSpear",
            ["JP_EF20_G"] = "Medium: AAM-98i CinderSpear",
            ["A55BEvictor_Local"] = "Guided: AGR-50 Heart Piercer",
            ["CFA44_Nosferatu"] = "Short: AAM-I; Medium: ADMM Pod/AAM-I; Long: Darkfire; Antiship: Starfire; Guided: UAV-45 Malgebolg; Glide: UAV-45 Malgebolg",
            ["X02S_StrikeWyvern"] = Superplane + "; Glide: UAV-45 Malgebolg",
            ["ADFX02_Morgan"] = Superplane + "; Glide: UAV-45 Malgebolg",
            ["ADF01_FALKEN"] = Superplane + "; Glide: FAEB Fuel-Air Bomb/UAV-45 Malgebolg",
            ["ADA01B_Adler"] = Superplane + "; Glide: UAV-45 Malgebolg; Bomb: SFFS Cluster Dispenser",
            ["XFA27_Scarface"] = "Short: MSTM Multi-Role; Medium: MSTM Multi-Role",
            ["ADF11F_Raven"] = "Long: Weapon UAV (PLSL)",
            ["XFA33B_Fenrir"] = "Long: Darkfire; Antiship: Starfire; Glide: LSWM"
        };
    }
}
