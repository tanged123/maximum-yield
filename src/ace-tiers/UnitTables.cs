// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace AceTiers
{
    /// <summary>What Ace Tiers knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The aircraft of aces by tier, as the settings file lists them.</summary>
        internal static readonly string[] Jets =
        {
            "Aryx_LightFighter1, baanish_varun, JF17_Thunder, MiG21K, F4E_Phantom, MY_F4J, mig29_Fulcrum, mig29smt_Fulcrum, MY_MiG29K, Fighter1, Aryx_F16M_KingViper, F16XL, JAS39E_Gripen, Mirage4000, F15C_Eagle, 1509_palafighter1, RafaleM_AC8, Su33_FlankerD, BS_KR37Rosomakha, KF21_Boramae",
            "F35C_LightningII, Su47_Berkut, F15E_StrikeEagle, F15EX_MTD, solar_su30, Su35S, MiG31B, PALA_KR44_Revenant, SmallFighter1, JP_FS20_CTOL, P_Trisurface1, Su57_Felon, MY_Su57M, Multirole1, JP_KR67_B, JP_KR67_X2, Aryx_F22E_StrikeRaptor, AC7_YF23_BlackWidowII, F35A_Vector2080, MY_F35B, J16_StrikeFlanker, J20_NativeMinimum, MY_J20S, Reasonix_J35, Eroge_J36_Yulong, Aryx_Interceptor1, ASFX_ShindenII, Su34_Fullback, KR41A_Koshchei",
            "JP_FS42, CFA44_Nosferatu, X02S_StrikeWyvern, ADA01B_Adler, ADF01_FALKEN, XFA27_Scarface, ADFX02_Morgan, ADF11F_Raven, XFA33B_Fenrir, MY_FR88_Peregrine, BS_Nightjar",
        };
    }
}
