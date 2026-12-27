using System.Collections.Generic;

namespace ModpackBalance
{
    /// <summary>One changed number: the unit it belongs to, the new value, and what the author shipped.</summary>
    internal readonly struct Change
    {
        internal readonly string Key;
        internal readonly string Name;
        internal readonly float Value;
        internal readonly float Shipped;

        /// <summary>The default of an earlier version of this mod, or null. A settings file that still has it gets the new one.</summary>
        internal readonly float? Before;

        internal Change(string key, string name, float value, float shipped, float? before = null)
        {
            Key = key;
            Name = name;
            Value = value;
            Shipped = shipped;
            Before = before;
        }
    }

    /// <summary>Hull armour of one ship, written as "pierce/blast/tier/toughness".</summary>
    internal readonly struct ShipChange
    {
        internal readonly string Key;
        internal readonly string Name;
        internal readonly string Armour;

        internal ShipChange(string key, string name, string armour)
        {
            Key = key;
            Name = name;
            Armour = armour;
        }
    }

    /// <summary>
    /// The numbers from the modpack balance audit of 25 December 2026, which are the default settings.
    /// Prices are in millions. Two vanilla units are here: the Alkyon AB-4, which next to the pack's own rank 6 is a
    /// better Darkreach, and the joke UFO, which only moves up to rank 7.
    /// </summary>
    internal static class BalanceTable
    {
        /// <summary>
        /// Radar cross section. Detection range follows its fourth root. Vanilla yardsticks: FS-20 0.001,
        /// FS-12 0.08, A-19 0.6, C-75 20, helicopters 0.02 to 0.03.
        /// </summary>
        internal static readonly Change[] RadarCrossSection =
        {
            new Change("YAL1", "YAL-1", 20f, 0.0025f),
            new Change("E9_Blackout", "E-9 Blackout", 20f, 0.0025f),
            new Change("P5_Mako", "P-5 Mako", 12f, 0.01f),
            new Change("C31F_Transport", "C-31F", 25f, 0.01f),
            new Change("PALA_KR44_Revenant", "KR-44 Revenant", 0.08f, 0.0015f),
            new Change("A55BEvictor_Local", "A-55B Evictor", 0.3f, 0.004f),
            new Change("B1B_Lancer", "B-1B", 0.1f, 0.03f),
            new Change("JF17_Thunder", "JF-17", 0.1f, 1.5f),
            new Change("OH58D_Kiowa", "OH-58G Kiowa Chief", 0.04f, 0.6f),
            new Change("Aryx_LightHelicopter1", "RAH-72 Knockout", 0.01f, 0.03f),
            new Change("AH31_Kukri", "AH-31 Kukri", 0.04f, 0.55f),
            new Change("BlueThunder", "BT-01 Thunderbolt", 0.02f, 0.012f),
            new Change("ka50_blackshark", "Ka-50", 0.04f, 10f),
            new Change("jp_superheavy_ground_test", "JFD-28 Courier", 22f, 18.7f),
            new Change("jp_bg280_bomber", "BG-280 Bastion", 22f, 18.7f),
            new Change("B52J", "B-52J", 20f, 0.1f),
        };

