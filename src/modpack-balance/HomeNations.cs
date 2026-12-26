using System.Collections.Generic;

namespace ModpackBalance
{
    /// <summary>
    /// The nation that players see next to an aircraft. It says who made or flies the aircraft, and has nothing to do with
    /// the nations in <see cref="Arsenal"/>, which only decide what weapons it may carry.
    /// Real aircraft have their real country. A fictional one has the nation that its own story names: the game's text,
    /// the mod's text, or Ace Combat for the aircraft taken from there. If none of them names one, it belongs in
    /// <see cref="Guessed"/>. check/Check.cs and tools/pack-guide/build.py fail if an aircraft of Arsenal is not in exactly
    /// one of the lists.
    /// </summary>
    internal static class HomeNations
    {
        internal static readonly Dictionary<string, string> Of = new Dictionary<string, string>
        {
            // Real aircraft, and new versions of them.
            ["Aryx_F16M_KingViper"] = "US",
            ["F16XL"] = "US",
            ["F4E_Phantom"] = "US",
            ["F15C_Eagle"] = "US",
            ["F15E_StrikeEagle"] = "US",
            ["F15EX_MTD"] = "US",
            ["Aryx_F22E_StrikeRaptor"] = "US",
            ["AC7_YF23_BlackWidowII"] = "US",
            ["F35A_Vector2080"] = "US",
            ["A10E_Thunderbolt"] = "US",
            ["B1B_Lancer"] = "US",
            ["B52J"] = "US",
            ["YAL1"] = "US",
            ["OH58D_Kiowa"] = "US",
            ["LVT_Ohio"] = "US",
            ["LVT_Columbia"] = "US",
            ["RafaleM_AC8"] = "Europe",
            ["MiG21K"] = "Russia",
            ["mig29_Fulcrum"] = "Russia",
            ["mig29smt_Fulcrum"] = "Russia",
            ["MiG31B"] = "Russia",
            ["Su25_Frogfoot"] = "Russia",
            ["Su33_FlankerD"] = "Russia",
            ["Su34_Fullback"] = "Russia",
            ["Su35S"] = "Russia",
            ["Su57_Felon"] = "Russia",
            ["ka50_blackshark"] = "Russia",
            ["LVT_Belgorod"] = "Russia",
            ["LVT_Borei"] = "Russia",
            ["LVT_Leviathan"] = "Russia",
            ["JF17_Thunder"] = "China",
            ["J20_NativeMinimum"] = "China",
            ["Eroge_J36_Yulong"] = "China",

            // The game's own nations.
            ["VTOLTrainer1"] = "Boscali", // "the backbone of BDF naval aviation"
            ["P5_Mako"] = "Boscali", // "Boscali Defence Force twin-engine maritime patrol aircraft"
            ["AH31_Kukri"] = "Boscali", // "flown primarily by the Boscali Defense Force"
            ["SAH24_WildVepr"] = "Boscali", // "the Boscali Defense Force's heavy assault helicopter"
            ["baanish_centurion"] = "Boscali", // "BDF-built long-endurance multirole bomber"
            ["UtilityHelo1"] = "Primeva", // "Designed for a PALA fast vertical lift program"
            ["Multirole1"] = "Primeva", // "manufactured under license in Kramenka", where the missions have PALA's aircraft factories
            ["JP_KR67_B"] = "Primeva", // versions of the KR-67
            ["JP_KRB67_A"] = "Primeva",
            ["JP_KR67_X2"] = "Primeva",
            ["1509_palafighter1"] = "Primeva", // the mod calls it "PALA Fighter 1"
            ["PALA_KR44_Revenant"] = "Primeva", // "a PALA heavy fighter"
            ["Aryx_PropAttacker1"] = "Primeva", // "Conceived ... in one of the Primevan microstates"
            ["P220Primrose"] = "Primeva", // "A domestic-built twin-engine airliner flown by Primeva Link"

            // Ace Combat's nations. The mods only say what the aircraft are; who developed them is from Ace Combat's wiki.
            ["ADFX02_Morgan"] = "Belka", // South Belka Munitions Factory
            ["ADF01_FALKEN"] = "Osea", // North Osea Gründer Industries
            ["ADA01B_Adler"] = "Osea", // Gründer Industries, like the ADF-01
            ["X02S_StrikeWyvern"] = "Erusea", // Erusean Air and Space Administration, with Gründer
            ["ADF11F_Raven"] = "Erusea", // developed with Gründer, and both were built by Erusea
            ["CFA44_Nosferatu"] = "Estovakia", // Albastru-Electrice, a company of Estovakia's government
            ["XFA33B_Fenrir"] = "Leasath", // Leasath Air Force New Weapon Laboratory
            ["XFA27_Scarface"] = "Usea", // Usean Allied Forces
            ["PWMK1"] = "Pacific Federation", // Project Wingman: Crimson 1 of the Federation's Peacekeepers flies it
            ["ASFX_ShindenII"] = "Japan" // Taiga Heavy Industries, for the Japanese military
        };

