// Written by tools/units/build.py from the records in units/. Do not edit: change the record and run it again.
using System.Collections.Generic;

namespace Chaff
{
    /// <summary>What Chaff knows about single units. units/README.md says what each field of a record means.</summary>
    internal static class UnitTables
    {
        /// <summary>The older jets that get chaff, and how many bundles each carries.</summary>
        internal static readonly Dictionary<string, int> Bundles = new Dictionary<string, int>
        {
            ["A10E_Thunderbolt"] = 120,
            ["Su25_Frogfoot"] = 90,
            ["MY_Su39"] = 120,
            ["KY_A-6"] = 60,
            ["MiG21K"] = 60,
            ["F4E_Phantom"] = 60,
            ["MY_F4J"] = 60,
            ["Mirage4000"] = 90,
            ["Su33_FlankerD"] = 90,
            ["B52J"] = 180,
            ["KY_EA-6B"] = 60,
        };
    }
}