        internal static readonly Change[] AircraftPrice =
        {
            new Change("J20_NativeMinimum", "J-20", 150f, 140f, before: 170f),
            new Change("F35A_Vector2080", "F-35A", 140f, 65f, before: 170f),
            new Change("Eroge_J36_Yulong", "J-36", 240f, 126f),
            new Change("E9_Blackout", "E-9 Blackout", 180f, 390f, before: 250f),
            new Change("YAL1", "YAL-1", 340f, 390f),
            new Change("C31F_Transport", "C-31F", 500f, 305f),
            new Change("baanish_praetor", "SB-150 Praetor", 500f, 900f),
            new Change("baanish_centurion", "MRB-100 Centurion", 400f, 450f),
            new Change("Aryx_Interceptor1", "FS-41 Eclipse", 240f, 270f),
            new Change("A55BEvictor_Local", "A-55B Evictor", 160f, 200f),
            new Change("Aryx_LightHelicopter1", "RAH-72 Knockout", 30f, 16f),
            new Change("ka50_blackshark", "Ka-50", 34f, 26f),
            new Change("P5_Mako", "P-5 Mako", 120f, 225f),
            new Change("PB22Trident", "PB-22 Trident", 160f, 225f),
            new Change("B1B_Lancer", "B-1B", 180f, 250f),
            new Change("RafaleM_AC8", "Rafale M", 75f, 95f),
            new Change("PALA_KR44_Revenant", "KR-44 Revenant", 100f, 126f),
            new Change("EA36_AC8", "EA-36", 230f, 185f),
            new Change("kestrel", "FQ-106 Kestrel", 75f, 47f),
            new Change("MiG31B", "MiG-31B", 95f, 72f),
            new Change("ADF11F_WeaponUAV", "ADF-11F weapon drone", 30f, 12f),
            new Change("ADA01B_Adler", "ADA-01B", 425f, 295f, before: 350f),
            new Change("ADF01_FALKEN", "ADF-01", 425f, 275f, before: 350f),
            new Change("ADFX02_Morgan", "ADFX-02", 425f, 260f, before: 350f),
            new Change("X02S_StrikeWyvern", "X-02S", 425f, 290f, before: 350f),
            new Change("XFA27_Scarface", "XFA-27", 425f, 280f, before: 350f),
            new Change("CFA44_Nosferatu", "CFA-44", 400f, 320f),
            new Change("ADF11F_Raven", "ADF-11F", 435f, 360f),
            new Change("XFA33B_Fenrir", "XFA-33B", 475f, 410f),
            new Change("FastBomber1", "Alkyon AB-4", 300f, 390f),
            new Change("jp_superheavy_ground_test", "JFD-28 Courier", 380f, 240f),
            new Change("jp_bg280_bomber", "BG-280 Bastion", 450f, 320f),
            // Older than anything else here, but fast and well armed: between the ranks 0 (9 to 15) and 1 (18 to 29).
            new Change("MiG21K", "MiG-21K", 18f, 38f, before: 24f),
            new Change("F4E_Phantom", "F-4E", 22f, 68f),
            new Change("Su25_Frogfoot", "Su-25", 34f, 25f),
            new Change("mig29smt_Fulcrum", "MiG-29SMT", 70f, 90f),
            new Change("Su34_Fullback", "Su-34", 90f, 136f),
            new Change("Su35S", "Su-35S", 115f, 100f),
            new Change("HeavyLiftTandem1", "VL-85 Goliath", 110f, 200f, before: 160f),
            new Change("P220Primrose", "P220 Primrose", 120f, 95f),
            new Change("ms17poacher", "MS-17 Poacher", 24f, 14.5f),
            new Change("B52J", "B-52J", 170f, 900f),

            // The Submarine Pack's boats, which count as aircraft and are sailed by the computer only. Next to Undertow's Warden
            // (2400) and Maelstrom (3000): larger and tougher, with nuclear missiles, and ranked by launch cells and size.
            new Change("LVT_Belgorod", "Belgorod submarine", 2500f, 740f),
            new Change("LVT_Borei", "Borei submarine", 2700f, 804f),
            new Change("LVT_Columbia", "Columbia submarine", 2700f, 804f),
            new Change("LVT_Ohio", "Ohio submarine", 2900f, 836f),
            new Change("LVT_Leviathan", "Akula submarine", 3000f, 820f),
        };