        /// <summary>
        /// Fictional aircraft whose story names no nation, with our best guess. The pack guide marks these as guesses. When a
        /// source turns up, move the line to <see cref="Of"/>.
        /// </summary>
        internal static readonly Dictionary<string, string> Guessed = new Dictionary<string, string>
        {
            // The game's own: both sides build and fly them, so this is the side that has more of them in the game's missions.
            ["SmallFighter1"] = "Boscali",
            ["CAS1"] = "Boscali",
            ["QuadVTOL1"] = "Boscali",
            ["Fighter1"] = "Boscali",
            ["Darkreach"] = "Boscali",
            ["trainer"] = "Primeva",
            ["FastBomber1"] = "Primeva",
            // About even in the missions: named and shaped like the ones above.
            ["AttackHelo1"] = "Boscali", // Boscali's own SAH-24 has the same letters
            ["EW1"] = "Boscali",
            ["UCAV1"] = "Boscali",
            ["CargoJet1"] = "Boscali",
            ["COIN"] = "Primeva", // the Primevan OA-27 has the same job
            // Versions of those.
            ["JP_FS20_CTOL"] = "Boscali",
            ["JP_FS20_E"] = "Boscali",
            ["JP_EF20_G"] = "Boscali",
            ["JP_KC75"] = "Boscali",
            ["JP_AC75"] = "Boscali",
            // Mods with a hint.
            ["P_Trisurface1"] = "Boscali", // the mod's mission flies it against Primeva
            ["kestrel"] = "Primeva", // the mod's mission flies it against Boscali
            ["P_MiniDrone1"] = "Primeva", // FQ like the Kestrel
            ["PB22Trident"] = "Primeva", // the only side its mod's data names
            ["E9_Blackout"] = "Boscali", // from the same mod as the P-5
            ["baanish_praetor"] = "Boscali", // built on the Centurion
            ["HeavyLiftTandem1"] = "Boscali", // made to carry what the VL-49 can't
            ["AH16N_LittleOwl"] = "US", // the real AH-6 Little Bird, renamed
            ["BlueThunder"] = "US", // the helicopter of the American film Blue Thunder
            ["C31F_Transport"] = "Osea", // Ace Combat's America, and an American-style name
            ["EA36_AC8"] = "Usea", // from Ace Combat 8, which is set in Usea
            // Mods without one: Western names, like the game's aircraft that lean to Boscali.
            ["Aryx_LightFighter1"] = "Boscali",
            ["Aryx_LightHelicopter1"] = "Boscali",
            ["Aryx_Interceptor1"] = "Boscali",
            ["Aryx_CargoPlane1"] = "Boscali",
            ["qs46"] = "Boscali",
            ["ms17poacher"] = "Boscali",
            ["SuperBuccaneerS1A_Local"] = "Boscali",
            ["A55BEvictor_Local"] = "Boscali",
            ["UT_Angler"] = "Boscali",
            ["UT_Skua"] = "Boscali",
            ["NukeOps_Huntsmen"] = "Boscali",
            ["jp_superheavy_ground_test"] = "Boscali",
            ["jp_bg280_bomber"] = "Boscali"
        };

        /// <summary>Belongs to nobody. Shown without a nation.</summary>
        internal static readonly HashSet<string> Nobody = new HashSet<string>
        {
            "UFO"
        };

        /// <summary>The aircraft's nation, or empty if it has none.</summary>
        internal static string Find(string aircraftKey)
        {
            return Of.TryGetValue(aircraftKey, out string nation) || Guessed.TryGetValue(aircraftKey, out nation) ? nation : "";
        }
    }
}
