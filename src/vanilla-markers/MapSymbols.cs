using System.Collections.Generic;

namespace VanillaMarkers;

/// <summary>
/// Which map symbol a vehicle or ship gets: one symbol per type of unit, the same for the game's units and those of mods.
/// Plain names only, so this can be checked without the game. The names are those in symbols/symbols.txt.
/// </summary>
internal static class MapSymbols
{
    /// <summary>The short type that the game shows for its vehicles, which many mods use as well.</summary>
    private static readonly Dictionary<string, string> ByCode = new Dictionary<string, string>
    {
        ["MBT"] = "tank", ["HT"] = "heavy_tank", ["TD"] = "tank_destroyer", ["IFV"] = "ifv", ["APC"] = "apc",
        ["MRAP"] = "recon", ["REC"] = "recon", ["AT"] = "anti_tank", ["ATGM"] = "anti_tank", ["UGV"] = "robot",
        ["ARTY"] = "artillery", ["MLRS"] = "rocket_artillery", ["TBM"] = "ballistic_missile", ["ASM"] = "cruise_missile", ["UAV"] = "drone_launcher",
        ["SPAAG"] = "aa_gun", ["AAA"] = "aa_gun", ["C-UAS"] = "sam_ir", ["AA"] = "sam_ir", ["SAM IR"] = "sam_ir", ["MANPADS"] = "sam_ir",
        ["SAM R"] = "sam_radar", ["LADS"] = "laser", ["RDR"] = "radar", ["EW"] = "jammer", ["CMD"] = "command",
        ["TRK"] = "supply", ["AMMO"] = "ammo", ["FUEL"] = "fuel", ["CEV"] = "engineer",
    };

    /// <summary>
    /// The units that we know, by the name that missions use: those in units/, and guns that the game counts as buildings.
    /// </summary>
    private static readonly Dictionary<string, string> ByKey = Units(UnitTables.BySymbol, new Dictionary<string, string>
    {
        ["sam_fixed"] = "Emplacement1_MANPADS", ["gun"] = "1509_406buildingarty", ["aa_gun_fixed"] = "Emplacement1_23mm",
    });

    /// <summary>What NO Infantry's keys start with. The rest is the kind of squad.</summary>
    private const string SquadKey = "LEO_INF_", AnySquad = "infantry";

    private static readonly Dictionary<string, string> BySquad = new Dictionary<string, string>
    {
        ["ASSAULT_SQUAD"] = "infantry_assault", ["AT_SQUAD"] = "infantry_at", ["MG_TEAM"] = "infantry_mg", ["MANPADS"] = "infantry_manpads",
        ["RECON"] = "infantry_recon", ["GROUND_MORTAR"] = "infantry_mortar", ["PARATROOPER"] = "infantry_para",
    };

    /// <summary>Every symbol that a rule can give.</summary>
    internal static IEnumerable<string> Used
    {
        get
        {
            foreach (string symbol in ByCode.Values) yield return symbol;
            foreach (string symbol in ByKey.Values) yield return symbol;
            foreach (string symbol in BySquad.Values) yield return symbol;
            yield return AnySquad;
            foreach (string symbol in new[] { "carrier", "frigate", "submarine", "sam_radar", "tank", "radar", "supply", "ammo_crate", "fuel_crate", "naval_crate" }) yield return symbol;
        }
    }

    /// <summary>Null for units that keep their own picture: aircraft, missiles, scenery, and buildings except the guns in the list.</summary>
    internal static string For(UnitKind kind, string key, string code, float antiAir, float antiSurface, float radar, string shownName = null)
    {
        if (kind == UnitKind.Submarine) return "submarine";
        if (kind == UnitKind.Other) return Cargo(code, key + shownName);
        bool ship = kind == UnitKind.Ship || kind == UnitKind.Carrier;
        if (!ship && kind != UnitKind.Vehicle && kind != UnitKind.Building) return null;
        if (key != null && ByKey.TryGetValue(key, out string symbol)) return symbol;
        if (key != null && key.StartsWith(SquadKey, System.StringComparison.Ordinal))
            return BySquad.TryGetValue(key.Substring(SquadKey.Length), out symbol) ? symbol : AnySquad;
        if (kind == UnitKind.Building) return null; // the game draws it as a rectangle of its size
        // A unit of a mod that this list doesn't know yet.
        if (ship) return kind == UnitKind.Carrier ? "carrier" : "frigate";
        if (code != null && ByCode.TryGetValue(code, out symbol)) return symbol;
        if (antiAir > antiSurface) return "sam_radar";
        if (antiSurface > 0f) return "tank";
        return radar > 0f ? "radar" : "supply";
    }

    /// <summary>The game's containers and pallets, and those of mods. Its container-shaped scenery has another short type.</summary>
    private static string Cargo(string code, string names) =>
        code == "FUEL" ? "fuel_crate"
        : code != "CTNR" ? null
        : names.IndexOf("naval", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "naval_crate" : "ammo_crate";

    /// <summary>Turns lists of the units of each symbol into the symbol of each unit.</summary>
    private static Dictionary<string, string> Units(params Dictionary<string, string>[] lists)
    {
        var all = new Dictionary<string, string>();
        foreach (Dictionary<string, string> list in lists)
            foreach (KeyValuePair<string, string> line in list)
                foreach (string key in line.Value.Split(' ')) all.Add(key, line.Key);
        return all;
    }
}