        internal static readonly Change[] AircraftRank =
        {
            new Change("J20_NativeMinimum", "J-20", 4, 0, before: 5),
            new Change("F35A_Vector2080", "F-35A", 4, 3, before: 5),
            new Change("Eroge_J36_Yulong", "J-36", 5, 4),
            new Change("YAL1", "YAL-1", 6, 0),
            new Change("C31F_Transport", "C-31F", 7, 4, before: 6),
            new Change("Aryx_LightHelicopter1", "RAH-72 Knockout", 1, 0),
            new Change("A10E_Thunderbolt", "A-10E Thunderbolt II", 2, 1),
            new Change("ka50_blackshark", "Ka-50", 2, 0),
            new Change("P_MiniDrone1", "FQ-102 Hydra", 1, 0),
            new Change("E9_Blackout", "E-9 Blackout", 4, 0),
            new Change("P5_Mako", "P-5 Mako", 3, 0),
            new Change("PB22Trident", "PB-22 Trident", 4, 5),
            new Change("B1B_Lancer", "B-1B", 4, 5),
            new Change("EA36_AC8", "EA-36", 5, 4),
            new Change("kestrel", "FQ-106 Kestrel", 3, 2),
            new Change("MiG31B", "MiG-31B", 4, 3),
            new Change("ADF11F_WeaponUAV", "ADF-11F weapon drone", 5, 0),
            new Change("ADA01B_Adler", "ADA-01B", 7, 5, before: 6),
            new Change("ADF01_FALKEN", "ADF-01", 7, 5, before: 6),
            new Change("ADFX02_Morgan", "ADFX-02", 7, 5, before: 6),
            new Change("X02S_StrikeWyvern", "X-02S", 7, 5, before: 6),
            new Change("XFA27_Scarface", "XFA-27", 7, 5, before: 6),
            new Change("CFA44_Nosferatu", "CFA-44", 7, 6),
            new Change("ADF11F_Raven", "ADF-11F", 7, 6),
            new Change("XFA33B_Fenrir", "XFA-33B", 7, 6),
            new Change("PWMK1", "PW-Mk.I", 7, 4),
            new Change("UFO", "UFO", 7, 6),
            new Change("FastBomber1", "Alkyon AB-4", 5, 6),
            new Change("jp_superheavy_ground_test", "JFD-28 Courier", 6, 4),
            new Change("jp_bg280_bomber", "BG-280 Bastion", 6, 5),
            new Change("JP_FS20_E", "FS-20E Strike Vortex", 4, 3),
            new Change("JP_EF20_G", "E/F-20G", 4, 3),
            new Change("JP_AC75", "AC-75 Mercator", 5, 4),
            new Change("MiG21K", "MiG-21K", 1, 2),
            new Change("F4E_Phantom", "F-4E", 1, 3),
            new Change("Su34_Fullback", "Su-34", 4, 3),
            new Change("P220Primrose", "P220 Primrose", 3, 2),
            new Change("HeavyLiftTandem1", "VL-85 Goliath", 2, 3),
            // Vanilla has it at 2, but it is the better aircraft of the two heavy lifters: armed, faster and far harder to hit.
            new Change("QuadVTOL1", "VL-49 Tarantula", 3, 2),
        };

        /// <summary>
        /// Racks and what they add to an aircraft's radar cross section, loaded and empty. The Ka-50's mod gives nearly every
        /// rack 0.05 loaded and 0.02 empty, so its default weapons made it eight times as visible. These are the game's own numbers
        /// for the same kind of rack: 21 rockets, 4 large rockets, 4 AGM-48, one AGM-68, two IRM-S2, and one bomb of that weight.
        /// The cargo dispensers (KMGU-2) keep theirs, which is less than the game's cluster bomb.
        /// </summary>
        internal static readonly Dictionary<string, (float Loaded, float Empty)> RackRadarCrossSection = new Dictionary<string, (float, float)>
        {
            ["ka50iii_B8"] = (0.008f, 0.008f), ["ka50iii_OFP"] = (0.008f, 0.008f), ["ka50iii_OM"] = (0.008f, 0.008f), ["ka50iii_SM"] = (0.008f, 0.008f),
            ["ka50iii_S-13B"] = (0.006f, 0.006f), ["ka50iii_S-13T"] = (0.006f, 0.006f), ["ka50iii_S-13DF"] = (0.006f, 0.006f),
            ["ka50iii_APU6"] = (0.015f, 0.003f), ["ka50iii_Kh25"] = (0.025f, 0.001f), ["ka50iii_TwinIR"] = (0.01f, 0.001f),
            ["ka50iii_FAB250"] = (0.05f, 0.001f), ["ka50iii_FAB250N"] = (0.05f, 0.001f), ["ka50iii_FAB500"] = (0.075f, 0.001f)
        };

