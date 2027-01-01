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
    /// Prices are in millions. The numbers of aircraft, ships and vehicles are in units/, from where they get into
    /// <see cref="UnitTables"/>.
    /// </summary>
    internal static class BalanceTable
    {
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
            // Eroge Weapon Pack 0.3.6.1 and later raised its range from 130 to 200 km, as far as the PL-16E.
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
            new Change("Su35S_Grom1", "Grom-1", 0.68f, 0.12f, before: 0.8f),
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
            new Change("aim_120d_amraam", "AIM-120D AMRAAM", 1.16f, 0.9f, before: 1.32f),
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
            // The pack's own reached further than the Su-35S's and cost more for it. Both now reach equally far, see WeaponRange.
            new Change("EWP_KH58USHK_Missile", "Kh-58UShK (Eroge Weapon Pack)", 1.2f, 1.595f),
            new Change("EWP_KH59MK2_Missile", "Kh-59MK2 (Eroge Weapon Pack)", 1.5f, 1.76f),
            // The Chinese Kh-31P, so it costs the same. Two of its racks disagreed.
            new Change("YJ91_Missile", "YJ-91", 1.095f, 1.025f),
            // Nearly the R-27R's range with the same kind of seeker, for two thirds of its price.
            new Change("sr31r", "SR-31R Halberd", 0.3f, 0.2f),
            // It turns less sharply than the R-74M2 and falls for flares more often, but flies further.
            new Change("vk24m", "VK-24M Striga", 0.45f, 0.654f),

            // Eroge Weapon Pack 0.3.14 and its 27 new weapons, each next to the nearest one in the pack.
            // As before: it is a little better than the other modern dogfight missiles, not twice as good.
            new Change("PL10_Missile", "PL-10", 0.25f, 0.45f),
            // It also made its other modern dogfight missiles dearer, though flares fool them more easily now. They keep their old prices,
            // which the Multi Missile pack's copies have too.
            new Change("EWP_AIM9X_Missile", "AIM-9X", 0.25f, 0.395f),
            new Change("EWP_IRIST_Missile", "IRIS-T", 0.245f, 0.38f),
            new Change("EWP_AIM132_Missile", "AIM-132 ASRAAM", 0.29f, 0.365f),
            new Change("EWP_PYTHON5_Missile", "Python-5", 0.265f, 0.375f),
            new Change("EWP_R74M2_Missile", "R-74M2 (Eroge Weapon Pack)", 0.36f, 0.31f), // the Su-35S's own
            // The PL-15E costs 2.5M and reaches 145 km. These two reach 150 and 155.
            new Change("EWP_METEOR_Missile", "MBDA Meteor", 2.5f, 2.35f),
            new Change("EWP_AIM260A_Missile", "AIM-260A JATM", 2.6f, 1.65f),
            // As far as the PL-16E and AIM-174B, which cost 4.5M, or further.
            new Change("EWP_R37M_Missile", "R-37M", 4.5f, 2.95f),
            new Change("EWP_AIM424_Missile", "AIM-424 Malice", 4.7f, 2.45f),
            // It hunts moving ships at Mach 6 with the YJ-17's blast and range.
            new Change("EWP_YJ21_Missile", "YJ-21", 12f, 8.5f),
            // Mach 5, like the YJ-19, with a smaller warhead. From 5M on, ordinary fighters can't take it.
            new Change("EWP_MPHM60_Missile", "MPHM-60", 5f, 3.6f),
            // Cruise missiles below the speed of sound: the AGM-158 costs 1.5M, the KD-88 1.55M, the LRASM 2M.
            new Change("EWP_SCALPEG_Missile", "SCALP-EG", 2f, 2.4f),
            new Change("EWP_KEPD350_Missile", "Taurus KEPD-350", 2f, 2.7f),
            new Change("EWP_KEPD350K2_Missile", "Taurus KEPD-350K-2", 1.7f, 2.05f),
            new Change("EWP_AKF98A_Missile", "AKF-98A", 1.7f, 2.3f),
            new Change("EWP_JSM_Missile", "JSM", 1.5f, 1.95f),
            // Between the Kh-58UShK (1.2M, 140 km) and the AARGM-ER (1.955M, 210 km). The Armiger is the faster and nimbler one.
            new Change("EWP_LD8A_Missile", "LD-8A", 1.35f, 1.75f),
            new Change("EWP_ARMIGER_Missile", "AGM Armiger", 1.5f, 2.05f),
            new Change("EWP_GBU8_Missile", "GBU-8", 0.205f, 0.32f), // an old bomb can't cost more than the GBU-24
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
        /// The rest are weapons that two or three mods bring. All copies have the shortest of their ranges, so that no pilot
        /// fires one that can't get there. Only the Multi Missile pack's R-27ER goes up: its motor is as strong as the others'.
        /// </summary>
        internal static readonly Change[] WeaponRange =
        {
            new Change("YJ17", "YJ-17", 230f, 600f),
            new Change("YJ20A_Missile", "YJ-20A TNBM", 230f, 600f),
            new Change("CFA44_AAMI", "AAM-I", 18.3f, 0f),
            new Change("CFA44_ADMM", "ADMM Pod", 66.4f, 0f),
            new Change("Su35S_Grom1", "Grom-1 (Su-35S)", 95f, 120f),
            new Change("Su35S_Grom2", "Grom-2 (Su-35S)", 55f, 65f),
            new Change("EWP_KH38MT_Missile", "Kh-38MT (Eroge Weapon Pack)", 40f, 50f),
            new Change("EWP_KH58USHK_Missile", "Kh-58UShK (Eroge Weapon Pack)", 140f, 190f),
            new Change("EWP_KH59MK2_Missile", "Kh-59MK2 (Eroge Weapon Pack)", 100f, 135f),
            new Change("Su35S_R27ER", "R-27ER (Su-35S)", 90f, 100f),
            new Change("r_27er", "R-27ER (Multi Missile)", 90f, 26f),
            new Change("Su35S_R27ET", "R-27ET (Su-35S)", 65f, 85f),
            new Change("EWP_R771_Missile", "R-77-1 (Eroge Weapon Pack)", 80f, 100f),
            new Change("EWP_R771_Bay_Missile", "R-77-1 for bays (Eroge Weapon Pack)", 80f, 100f),
            new Change("EWP_UPAB1500B_Missile", "UPAB-1500B (Eroge Weapon Pack)", 45f, 48f),
            new Change("EWP_R27R_Missile", "R-27R (Eroge Weapon Pack)", 50f, 60f),
            new Change("mig29_R73", "R-73 (MiG-29)", 18f, 20f),
            new Change("mig29smt_R73", "R-73 (MiG-29SMT)", 18f, 20f),
            new Change("EWP_KH31P_Missile", "Kh-31P (Eroge Weapon Pack)", 100f, 120f),
            new Change("YJ91_Missile", "YJ-91", 100f, 105f),
            new Change("mig29smt_KAB500L", "KAB-500L (MiG-29SMT)", 7f, 15f),
            new Change("B52_GBU12", "GBU-12 Paveway II (B-52J)", 7f, 10f),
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
    }
}
