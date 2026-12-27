using System.Collections.Generic;

namespace AirfieldLimits;

/// <summary>
/// Which modded aircraft fly from ships. Mods put land-based jets on carriers mostly by accident: they offer theirs
/// wherever the game offers the KR-67, and the game's carriers have that one.
/// </summary>
internal static class CarrierRules
{
    /// <summary>The Aigaion is a ship to the game, but it flies. Its aircraft start in the air and need no hook.</summary>
    internal const string FlyingCarrier = "P1112_Aigaion";

    /// <summary>Returns why the aircraft can't fly from a ship, or null when it can.</summary>
    internal static string Refuse(Airframe aircraft, bool hasTailHook)
    {
        if (!AirfieldRules.IsJudged(aircraft) || UnitTables.CarrierBased.Contains(aircraft.Key)) return null;
        if (UnitTables.LandBased.Contains(aircraft.Key)) return "is a land-based aircraft";
        return hasTailHook ? null : "has no tail hook";
    }
}