        /// <summary>
        /// Bombs whose mod forgot to say what they are good against, so AI pilots see no use for them. By weapon name.
        /// The 1000 and 2000 lb versions of this one are rated 1 against surface units.
        /// </summary>
        internal static readonly HashSet<string> UnratedBombs = new HashSet<string> { "GBU-38/B JDAM (500lb)" };

        /// <summary>
        /// Price per round. The nuclear Sabre's own data says 10, but the game takes the price from the missile,
        /// which its author left at the ordinary Sabre's 5.
        /// The PL-16E stays under 5, where Equalizer stops ordinary AI aircraft from carrying a weapon.
        /// </summary>
        internal static readonly Change[] WeaponPrice =
        {
            new Change("PL17_Missile", "PL-17E", 8f, 2.5f),
            new Change("PL16_Missile", "PL-16E", 4.5f, 1.35f),
            new Change("PL15_Missile", "PL-15E", 2.5f, 1.1f),
            // Eroge Weapon Pack 0.3.6.1 raised its range from 130 to 200 km, as far as the PL-16E.
            new Change("AIM174B_Missile", "AIM-174B", 4.5f, 2.8f),
            // They home on moving ships at over 2,000 m/s. The game's Piledriver costs 8.35M and can't hit a moving ship.
            new Change("YJ17", "YJ-17", 12f, 7.5f),
            new Change("YJ20_Missile", "YJ-20 ASBM", 16f, 9f),
            // Still 5M: below that, ordinary AI bombers and fighters could take it.
            new Change("Aryx_FastAShM1", "AGM-111 Nemesis", 5f, 8f),
            new Change("Aryx_Missile_AAM45Nuke", "AAM-45N Sabre (nuclear)", 40f, 5f),
            new Change("Aryx_MegatonNuke", "GSB-N Repentance (3 Mt)", 150f, 50f),
            new Change("Shahed136_Missile", "Shahed-136", 0.2f, 0.05f),
            // The Su-35S brings its own Russian weapons. These kept the price of the small weapon they were built from. Now they
            // cost what the Eroge Weapon Pack's of the same kind do, more where theirs reach further.
            // More than an iron bomb of its weight for the fire it leaves, less than a guided one.
            new Change("F4E_BLU27B_Napalm_Bomb", "BLU-27/B Napalm", 0.08f, 0.25f),
            new Change("Su35S_Kh38MT", "Kh-38MT", 0.535f, 0.12f),
            new Change("Su35S_Grom1", "Grom-1", 0.8f, 0.12f),
            new Change("Su35S_Grom2", "Grom-2", 0.425f, 0.06f),
            new Change("Su35S_KAB250LG", "KAB-250LG", 0.08f, 0.015f),
            new Change("Su35S_KAB500KrM", "KAB-500Kr-M", 0.12f, 0.02f),
            new Change("Su35S_KAB500LG", "KAB-500LG", 0.15f, 0.02f),
            new Change("Su35S_UPAB1500B", "UPAB-1500B", 0.485f, 0.06f),
            new Change("Su35S_Kh58UShK", "Kh-58UShK", 1.2f, 0.68f),
            new Change("Su35S_R27ET", "R-27ET", 0.495f, 0.36f),

            // One price for one real weapon. Several mods bring the same bomb or missile, often with the price of the vanilla
            // weapon they copied it from. They now cost what the Eroge Weapon Pack asks, because most aircraft carry those.
            // Neither JDAM is in that pack: they cost a little less than its laser guided bombs of the same weight.
            new Change("B52_GBU31", "GBU-31 JDAM", 0.2f, 2.5f),
            new Change("dani_hugebomb2k_jdam", "GBU-31V2/B JDAM (2000lb)", 0.2f, 0.01f),
            new Change("dani_bigbomb1k_jdam", "GBU-32B JDAM (1000lb)", 0.15f, 0.0075f),
            new Change("B52_GBU38", "GBU-38 JDAM", 0.1f, 0.105f),
            new Change("dani_largebomb500_jdam", "GBU-38/B JDAM (500lb)", 0.1f, 0.00925f),
            new Change("B52_GBU10", "GBU-10 Paveway II", 0.205f, 2.5f),
            new Change("B52_GBU12", "GBU-12 Paveway II (B-52J)", 0.065f, 0.105f),
            new Change("B52_GBU54", "GBU-54 Laser JDAM", 0.12f, 0.105f),
            // No twin, but twice as heavy as the GBU-31 and made for bunkers, so it can't be the cheaper one.
            new Change("B52_GBU28", "GBU-28", 0.3f, 0.15f),
            // Less than the other JSOW's 0.5: it is dropped from 10 km, not 105.
            new Change("B52_AGM154", "AGM-154A JSOW", 0.3f, 0.06f),
            new Change("aim_9m_addon", "AIM-9M Sidewinder", 0.15f, 0.42f),
            new Change("aim_9x_sidewinder", "AIM-9X Sidewinder", 0.25f, 0.55f),
            new Change("aim_120d_amraam", "AIM-120D AMRAAM", 1.32f, 0.9f),
            new Change("aim_twoiris", "AIM-2000 IRIS-T", 0.245f, 0.5f),
            new Change("agm_84h_k_slam_er", "AGM-84K SLAM-ER", 1.25f, 1.45f),
            new Change("brimstone", "MBDA Brimstone", 0.19f, 0.12f),
            new Change("dani_gbu39_sdb", "GBU-39", 0.145f, 0.015f),
            new Change("stormbreaker_sdb250", "GBU-53 StormBreaker", 0.285f, 0.045f),
            new Change("r_27er", "R-27ER (Multi Missile)", 0.565f, 0.95f),
            new Change("Su35S_R27ER", "R-27ER (Su-35S)", 0.565f, 0.89f),
            new Change("Su35S_R77_1", "R-77-1 (Su-35S)", 0.815f, 0.89f),
            new Change("Su35S_Kh31PD", "Kh-31PD", 1.095f, 0.68f),
            new Change("mig29_R27R", "R-27R (MiG-29)", 0.335f, 0.89f),
            new Change("mig29smt_R27R", "R-27R (MiG-29SMT)", 0.335f, 0.89f),
            // Below the R-27R, as the pack's R-27ET is below its R-27ER.
            new Change("mig29_R27T", "R-27T (MiG-29)", 0.295f, 0.89f),
            new Change("mig29smt_R27T", "R-27T (MiG-29SMT)", 0.295f, 0.89f),
            new Change("mig29_R60M", "R-60M (MiG-29)", 0.09f, 0.36f),
            new Change("mig29smt_R60M", "R-60M (MiG-29SMT)", 0.09f, 0.36f),
            new Change("mig29_R73", "R-73 (MiG-29)", 0.195f, 0.36f),
            new Change("mig29smt_R73", "R-73 (MiG-29SMT)", 0.195f, 0.36f),
            // Older and shorter ranged than the R-77-1.
            new Change("mig29smt_R77", "R-77", 0.6f, 0.89f),
            new Change("mig29smt_Kh31P", "Kh-31P (MiG-29SMT)", 1.095f, 0.68f),
            new Change("mig29smt_Kh29L", "Kh-29L", 0.25f, 0.12f),
            new Change("mig29smt_KAB500L", "KAB-500L (MiG-29SMT)", 0.095f, 2.5f),
        };

