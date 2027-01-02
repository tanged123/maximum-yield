using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModpackBalance
{
    /// <summary>
    /// Fills the holes in an aircraft's arsenal: real weapons for jets that only had the game's fictional ones, stations
    /// with almost nothing to choose, racks with confusing names, and a first loadout for a jet that arrives unarmed.
    /// </summary>
    internal static class WeaponGaps
    {
        /// <summary>
        /// A real weapon for a jet that hangs its stores straight on the wing. Such a jet's mod cuts the pylon off the game's
        /// racks and moves the missile up. The new store moves a real missile, from a rack with a pylon, by the same distance.
        /// </summary>
        internal sealed class Store
        {
            internal readonly string Key;
            internal readonly string[] Aircraft;

            /// <summary>The weapon pack's rack that holds the real missile.</summary>
            internal readonly string Donor;

            /// <summary>
            /// The game's rack that the pack made it from. Both missiles touch the same pylon. Null if it has no such rack or the
            /// jet carries it in a bay: then the real missile goes by its shape, its top where the top of the jet's own one is.
            /// </summary>
            internal readonly string Like;

            /// <summary>The jet's own store that its mod made from the game's rack.</summary>
            internal readonly string Seat;

            /// <summary>Whether the jet's own store has a small rack above the missile, which the new one needs too.</summary>
            internal readonly bool KeepsRack;

            /// <summary>For a bay that the real missile only just fits: how much further up, back and nose down it lies than the jet's own one. Metres and degrees.</summary>
            internal readonly Vector3 Moved;
            internal readonly float NoseDown;

            /// <summary>The stores whose stations get the new one. Others than <see cref="Seat"/> where the jet itself has no rack with the right places.</summary>
            internal readonly string[] With;

            internal Store(string key, string aircraft, string donor, string like, string seat, bool keepsRack = false, Vector3 moved = default, float noseDown = 0f, string with = null)
            {
                Key = key;
                Aircraft = List(aircraft);
                Donor = donor;
                Like = like;
                Seat = seat;
                KeepsRack = keepsRack;
                Moved = moved;
                NoseDown = noseDown;
                With = List(with ?? seat);
            }

            private static string[] List(string text) => text.Split(new[] { ", " }, StringSplitOptions.None);
        }

        /// <summary>Each is offered on every station of its aircraft that offers one of its <see cref="Store.With"/>.</summary>
        internal static readonly Store[] Stores =
        {
            new Store("mpb_f16xl_aim9x", "F16XL", "EWP_AIM9X", "AAM1_single", "F16XL_S_AAM1_single"),
            new Store("mpb_f16xl_aim120d", "F16XL", "EWP_AIM120D", "AAM2_single", "F16XL_S_AAM2_single"),
            new Store("mpb_f16xl_agm88g", "F16XL", "EWP_AGM88G", "ARM1_single", "F16XL_S_ARM1_single"),
            new Store("mpb_f16xl_gbu12", "F16XL", "EWP_GBU12", "bomb_250_single", "F16XL_S_bomb_250_single"),
            new Store("mpb_f16xl_gbu54", "F16XL", "EWP_GBU54BUSAF", "bomb_250_glide_single", "F16XL_S_bomb_250_glide_single"),
            new Store("mpb_asfx_aam3", "ASFX_ShindenII", "EWP_AAM3", "AAM1_single", "ASFX_W_MMR_S3"),
            new Store("mpb_asfx_aam4", "ASFX_ShindenII", "EWP_AAM4", "AAM2_single", "ASFX_W_AAM29"),
            new Store("mpb_asfx_asm2", "ASFX_ShindenII", "EWP_ASM2", "AShM1_single", "ASFX_W_AShM300"),
            new Store("mpb_asfx_gbu54", "ASFX_ShindenII", "EWP_GBU54BUSAF", "bomb_250_glide_single", "ASFX_W_PAB250LR"),
            new Store("mpb_rafale_meteor", "RafaleM_AC8", "EWP_METEOR", "AAM4_single", "RafaleM_S_AAM4_single"),
            // The pack doesn't know the three jets below. The Mirage's Exocet has a rack of its own mod's making.
            new Store("mpb_jas39_irist", "JAS39E_Gripen", "EWP_IRIST", "AAM1_single", "JAS39E_S_AAM1_single"),
            new Store("mpb_jas39_meteor", "JAS39E_Gripen", "EWP_METEOR", "AAM4_single", "JAS39E_S_AAM4_single"),
            new Store("mpb_jas39_aim120d", "JAS39E_Gripen", "EWP_AIM120D", "AAM2_single", "JAS39E_S_AAM2_single"),
            new Store("mpb_jas39_gbu12", "JAS39E_Gripen", "EWP_GBU12", "bomb_250_single", "JAS39E_S_bomb_250_single"),
            new Store("mpb_jas39_rbs15", "JAS39E_Gripen", "RBS15_single", "AShM2_single", "JAS39E_S_AShM2_single"),
            new Store("mpb_m4000_mica", "Mirage4000", "EWP_MICAEM", "AAM2_single", "Mirage4000_S_AAM2_single"),
            new Store("mpb_m4000_magic2", "Mirage4000", "EWP_MAGIC2", "AAM1_single", "Mirage4000_S_AAM1_single"),
            new Store("mpb_m4000_aasm", "Mirage4000", "EWP_AASM250SBU38", "bomb_250_glide_single", "Mirage4000_S_bomb_250_glide_single"),
            new Store("mpb_m4000_gbu12", "Mirage4000", "EWP_GBU12", "bomb_250_single", "Mirage4000_S_bomb_250_single"),
            new Store("mpb_m4000_as30l", "Mirage4000", "EWP_AS30L", "AShM2_single", "Mirage4000_S_AShM2_single"),
            new Store("mpb_m4000_exocet", "Mirage4000", "exocet_am39_block3c_single", null, "Mirage4000_S_AShM1_single"),
            new Store("mpb_f35c_aim260a", "F35C_LightningII", "EWP_AIM260A", "AAM2_single", "F35C_MSL_AAM2_single"),
            new Store("mpb_f35c_bay_aim260a", "F35C_LightningII", "EWP_AIM260A", null, "F35C_BM_AAM2"),
            new Store("mpb_mig31_r37m", "MiG31B", "EWP_R37M", "AShM1_single", "MiG31B_S_AShM1_single"),
            new Store("mpb_su47_r73", "Su47_Berkut", "EWP_R73", "AAM1_single", "Su47_W_MMR_S3"),
            new Store("mpb_su47_r771", "Su47_Berkut", "EWP_R771", "AAM2_single", "Su47_W_AAM29"),
            new Store("mpb_su47_kh31p", "Su47_Berkut", "EWP_KH31P", "ARM1_single", "Su47_W_ARAD116"),
            new Store("mpb_su47_kh35u", "Su47_Berkut", "EWP_KH35U", "AShM1_single", "Su47_W_AShM300"),
            new Store("mpb_su47_kh38mt", "Su47_Berkut", "EWP_KH38MT", "bomb_500_glide_single", "Su47_W_GBM500LR"),
            new Store("mpb_su47_kab500kr", "Su47_Berkut", "EWP_KAB500KR", "bomb_500_glide_single", "Su47_W_GBM500LR"),
            // The front bay gets shallower towards the back, where the R-73 has its widest fins. So it lies along the door.
            new Store("mpb_su47_bay_r73", "Su47_Berkut", "EWP_R73", null, "Su47_FB_AAM1", moved: new Vector3(0f, 0.03f, -0.05f), noseDown: 3f),
            new Store("mpb_su47_bay_r771", "Su47_Berkut", "EWP_R771_x3_Bay_F", null, "Su47_MB_AAM2"),
            new Store("mpb_su47_bay_kab500kr", "Su47_Berkut", "EWP_KAB500KR", null, "Su47_MB_GPO500"),
            new Store("mpb_sb3_gbu12", "SuperBuccaneerS1A_Local", "EWP_GBU12_Rack_7428d4d5", "bomb_500_single", "SuperBuccaneer_bomb_500_single", true),
            new Store("mpb_sb3_gbu54", "SuperBuccaneerS1A_Local", "EWP_GBU54BUSAF", "bomb_250_glide_single", "SuperBuccaneer_bomb_250_glide_single", true),
            // The Opala's missiles, for the top fighters of both sides. Its own racks only fit its own bays, so these are new ones.
            new Store("mpb_kr67_bay_aam42", "Multirole1", OpalaMedium, null, "AAM3_single_internal"),
            new Store("mpb_kr67b_bay_aam42", "JP_KR67_B", OpalaMedium, null, "AAM3_single_internal"),
            new Store("mpb_kr67x2_bay_aam42", "JP_KR67_X2", OpalaMedium, null, "AAM3_single_internal"),
            new Store("mpb_kr67x2_bay_aam62", "JP_KR67_X2", OpalaLong, null, "AAM4_double_internal_compact", with: "AAM4_triple_internal"),
            new Store("mpb_xfa33b_aam42", "XFA33B_Fenrir", OpalaMedium, null, "XFA33B_S_AAM3_MAX"),
            // The AAM-42 is as big as an IRM-S2 and goes wherever one does.
            new Store("mpb_bay_aam42", Vortexes + ", BS_Nightjar, NukeOps_Huntsmen, KR41A_Koshchei", OpalaMedium, null, "AAM3_single_internal"),
            new Store("mpb_bay_aam42_x2", "F35A_Vector2080, NukeOps_Huntsmen, MY_FR88_Peregrine", OpalaMedium, null, "AAM3_double_internal"),
            new Store("mpb_bay_aam42_x3", Vortexes, OpalaMedium, null, "AAM3_triple_internal_compact"),
            new Store("mpb_bay_aam42_x4", LargeBays, OpalaMedium, null, "AAM3_quad_internal"),
            new Store("mpb_f22_bay_aam42_x4", Raptors, OpalaMedium, null, "Aryx_KingRaptor_AAM3_x4_Internal"),
            new Store("mpb_heater_aam42", "Aryx_F22E_StrikeRaptor, Aryx_Interceptor1", OpalaMedium, null, "CFA44_POD_AAM3_single_internal"),
            new Store("mpb_f35c_bay_aam42", "F35C_LightningII", OpalaMedium, null, "F35C_BM_AAM3"),
            new Store("mpb_su57_bay_aam42", "Su57_Felon", OpalaMedium, null, "Su57_SB_AAM3"),
            new Store("mpb_asfx_bay_aam42", "ASFX_ShindenII", OpalaMedium, null, "ASFX_FB_AAM3"),
            new Store("mpb_j20_left_aam42", "J20_NativeMinimum", OpalaMedium, null, "Reasonix_J20B_side_L_AAM3_single_internal"),
            new Store("mpb_j20_right_aam42", "J20_NativeMinimum", OpalaMedium, null, "Reasonix_J20B_side_R_AAM3_single_internal"),
            // Named like the J-35's own racks, because its mod finds the right bay's rack by the left one's name.
            new Store("Reasonix_J35_main_L_mpb_aam42_x3", "Reasonix_J35", OpalaMedium, null, "Reasonix_J35_main_L_AAM3_triple_internal_flat"),
            new Store("Reasonix_J35_main_R_mpb_aam42_x3", "Reasonix_J35", OpalaMedium, null, "Reasonix_J35_main_R_AAM3_triple_internal_flat"),
            new Store("mpb_j36_side_aam42", "Eroge_J36_Yulong", OpalaMedium, null, "Eroge_J36_Bay_Side_AAM3_single_internal"),
            new Store("mpb_aam42", Vortexes + ", P_Trisurface1, Aryx_Interceptor1, NukeOps_Huntsmen, JP_KR67_B, KR41A_Koshchei", OpalaMedium, null, "AAM3_single"),
            // The AAM-62 is as long as an AAM-36 but 49 cm wide. A bay for three AAM-36 holds two, a smaller one holds one.
            new Store("mpb_bay_aam62_x2", LargeBays + ", Aryx_Interceptor1", OpalaLong, null, "AAM4_double_internal_compact", with: "AAM4_triple_internal"),
            new Store("mpb_f22_bay_aam62_x2", Raptors, OpalaLong, null, "AAM4_double_internal_compact", with: "Aryx_KingRaptor_AAM4_x3_Internal_Compact"),
            // Only the Vortex's inner bays have the racks for three IRM-S2. The outer ones are too narrow.
            new Store("mpb_bay_aam62", Vortexes + ", F35A_Vector2080", OpalaLong, null, "AAM4_single_internal", with: "AAM3_triple_internal_compact, AAM4_double_internal_compact"),
            new Store("mpb_fr80_bay_aam62_x3", "NukeOps_Huntsmen, MY_FR88_Peregrine", OpalaLong, null, "HW_ashm_x3_bay", with: "NXP_F_AAM4_single_internal_x6, NXP_R_AAM4_single_internal_x6"),
            new Store("mpb_su57_bay_aam62", "Su57_Felon", OpalaLong, null, "Su57_MB_AAM4"),
            new Store("mpb_asfx_bay_aam62", "ASFX_ShindenII", OpalaLong, null, "ASFX_MB_AAM4"),
            new Store("mpb_j20_left_aam62_x2", "J20_NativeMinimum", OpalaLong, null, "Reasonix_J20B_main_L_AAM4_double_internal_compact"),
            new Store("mpb_j20_right_aam62_x2", "J20_NativeMinimum", OpalaLong, null, "Reasonix_J20B_main_R_AAM4_double_internal_compact"),
            new Store("mpb_j36_bay_aam62_x3", "Eroge_J36_Yulong", OpalaLong, null, "Eroge_J36_Bay_Main_AAM4_triple_internal"),
            // Outside one hangs wherever two AAM-36 do, so not on wingtips. The KR-41A has it only there: the rails of its bay lie
            // 26 cm above each other, too close for 38 cm high missiles. The J-35's bays are 7 cm too narrow for two.
            new Store("mpb_aam62", Vortexes + ", P_Trisurface1, Aryx_F22E_StrikeRaptor, F35A_Vector2080, Aryx_Interceptor1, NukeOps_Huntsmen, Multirole1, JP_KR67_B, JP_KR67_X2, "
                + "PALA_KR44_Revenant, J20_NativeMinimum, Reasonix_J35, Eroge_J36_Yulong, KR41A_Koshchei", OpalaLong, null, "AAM4_single", with: "AAM4_double")
        };

        /// <summary>
        /// Stations that offered too little, and stores of the same aircraft that fit there too. The Rafale's centreline had
        /// fuel tanks and ballistic missiles. Everything here is shorter and lighter than those.
        /// </summary>
        internal static readonly (string Aircraft, string Station, string[] Keys)[] Shared =
        {
            ("RafaleM_AC8", "Centerline", new[]
            {
                "RafaleM_S_AShM1_single", "RafaleM_S_AShM2_single", "RafaleM_S_AGM_heavy_single", "RafaleM_S_bomb_500_single", "RafaleM_S_bomb_500_glide_single"
            }),
            ("kestrel", "Internal Weapons Bay", new[] { "EWP_AIM120C5_Bay_7b82b8b8_ac405f1", "EWP_AIM120D_Bay_7b82b8b8_ac405f1", "aim_9x_sidewinder_double_internal" }),
            ("PWMK1", "STDM Mount", new[] { Sabre }), // a superplane with a 15 km missile
            // Its mod fits the weapon pack's racks by itself, but forgot the two that the real one is built around.
            (Boramae.Key, "Conformal Belly Bay (x4)", new[] { Meteor }),
            (Boramae.Key, "Wing Root Pylons", new[] { Meteor, "EWP_KEPD350K2" }),
            (Boramae.Key, "Mid-Inner Wing Pylons", new[] { Meteor, "EWP_KEPD350K2" }),
            (Boramae.Key, "Mid-Outer Wing Pylons", new[] { Meteor })
        };

        /// <summary>A rack that goes out of the list where the better one is offered. Saved loadouts get the better one.</summary>
        internal static readonly Dictionary<string, string> Replaced = new Dictionary<string, string> { ["pwmk1_RAM45D"] = Sabre };

        /// <summary>
        /// The Eroge Weapon Pack fits its real weapons aircraft by aircraft, on the ones it knows. A jet it doesn't know gets
        /// them here from a station of another jet that holds the same racks. Only real weapons of the jet's own nations.
        /// </summary>
        internal static readonly (string Aircraft, string Station, string From, string FromStation)[] Twins =
        {
            ("AC7_YF23_BlackWidowII", "Left Bay", "Aryx_F22E_StrikeRaptor", "Left Bay"),
            ("AC7_YF23_BlackWidowII", "Right Bay", "Aryx_F22E_StrikeRaptor", "Right Bay"),
            ("AC7_YF23_BlackWidowII", "Bay Doors", "Aryx_F22E_StrikeRaptor", "Heater Bays"),
            ("JP_FS20_CTOL", "Weapon Bays (inner)", "SmallFighter1", "Weapon Bays (inner)"),
            ("JP_FS20_CTOL", "Weapon Bays (outer)", "SmallFighter1", "Weapon Bays (outer)"),
            ("JP_FS20_E", "Weapon Bays (inner)", "SmallFighter1", "Weapon Bays (inner)"),
            ("JP_FS20_E", "Weapon Bays (outer)", "SmallFighter1", "Weapon Bays (outer)"),
            ("JP_EF20_G", "Weapon Bays (inner)", "SmallFighter1", "Weapon Bays (inner)"),
            ("JP_EF20_G", "Weapon Bays (outer)", "SmallFighter1", "Weapon Bays (outer)"),
            ("JP_KR67_B", "Forward Weapon Bay", "Multirole1", "Forward Weapon Bay"),
            ("JP_KR67_B", "Rear Weapon Bay", "Multirole1", "Rear Weapon Bay"),
            ("JP_KR67_X2", "Forward Weapon Bay", "Multirole1", "Forward Weapon Bay"),
            ("JP_KR67_X2", "Rear Weapon Bay", "Multirole1", "Rear Weapon Bay")
        };

        private static readonly string[] RussianJets = { "PALA_KR44_Revenant", "JP_KR67_B", "JP_KR67_X2", "1509_palafighter1", "BS_KR37Rosomakha" };
        private static readonly string[] WesternRails = { "A10E_Thunderbolt", "BS_UC48Bustard", "ms17poacher", "Aryx_LightHelicopter1", "HeavyLiftTandem1" };
        private static readonly string[] Intruders = { "KY_A-6", "KY_EA-6B" };

        /// <summary>
        /// The same for pylons: each of these jets is offered the real rack wherever it is offered the game's rack that the
        /// pack made it from. Not for every aircraft, because the pack found some where the two don't fit alike.
        /// </summary>
        internal static readonly (string Rack, string Real, string[] Aircraft)[] Fits =
        {
            ("AAM2_single", "EWP_R771", RussianJets),
            ("AAM2_double", "EWP_R771_x2_Rack_d7a7a9e8_652d46a", RussianJets),
            ("ARM1_single", "EWP_KH31P", RussianJets),
            ("ARM1_single", "EWP_KH58USHK", RussianJets),
            ("AAM3_single", "EWP_AIM9X_Rack_45_c4c57f4c", WesternRails),
            ("AAM3_double", "EWP_AIM9X_x2_Rack_45_444d1add", WesternRails),
            ("AAM1_single", "EWP_AIM9X", Intruders),
            ("ARM1_single", "EWP_AGM88G", Intruders),
            ("bomb_250_single", "EWP_GBU12", Intruders),
            ("bomb_250_glide_single", "EWP_GBU54BUSAF", Intruders)
        };

        /// <summary>Rack names that say little or differ from the same weapon elsewhere. The key is the rack's.</summary>
        internal static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["Su33_nuclearBomb1_external"] = "GPO-N (1.5kt)",
            ["MiG31B_S_nuclearBomb1_external"] = "GPO-N (1.5kt)",
            ["XFA33B_M_AIR2"] = "AIR-2 Genie",
            ["C31_Boom"] = "Refueling Boom",
            ["C31_WingPod"] = "Refueling Pod",
            ["C31_Aux32"] = "Transfer Tank (32 t)",
            ["jf17_yan1_quad"] = "yan-1 Escort Missile x4",
            ["Behemoth_NoseGuns"] = "GN-85 Hrim and GN-30 Dzhmil" // the game names a rack after its first gun only
        };

        private const string Sabre = "Aryx_Missile_AAM45_Single";
        private const string Meteor = "EWP_METEOR";
        private const string OpalaMedium = "JP_FS42_BAY_AAM-42", OpalaLong = "JP_FS42_BAY_AAM-62";
        private const string Vortexes = "SmallFighter1, JP_FS20_CTOL, JP_FS20_E, JP_EF20_G";
        private const string Raptors = "Aryx_F22E_StrikeRaptor, AC7_YF23_BlackWidowII";

        /// <summary>Fighters whose main bays take three AAM-36. The KR-67-X2 is not here, it has a store of its own above.</summary>
        private const string LargeBays = "P_Trisurface1, BS_Nightjar, Multirole1, JP_KR67_B, PALA_KR44_Revenant";
        private const string OldRack = "LEGACY: ";

        /// <summary>
        /// The loadout a new pilot finds, for aircraft whose mod left it empty: per station the first of these weapons that
        /// it offers. The J-36 stays stealthy with its bays only.
        /// </summary>
        internal static readonly Dictionary<string, (string Station, string[] Weapons)[]> FirstLoadout = new Dictionary<string, (string, string[])[]>
        {
            ["Eroge_J36_Yulong"] = new[]
            {
                ("main bay", new[] { "PL-15E", "PL-16E", "PL-17E", "AAM-29 Scythe" }),
                ("side bay", new[] { "PL-10", "IRM-S2", "MMR-S3" })
            }
        };

        private static readonly AccessTools.FieldRef<MountedMissile, MountedMissile.RailDirection> RailDirection =
            AccessTools.FieldRefAccess<MountedMissile, MountedMissile.RailDirection>("railDirection");
        private static readonly AccessTools.FieldRef<MountedMissile, float> RailLength = AccessTools.FieldRefAccess<MountedMissile, float>("railLength");
        private static readonly AccessTools.FieldRef<MountedMissile, float> RailSpeed = AccessTools.FieldRefAccess<MountedMissile, float>("railSpeed");
        private static readonly AccessTools.FieldRef<MountedMissile, float> RailDelay = AccessTools.FieldRefAccess<MountedMissile, float>("railDelay");

        private static GameObject holder;

        /// <summary>
        /// Adds what is missing and returns how many options that were. Safe to repeat: mods finish their aircraft at
        /// different times while the game loads.
        /// </summary>
        internal static int AddOptions(Encyclopedia book)
        {
            if (Encyclopedia.WeaponLookup == null || book.IndexLookup == null) return 0;
            int added = 0;
            foreach (Store store in Stores)
                foreach (HardpointSet station in store.Aircraft.SelectMany(aircraft => Stations(book, aircraft)).Where(station => store.With.Any(key => Offers(station, key)) && !Offers(station, store.Key)))
                {
                    WeaponMount mount = Find(book, store);
                    if (mount == null) break;
                    station.weaponOptions.Add(mount);
                    added++;
                }
            foreach (var gap in Shared)
                foreach (HardpointSet station in Stations(book, gap.Aircraft).Where(station => station.name == gap.Station))
                    foreach (string key in gap.Keys.Where(key => !Offers(station, key)))
                    {
                        if (!Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) || mount == null) continue;
                        station.weaponOptions.Add(mount);
                        added++;
                    }
            return added + AddTwins(book) + AddFits(book);
        }

        private static int AddTwins(Encyclopedia book)
        {
            int added = 0;
            foreach (var twin in Twins)
            {
                LoadoutRule.TryParse(UnitTables.Aircraft.First(rule => rule.Key == twin.Aircraft).Text, out LoadoutRule limits);
                WeaponMount[] real = Stations(book, twin.From).Where(station => station.name == twin.FromStation && station.weaponOptions != null).SelectMany(station => station.weaponOptions)
                    .Where(mount => mount != null && mount.info != null && (Arsenal.OriginOf(Loadouts.BaseName(mount.info.weaponName)) & limits.Nations) != 0).ToArray();
                foreach (HardpointSet station in Stations(book, twin.Aircraft).Where(station => station.name == twin.Station))
                    added += Add(station, real);
            }
            return added;
        }

        private static int AddFits(Encyclopedia book)
        {
            int added = 0;
            foreach (var fit in Fits)
            {
                if (!Encyclopedia.WeaponLookup.TryGetValue(fit.Real, out WeaponMount real) || real == null) continue;
                foreach (HardpointSet station in fit.Aircraft.SelectMany(aircraft => Stations(book, aircraft)).Where(station => Offers(station, fit.Rack)))
                    added += Add(station, real);
            }
            return added;
        }

        private static int Add(HardpointSet station, params WeaponMount[] mounts)
        {
            WeaponMount[] missing = mounts.Where(mount => !Offers(station, mount.jsonKey)).ToArray();
            station.weaponOptions.AddRange(missing);
            return missing.Length;
        }

        /// <summary>Gives racks clear names and returns how many changed.</summary>
        internal static int ClearNames(Encyclopedia book)
        {
            int changed = 0;
            foreach (WeaponMount mount in book.weaponMounts.Where(mount => mount != null && mount.jsonKey != null && mount.mountName != null))
            {
                string name = Names.TryGetValue(mount.jsonKey, out string better) ? better
                    : mount.mountName.StartsWith(OldRack, StringComparison.Ordinal) ? mount.mountName.Substring(OldRack.Length) : mount.mountName;
                name = name.Replace("  ", " "); // the AC-75's guns have two spaces before the count of rounds
                if (name == mount.mountName) continue;
                mount.mountName = name;
                changed++;
            }
            return changed + NameJsow(book);
        }

        /// <summary>
        /// The B-52J's own JSOW is dropped from 10 km and the shared one from 105, so they are two weapons. The B-52J's gets
        /// the name of the first real model.
        /// </summary>
        private static int NameJsow(Encyclopedia book)
        {
            const string shared = "AGM-154 JSOW", own = "AGM-154A JSOW";
            int changed = 0;
            foreach (MissileDefinition missile in book.missiles.Where(missile => missile != null && missile.jsonKey == "B52_AGM154" && missile.unitName == shared))
            {
                missile.unitName = own;
                changed++;
            }
            foreach (WeaponMount mount in book.weaponMounts.Where(mount => mount != null && mount.info != null && mount.jsonKey != null && mount.jsonKey.StartsWith("B52_AGM154", StringComparison.Ordinal)))
            {
                if (mount.info.weaponName == shared) mount.info.weaponName = own;
                if (mount.mountName == null || !mount.mountName.StartsWith(shared, StringComparison.Ordinal)) continue;
                mount.mountName = own + mount.mountName.Substring(shared.Length);
                changed++;
            }
            return changed;
        }

        /// <summary>Fills the loadouts in <see cref="FirstLoadout"/> that are still empty, and names the aircraft it armed.</summary>
        internal static List<string> FillLoadouts(Encyclopedia book)
        {
            var armed = new List<string>();
            foreach (AircraftDefinition definition in book.aircraft.Where(a => a != null && a.jsonKey != null && a.aircraftParameters != null))
            {
                AircraftParameters parameters = definition.aircraftParameters;
                if (!FirstLoadout.TryGetValue(definition.jsonKey, out var wanted)) continue;
                HardpointSet[] stations = Stations(book, definition.jsonKey);
                if (HasWeapon(parameters.DefaultPlayerLoadout) && parameters.DefaultPlayerLoadout.mounts.Count == stations.Length) continue;
                // The J-36's mod shares these settings with the Ifrit until its rank is set.
                if (book.aircraft.Any(other => other != null && other != definition && other.aircraftParameters == parameters)) continue;
                List<Loadout.Mount> mounts = stations.Select(station => new Loadout.Mount(Pick(station, wanted))).ToList();
                if (mounts.All(mount => mount.WeaponMount == null)) continue; // the bays are filled later while the game loads
                parameters.DefaultPlayerLoadout = ReadyLoadouts.Copyable(new Loadout(mounts));
                armed.Add(definition.unitName);
            }
            return armed;
        }

        /// <summary>An older rack of a weapon that the aircraft also has on newer ones, such as the Centurion's 60 nuclear bombs.</summary>
        internal static bool IsOldRack(WeaponMount mount)
        {
            return mount.jsonKey != null && mount.jsonKey.Contains("legacy_");
        }

        internal static bool HasWeapon(Loadout loadout)
        {
            return loadout != null && loadout.mounts.Any(mount => mount.WeaponMount != null);
        }

        private static WeaponMount Pick(HardpointSet station, (string Station, string[] Weapons)[] wanted)
        {
            string[] weapons = wanted.Where(entry => station.name != null && station.name.EndsWith(entry.Station, StringComparison.Ordinal)).Select(entry => entry.Weapons).FirstOrDefault();
            if (weapons == null || station.weaponOptions == null) return null;
            return weapons.Select(weapon => station.weaponOptions.FirstOrDefault(mount => mount != null && mount.info != null && Loadouts.BaseName(mount.info.weaponName) == weapon))
                .FirstOrDefault(mount => mount != null);
        }

        private static HardpointSet[] Stations(Encyclopedia book, string key)
        {
            AircraftDefinition definition = book.aircraft.FirstOrDefault(a => a != null && a.jsonKey == key);
            if (definition == null || definition.unitPrefab == null || !definition.unitPrefab.TryGetComponent(out Aircraft aircraft) || aircraft.weaponManager == null) return Array.Empty<HardpointSet>();
            return aircraft.weaponManager.hardpointSets;
        }

        private static bool Offers(HardpointSet station, string key)
        {
            return station?.weaponOptions != null && station.weaponOptions.Any(mount => mount != null && mount.jsonKey == key);
        }

        private static WeaponMount Find(Encyclopedia book, Store store)
        {
            if (Encyclopedia.WeaponLookup.TryGetValue(store.Key, out WeaponMount known) && known != null) return known;
            WeaponMount donor = Rack(store.Donor), like = store.Like == null ? null : Rack(store.Like), seat = Rack(store.Seat);
            if (donor == null || like == null && store.Like != null || seat == null) return null;
            WeaponMount mount = Build(store, donor, like, seat);
            if (mount == null) return null;
            book.weaponMounts.Add(mount);
            Encyclopedia.WeaponLookup.Add(store.Key, mount);
            // Saved games and other players name a weapon by its place in this list.
            ((INetworkDefinition)mount).LookupIndex = book.IndexLookup.Count;
            book.IndexLookup.Add(mount);
            return mount;
        }

        private static WeaponMount Rack(string key)
        {
            return Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount mount) && mount != null && mount.prefab != null ? mount : null;
        }

        private static WeaponMount Build(Store store, WeaponMount donor, WeaponMount like, WeaponMount seat)
        {
            string key = store.Key;
            MountedMissile real = Missile(donor), stock = like == null ? null : Missile(like);
            MountedMissile[] own = seat.prefab.GetComponentsInChildren<MountedMissile>(true);
            if (real == null || real.info == null || like != null && stock == null || own.Length == 0) return null;
            if (holder == null)
            {
                // Switched off, so that the stores in it stay parts to copy and never act as weapons themselves.
                holder = new GameObject("ModpackBalance stores");
                holder.SetActive(false);
                Object.DontDestroyOnLoad(holder);
            }
            var body = new GameObject(key);
            body.transform.SetParent(holder.transform, false);
            if (store.KeepsRack)
                foreach (Transform part in seat.prefab.transform)
                    if (part.GetComponentInChildren<MountedMissile>(true) == null) Object.Instantiate(part.gameObject, body.transform, false);
            Bounds shape = Shape(donor, real);
            Bounds[] seats = stock != null ? null : own.Select(missile => Shape(seat, missile)).ToArray();
            if (seats != null && seat.missileBay) Spread(seats, shape.size.x);
            for (int i = 0; i < own.Length; i++)
            {
                GameObject copy = Object.Instantiate(real.gameObject, body.transform, false);
                copy.name = key + "_store" + (i == 0 ? "" : (i + 1).ToString());
                copy.SetActive(true);
                Quaternion tilt = Tilt(store.NoseDown);
                copy.transform.localRotation = tilt * Turn(donor, real);
                copy.transform.localPosition = stock != null ? Seated(Place(donor, real), Place(like, stock), Place(seat, own[i]))
                    : store.NoseDown != 0f ? Tucked(shape, Place(donor, real), seats[i], tilt, store.Moved)
                    : Hung(shape, Place(donor, real), seats[i], seat.missileBay);
                MountedMissile mounted = copy.GetComponent<MountedMissile>();
                mounted.info = real.info;
                mounted.ammo = 1;
                RailDirection(mounted) = RailDirection(own[i]);
                RailLength(mounted) = RailLength(own[i]);
                RailSpeed(mounted) = RailSpeed(own[i]);
                RailDelay(mounted) = RailDelay(own[i]);
            }

            // The jet's own store brings the flags, and the drag and weight of a store without a pylon.
            WeaponMount mount = Object.Instantiate(seat);
            mount.name = mount.jsonKey = key;
            mount.prefab = body;
            mount.info = real.info;
            mount.ammo = own.Length;
            mount.Initialize(); // names it and works out its weight
            return mount;
        }

        /// <summary>Where the real missile goes: as far from the jet's own missile as it was from the game's.</summary>
        internal static Vector3 Seated(Vector3 real, Vector3 stock, Vector3 own)
        {
            return own + (real - stock);
        }

        /// <summary>
        /// Where the real missile goes by its shape: its top as high as the jet's own missile's, and one middle above the other.
        /// A thicker one in a bay goes by the lower edge instead, or it would stick out through the closed doors.
        /// </summary>
        internal static Vector3 Hung(Bounds real, Vector3 place, Bounds own, bool bay)
        {
            float up = bay && real.size.y > own.size.y ? own.min.y - real.min.y : own.max.y - real.max.y;
            return place + new Vector3(own.center.x - real.center.x, up, own.center.z - real.center.z);
        }

        /// <summary>Where a tilted missile goes: its middle at that of the jet's own one, moved by so much.</summary>
        internal static Vector3 Tucked(Bounds real, Vector3 place, Bounds own, Quaternion tilt, Vector3 moved)
        {
            return own.center + moved - tilt * (real.center - place);
        }

        internal static Quaternion Tilt(float noseDown)
        {
            double half = noseDown * Math.PI / 360.0;
            return new Quaternion((float)Math.Sin(half), 0f, 0f, (float)Math.Cos(half));
        }

        /// <summary>
        /// Moves missiles that lie side by side apart, if the real one is wider than the gap between their middles. Ones that
        /// lie in the gap between two others, a little higher or lower, are not side by side.
        /// </summary>
        internal static void Spread(Bounds[] seats, float width)
        {
            float middle = (seats.Min(seat => seat.center.x) + seats.Max(seat => seat.center.x)) / 2f;
            float gap = seats.SelectMany(one => seats.Where(other => Math.Abs(other.center.y - one.center.y) < 0.05f), (one, other) => other.center.x - one.center.x)
                .Where(step => step > 0.05f).DefaultIfEmpty(width).Min();
            if (gap >= width) return;
            for (int i = 0; i < seats.Length; i++)
            {
                Vector3 center = seats[i].center;
                center.x = middle + (center.x - middle) * width / gap;
                seats[i].center = center;
            }
        }

        /// <summary>The box around a missile on its rack. Taken from the meshes, because a store that is switched off has no box of its own.</summary>
        private static Bounds Shape(WeaponMount mount, MountedMissile missile)
        {
            Matrix4x4 rack = mount.prefab.transform.worldToLocalMatrix;
            Bounds? box = null;
            foreach (MeshFilter part in missile.GetComponentsInChildren<MeshFilter>(true).Where(part => part.sharedMesh != null))
            {
                // A weapon pack leaves the game's missile inside its own, switched off.
                if (part.TryGetComponent(out MeshRenderer look) && !look.enabled) continue;
                Bounds mesh = part.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = (rack * part.transform.localToWorldMatrix).MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, side));
                    if (box is Bounds known)
                    {
                        known.Encapsulate(point);
                        box = known;
                    }
                    else box = new Bounds(point, Vector3.zero);
                }
            }
            return box ?? new Bounds(Place(mount, missile), Vector3.zero);
        }

        private static MountedMissile Missile(WeaponMount mount)
        {
            return mount.prefab.GetComponentInChildren<MountedMissile>(true);
        }

        private static Vector3 Place(WeaponMount mount, MountedMissile missile)
        {
            return mount.prefab.transform.InverseTransformPoint(missile.transform.position);
        }

        private static Quaternion Turn(WeaponMount mount, MountedMissile missile)
        {
            return Quaternion.Inverse(mount.prefab.transform.rotation) * missile.transform.rotation;
        }
    }
}
