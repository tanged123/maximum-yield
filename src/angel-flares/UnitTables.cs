// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace AngelFlares
{
    /// <summary>What Angel Flares knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The big transports and bombers that pour out a salvo of angel flares.</summary>
        internal static readonly HashSet<string> BigPlanes = new HashSet<string>
        {
            "P220Primrose",
            "P220PrimroseM",
            "Darkreach",
            "B1B_Lancer",
            "MY_B1R",
            "B52J",
            "baanish_centurion",
            "baanish_praetor",
            "P5_Mako",
            "E9_Blackout",
            "YAL1",
            "JP_KC75",
            "CargoJet1",
            "Aryx_CargoPlane1",
            "JP_AC75",
            "C31F_Transport",
            "AC91_Palisade",
            "JP_B75",
            "jp_bg280_bomber",
            "jp_superheavy_ground_test",
        };
    }
}