        /// <summary>
        /// Explosive in a warhead, in kilograms. One real bomb had two strengths: the B-52J's 2000 lb JDAM 400 and the other
        /// jets' 925, the weight of the whole bomb. The 2000 lb bombs now have what the
        /// Eroge Weapon Pack's GBU-64 has, which is the same bomb with wings, and the smaller ones follow by weight.
        /// </summary>
        internal static readonly Change[] WeaponBlast =
        {
            new Change("B52_GBU31", "GBU-31 JDAM", 755f, 400f),
            new Change("dani_hugebomb2k_jdam", "GBU-31V2/B JDAM (2000lb)", 755f, 925.4f),
            new Change("B52_GBU10", "GBU-10 Paveway II", 755f, 400f),
            new Change("dani_bigbomb1k_jdam", "GBU-32B JDAM (1000lb)", 385f, 468f),
            new Change("dani_largebomb500_jdam", "GBU-38/B JDAM (500lb)", 200f, 350f),
            new Change("B52_AGM154", "AGM-154A JSOW", 242f, 80f),
        };

        /// <summary>
        /// How far away the weapon may be fired, in km. The game's AI and hangar go by it. The YJ-17 and YJ-20A said 600 until
        /// their pack had set 230, which a rack made too early never got. The last two said nothing until a player had looked
        /// at them in the hangar, so AI pilots saw no use for them. Their number is the one that their mod works out then.
        /// </summary>
        internal static readonly Change[] WeaponRange =
        {
            new Change("YJ17", "YJ-17", 230f, 600f),
            new Change("YJ20A_Missile", "YJ-20A TNBM", 230f, 600f),
            new Change("CFA44_AAMI", "AAM-I", 18.3f, 0f),
            new Change("CFA44_ADMM", "ADMM Pod", 66.4f, 0f),
        };

