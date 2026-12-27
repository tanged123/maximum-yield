using System.Collections.Generic;

namespace ModpackBalance
{
    /// <summary>
    /// The settings file lists units by name. These settings are older than the shared records in units/ and go by another name
    /// than the unit does now. Under a new name, a value that a player has changed would be lost, so they keep the old one.
    /// Don't add to these lists: a new unit's settings go by its name.
    /// </summary>
    internal static class OldSettingsNames
    {
        private static readonly Dictionary<string, string> Numbers = new Dictionary<string, string>
        {
            ["F35A_Vector2080"] = "F-35A",
            ["J20_NativeMinimum"] = "J-20",
            ["MiG21K"] = "MiG-21K",
            ["ADA01B_Adler"] = "ADA-01B",
            ["ADF01_FALKEN"] = "ADF-01",
            ["ADFX02_Morgan"] = "ADFX-02",
            ["X02S_StrikeWyvern"] = "X-02S",
            ["XFA27_Scarface"] = "XFA-27",
            ["ADF11F_Raven"] = "ADF-11F",
            ["B1B_Lancer"] = "B-1B",
            ["B52J"] = "B-52J",
            ["C31F_Transport"] = "C-31F",
            ["CFA44_Nosferatu"] = "CFA-44",
            ["Eroge_J36_Yulong"] = "J-36",
            ["F4E_Phantom"] = "F-4E",
            ["LVT_Belgorod"] = "Belgorod submarine",
            ["LVT_Borei"] = "Borei submarine",
            ["LVT_Columbia"] = "Columbia submarine",
            ["LVT_Leviathan"] = "Akula submarine",
            ["LVT_Ohio"] = "Ohio submarine",
            ["MiG31B"] = "MiG-31B",
            ["P220Primrose"] = "P220 Primrose",
            ["Su25_Frogfoot"] = "Su-25",
            ["Su34_Fullback"] = "Su-34",
            ["Su35S"] = "Su-35S",
            ["XFA33B_Fenrir"] = "XFA-33B",
            ["YAL1"] = "YAL-1",
            ["ka50_blackshark"] = "Ka-50",
            ["mig29smt_Fulcrum"] = "MiG-29SMT",
            ["JP_EF20_G"] = "E/F-20G",
            ["UFO"] = "UFO",
            ["JF17_Thunder"] = "JF-17",
        };

        private static readonly Dictionary<string, string> Rules = new Dictionary<string, string>
        {
            ["P220Primrose"] = "P220 Primrose",
            ["C31F_Transport"] = "C-31F",
            ["ADA01B_Adler"] = "ADA-01B",
            ["ADF01_FALKEN"] = "ADF-01",
            ["ADF11F_Raven"] = "ADF-11F",
            ["ADFX02_Morgan"] = "ADFX-02",
            ["B1B_Lancer"] = "B-1B",
            ["Eroge_J36_Yulong"] = "J-36",
            ["F15C_Eagle"] = "F-15D",
            ["F15EX_MTD"] = "F-15EX",
            ["F15E_StrikeEagle"] = "F-15E",
            ["F35A_Vector2080"] = "F-35A",
            ["J20_NativeMinimum"] = "J-20",
            ["JP_EF20_G"] = "E/F-20G",
            ["JP_KR67_X2"] = "KR-67-X2",
            ["JP_KRB67_A"] = "KRB-67A",
            ["MiG31B"] = "MiG-31B",
            ["Su57_Felon"] = "Su-57",
            ["UFO"] = "UFO",
            ["UT_Skua"] = "Skua MR-7",
            ["X02S_StrikeWyvern"] = "X-02S",
            ["XFA27_Scarface"] = "XFA-27",
            ["YAL1"] = "YAL-1",
            ["ka50_blackshark"] = "Ka-50",
            ["mig29smt_Fulcrum"] = "MiG-29SMT",
        };

        /// <summary>The name of the settings for a unit's price, rank and radar cross section.</summary>
        internal static string OfNumber(string key, string name) => Numbers.TryGetValue(key, out string old) ? old : name;

        /// <summary>The name of the settings for an aircraft's weapon rule and chosen weapons.</summary>
        internal static string OfRule(string key, string name) => Rules.TryGetValue(key, out string old) ? old : name;
    }
}
