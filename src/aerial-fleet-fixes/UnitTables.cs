// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace AerialFleetFixes
{
    /// <summary>What Aerial Fleet Fixes knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>Aircraft that the plugin doesn't add to the Aigaion: drones, submarines, variants that the pack hides, the C-75, which the mod turns away, and the VL-49 Tarantula, which it gives a helipad of its own.</summary>
        internal static readonly HashSet<string> NotFromDeck = new HashSet<string>
        {
            "UCAV1",
            "P_MiniDrone1",
            "qs46",
            "ms17poacher",
            "MQ53Mantis",
            "MY_MQ53N",
            "MY_MQ53L",
            "QuadVTOL1",
            "JP_FQ20_AN",
            "kestrel",
            "CargoJet1",
            "ADF11F_WeaponUAV",
            "LVT_Belgorod",
            "LVT_Borei",
            "LVT_Columbia",
            "LVT_Ohio",
            "LVT_Leviathan",
            "JP_FS20_A",
            "JP_FS20_AHS",
            "JP_FS20_CHS",
            "JP_FS20_T",
            "JP_FS20_NA",
            "JP_FS20_EX",
            "JP_FQ20_A",
            "JP_KR67_NGAD",
            "JP_KRB67_B",
            "JP_KR67_U",
            "JP_KR67_Z",
            "JP_KR67_EKT",
            "JP_C75V",
            "JP_C75S",
            "JP_KC75T",
        };
    }
}