        internal static readonly HashSet<string> SuperplaneLasers = new HashSet<string> { "ADF01_TLS", "ADF11F_TLS", "ADFX02_TLS", "CFA44_TLS" };

        /// <summary>The Nemesis was 16 times as large on radar as an AShM-300, so ships saw it from twice as far away.</summary>
        internal static readonly Change[] WeaponRadarCrossSection =
        {
            new Change("Aryx_FastAShM1", "AGM-111 Nemesis", 0.02f, 0.08f),
        };

        /// <summary>Damage against armour on a direct hit. Now that of the ALM-C450.</summary>
        internal static readonly Change[] WeaponPierce =
        {
            new Change("Aryx_FastAShM1", "AGM-111 Nemesis", 1000f, 600f),
        };

        internal static readonly Change[] ShipPrice =
        {
            new Change("1509_Battleship1_N", "Destrier battleship (nuclear)", 2000f, 1000f),

            // The Cold War Naval Pack's ships all shipped with the price of the Dynamo destroyer they are copied from. The three
            // cruisers are worth that. The others follow the Eroge pack's Type 956E, 052D and Missouri.
            new Change("cwnp_Sarych956", "Sarych destroyer", 700f, 1350f),
            new Change("cwnp_DDG993", "Kidd destroyer", 800f, 1350f),
            new Change("cwnp_Orlan1144", "Orlan battlecruiser", 2600f, 1350f),

            // Undertow's submarines, next to the Submarine Pack's missile boats at 2500 to 3000. The two diesel boats are small,
            // but the Scylla carries 30 torpedoes and missiles against ships and submarines, and the Murmur 26 and is quieter.
            // The Warden has 36 and a nuclear drive, the Maelstrom 44 with the heaviest torpedoes. The K-99B is a boss with a
            // railgun and 352 air defence missiles: between the Huaqing battleship at 5800 and the Teton at 6200.
            new Change("UT_Scylla", "Scylla submarine", 800f, 500f),
            new Change("UT_Murmur", "Murmur submarine", 900f, 650f),
            new Change("UT_Warden", "Warden submarine", 2400f, 1800f),
            new Change("UT_Maelstrom", "Maelstrom submarine", 3000f, 2200f),
            new Change("UT_K99B", "K-99B Abyssal Lance", 6000f, 4200f),
        };

