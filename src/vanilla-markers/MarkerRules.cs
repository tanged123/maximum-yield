using System.Collections.Generic;

namespace VanillaMarkers;

internal enum UnitKind { Aircraft, Submarine, Missile, Ship, Carrier, Vehicle, Building, Other }

/// <summary>
/// Which of the game's own pictures a unit gets when its mod brought another one. Plain names only, so this can be
/// checked without the game.
/// </summary>
internal static class MarkerRules
{
    internal const string VehicleMap = "mapIcon_vehicle", MissileMap = "incomingMissile";

    /// <summary>The game's names for HUD markers all start like this, and no mod's own picture does.</summary>
    private const string HudPrefix = "hudIcon_";

    /// <summary>Map pictures that the game shares between units. Its aircraft and ships each have their own.</summary>
    private static readonly HashSet<string> SharedMap = new HashSet<string>
    {
        VehicleMap, MissileMap, "mapIcon_emplacement1", "mapIcon_parachute", "SmoothCircle", "Knob",
    };

    /// <summary>The short type that the game shows for its vehicles and guns, and the marker that goes with it.</summary>
    private static readonly Dictionary<string, string> ByCode = new Dictionary<string, string>
    {
        ["MBT"] = "armor", ["IFV"] = "IFV_wheeled", ["APC"] = "APC_wheeled", ["CEV"] = "CEV", ["AT"] = "lightAT",
        ["MRAP"] = "recon", ["ARTY"] = "MobileArt", ["MLRS"] = "MobileMLRS", ["TBM"] = "tbm",
        ["SPAAG"] = "SPAAG", ["AAA"] = "aaa", ["LADS"] = "aaa", ["AA"] = "sam", ["SAM IR"] = "mechMissile", ["SAM R"] = "sam",
        ["ATGM"] = "sam", ["MANPADS"] = "sam", ["RDR"] = "radar", ["CMD"] = "firecontrol",
        ["AMMO"] = "ammo", ["FUEL"] = "fuel", ["TRK"] = "supply",
    };

    internal static bool IsHudMarker(string sprite) => sprite != null && sprite.StartsWith(HudPrefix, System.StringComparison.Ordinal);

    internal static bool IsSharedMap(string sprite) => sprite != null && SharedMap.Contains(sprite);

    /// <summary>The HUD marker for a unit, without side: see <see cref="ForSide"/>.</summary>
    internal static string Hud(UnitKind kind, string code, float antiAir, float antiSurface, float radar)
    {
        switch (kind)
        {
            case UnitKind.Aircraft: return "aircraft";
            case UnitKind.Missile: return "missile";
            case UnitKind.Carrier: return "carrier";
            case UnitKind.Ship:
            case UnitKind.Submarine: return "ship";
            case UnitKind.Other: return "building"; // containers and pallets
        }
        if (code != null && ByCode.TryGetValue(code, out string marker)) return marker;
        if (kind == UnitKind.Building) return radar > 0f && antiAir == 0f ? "radar" : "building";
        if (antiAir > antiSurface) return "sam";
        if (antiSurface > 0f) return "armor";
        return radar > 0f ? "radar" : "supply";
    }

    /// <summary>The game has one picture for all aircraft and one for all missiles. The others differ by side.</summary>
    internal static string ForSide(string marker, bool hostile) =>
        HudPrefix + marker + (marker == "aircraft" || marker == "missile" ? "" : hostile ? "_hostile" : "_friendly");

    /// <summary>The game draws aircraft and ships on the map as their own outline, so those of mods stay.</summary>
    internal static bool HasOwnMapPicture(UnitKind kind) =>
        kind == UnitKind.Aircraft || kind == UnitKind.Submarine || kind == UnitKind.Ship || kind == UnitKind.Carrier;

    /// <summary>Null for buildings, which the game draws as a plain rectangle of their size.</summary>
    internal static string Map(UnitKind kind) =>
        kind == UnitKind.Missile ? MissileMap : kind == UnitKind.Building ? null : VehicleMap;

    /// <summary>The longest that a ship's drawing gets on the map, where 1 is the square around a vehicle's box.</summary>
    internal const float LongestShip = 2f;

    /// <summary>Large ships cover each other and the names on the map. <paramref name="drawn"/> is the share of its picture that a ship fills.</summary>
    internal static float ShipSize(float size, float drawn) => drawn > 0f && size * drawn > LongestShip ? LongestShip / drawn : size;

    /// <summary>The size that goes with a marker: the game draws missiles at half size.</summary>
    internal static float Size(UnitKind kind) => kind == UnitKind.Missile ? 0.5f : 1f;
}
