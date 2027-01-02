// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace TakeoffMusic
{
    /// <summary>What Takeoff Music knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>Aircraft whose own track is a joke or a pop song, and the game's aircraft whose track they get. Every other aircraft keeps its track.</summary>
        internal static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["JF17_Thunder"] = "FS-20 Vortex",
            ["MiG21K"] = "KR-67 Ifrit",
            ["F35C_LightningII"] = "FS-20 Vortex",
            ["F15EX_MTD"] = "KR-67 Ifrit",
            ["RafaleM_AC8"] = "FS-12 Revoker",
            ["solar_su30"] = "KR-67 Ifrit",
            ["J16_StrikeFlanker"] = "KR-67 Ifrit",
            ["KF21_Boramae"] = "KR-67 Ifrit",
            ["B1B_Lancer"] = "Alkyon AB-4",
            ["MY_B1R"] = "Alkyon AB-4",
        };

        /// <summary>Aircraft whose mod brings no music at all, and the game's aircraft whose track they get.</summary>
        internal static readonly Dictionary<string, string> Silent = new Dictionary<string, string>
        {
            ["qs46"] = "VL-49 Tarantula",
            ["ms17poacher"] = "Q-4D Hammerhead",
            ["MQ53Mantis"] = "Q-4D Hammerhead",
            ["MY_MQ53N"] = "Q-4D Hammerhead",
            ["MY_RQ53"] = "Q-4D Hammerhead",
            ["MY_MQ53L"] = "Q-4D Hammerhead",
            ["ka50_blackshark"] = "SAH-46 Chicane",
            ["kestrel"] = "FS-20 Vortex",
            ["KR41A_Koshchei"] = "KR-67 Ifrit",
            ["JP_FS42"] = "KR-67 Ifrit",
            ["baanish_centurion"] = "SFB-81 Darkreach",
            ["baanish_praetor"] = "Alkyon AB-4",
        };
    }
}