        /// <summary>
        /// Ground units. Gunmageddon's guns stand in missions and can't be bought. The price sets what a kill pays and how much
        /// the AI wants the target, and nearly all shipped with the same placeholder. Yardsticks: 23 mm gun 0.25, naval
        /// gun emplacement 1.2, radar station 25, orbital rocket 100, cruiser 900, enrichment plant 4000.
        /// </summary>
        internal static readonly Change[] GroundPrice =
        {
            new Change("Gunmaggedon_R230N_Stonehenge", "Stonehenge R-230N", 800f, 0.25f),
            new Change("Gunmaggedon_R1200K", "Stonehenge R-1200K", 800f, 0.25f),
            new Change("Gunmaggedon_R9999", "Stonehenge R-9999", 800f, 0.25f),
            new Change("Gunmaggedon_R230N_X5", "R-230N X5 nuclear railgun", 200f, 0.25f),
            new Change("Gunmaggedon_R230N", "R-230N nuclear railgun", 200f, 0.25f),
            new Change("Gunmaggedon_R230NL", "R-230NL nuclear railgun", 200f, 0.25f),
            new Change("Gunmaggedon_R230", "R-230 railgun", 40f, 0.25f),
            new Change("Gunmaggedon_R230_HE", "R-230 HE railgun", 40f, 0.25f),
            new Change("Gunmaggedon_R110", "R-110 railgun", 40f, 0.25f),
            new Change("Gunmaggedon_R110AT", "R-110AT railgun", 40f, 0.25f),
            new Change("Gunmaggedon_R90", "R-90 railgun", 40f, 0.25f),
            new Change("Gunmaggedon_Stonehenge_JammingFacility", "Stonehenge fire control and jamming", 60f, 20f),
            new Change("Gunmaggedon_C127", "C127 127 mm gun", 1.2f, 0.25f),
            new Change("Gunmaggedon_C127A", "C127A 127 mm gun", 1.2f, 0.25f),
            new Change("Gunmaggedon_C127B", "C127B 127 mm gun", 1.2f, 0.25f),
            new Change("Gunmaggedon_C127C", "C127C 127 mm gun", 1.2f, 0.25f),
            new Change("Gunmaggedon_C127T", "C127T 127 mm gun", 1.2f, 0.25f),
            new Change("Gunmaggedon_DP127", "DP127 127 mm gun", 1.2f, 0.25f),
            new Change("Emplacement_203mmCoastalGun", "203 mm coastal gun", 4f, 0.25f),
            new Change("Emplacement_203mmCoastalGun_SPECIAL", "203 mm coastal gun (special)", 4f, 0.25f),
            new Change("Gunmaggedon_L25_AA", "L25 anti-aircraft gun", 0.5f, 10.5f),
            new Change("Gunmaggedon_L40_AA", "L40 anti-aircraft gun", 0.5f, 10.5f),
            new Change("Gunmaggedon_F88_AA", "F88 anti-aircraft gun", 1f, 10.5f),
            new Change("Gunmaggedon_F120_AA", "F120 anti-aircraft gun", 1.5f, 10.5f),
            new Change("Gunmaggedon_F120S_AA", "F120S anti-aircraft gun", 1.5f, 10.5f),
            new Change("Gunmaggedon_Searchlight", "Searchlight", 0.1f, 10.5f),
            new Change("Gunmaggedon_RCWS145", "14.5 mm gun post", 0.25f, 500f),

            // Jp.T Ground Units Pack. Each vehicle shipped with the price of the one it is built on, whatever it carries. Now it is
            // that of the game's nearest vehicle: missile launchers 11 to 16, radar SAMs 12.5 to 13.4, radars 12.5, light tank 9.5.
            new Change("JP_AFV8_NL98", "AFV8 NL-98 radar SAM", 14f, 7.5f),
            new Change("jp_afv8_rgm98", "AFV8 RGM-98 missile launcher", 11f, 7.5f),
            new Change("JP_AFV8_SPG127", "AFV8 127 mm guided gun", 12f, 7.4f),
            new Change("afv8_glcm75", "AFV8 GLCM-225 cruise missile launcher", 15.7f, 5.2f),
            new Change("jp_afv8_gmc", "AFV8 130 mm gun carrier", 9.5f, 5.2f),
            new Change("jp_afv8_mrls60", "AFV8 rocket launcher", 11f, 5.2f),
            new Change("jp_afv8_mlrs_lr", "AFV8 long-range rocket launcher", 13f, 5.2f),
            new Change("jp_afv8_madgms", "AFV8 SAM with 35 mm gun", 9.5f, 7.5f),
            new Change("jp_linebreaker_sam_t", "Linebreaker SAM with 35 mm gun", 11.5f, 9.5f),
            new Change("jp_lcv25_radar", "LCV25 radar truck", 12.5f, 0.44f),
            new Change("jp_lcv45_anvil57", "LCV45 with 57 mm gun", 6f, 2.5f),
            new Change("jp_lcv45_mmr_s3", "LCV45 MMR-S3 launcher", 7f, 2.5f),

            // Cold War SAM Pack. Its launchers shipped with the price of the vehicle they are copied from. Now the price follows range,
            // around the 12.5 of the game's Boltstrike. The Osa, Strela-10, S-75 (60 km) and Hawk (40 km) already fit.
            new Change("cwsp_Buk", "9K37 Buk", 12.5f, 7.5f),
            new Change("cwsp_Adats", "ADATS", 9.5f, 7.5f),
            new Change("cwsp_Neva", "S-125 launcher (30 km)", 10f, 12.5f),
            new Change("cwsp_PAC1", "PAC-1 Patriot (70 km)", 14f, 12.5f),
            new Change("cwsp_S300P", "S-300P launcher (85 km)", 15f, 12.5f),
            new Change("cwsp_Gammon", "S-200 launcher (200 km, one missile)", 15f, 12.5f),
            new Change("cwsp_PAC2", "PAC-2 Patriot (160 km)", 20f, 12.5f),
        };

        /// <summary>
        /// These ships all shipped with 300/300/5/30, whatever their size. The replacements are those of the
        /// Surf patrol boat, the Shard corvette, the Argus frigate and the same pack's Yamato. Frigates and
        /// battleships keep their toughness.
        /// The Cold War Naval Pack's ships are all copies of the Dynamo destroyer. Its cruisers get more blast armour, so that
        /// they take about 3.5 AShM-300 instead of 2.6, and the Orlan gets the battleships' values. Simulated, not yet seen in game.
        /// </summary>
        internal static readonly ShipChange[] ShipArmour =
        {
            new ShipChange("Cyclone_PB", "Cyclone patrol boat", "120/168/2/4"),
            new ShipChange("Type056A_Corvette", "Type 056A corvette", "138/95/4/8"),
            new ShipChange("Type053H_FFG", "Type 053H frigate", "188/213/4/30"),
            new ShipChange("Type054A_FFG", "Type 054A frigate", "188/213/4/30"),
            new ShipChange("Type054B_FFG", "Type 054B frigate", "188/213/4/30"),
            new ShipChange("Mogami_FFG", "Mogami frigate", "188/213/4/30"),
            new ShipChange("Constellation_FFG", "Constellation frigate", "188/213/4/30"),
            new ShipChange("Missouri_BB", "USS Missouri", "540/530/5/30"),
            new ShipChange("SuperAlsace_BB", "Super Alsace battleship", "540/530/5/30"),
            new ShipChange("Defiant_BB", "Trump class battleship", "540/530/5/30"),
            new ShipChange("cwnp_CG47", "Ticonderoga cruiser", "300/600/5/30"),
            new ShipChange("cwnp_CG52", "Bunker Hill cruiser", "300/600/5/30"),
            new ShipChange("cwnp_Atlant1164", "Atlant cruiser", "300/600/5/30"),
            new ShipChange("cwnp_Orlan1144", "Orlan battlecruiser", "540/530/5/30"),
        };
    }
}
