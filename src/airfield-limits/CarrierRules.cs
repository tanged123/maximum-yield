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

    /// <summary>Aircraft whose mod gives them a tail hook, but whose real model never flew from a ship.</summary>
    private static readonly HashSet<string> LandBased = new HashSet<string>
    {
        "Aryx_F16M_KingViper",
    };

    /// <summary>Aircraft that belong on ships although no tail hook can be selected for them.</summary>
    private static readonly HashSet<string> CarrierBased = new HashSet<string>
    {
        "ADFX02_Morgan",      // its mod fits it to carrier elevators and catapults, but it has no hook to land with
        "XFA27_Scarface",     // carrier-based by its description, with a hook of its own
        "qs46",               // a tiltrotor, made as an escort for helicopters
        "Aryx_PropAttacker1", // a light propeller aircraft, like the CI-22 that the game flies from its carriers
    };

    /// <summary>Returns why the aircraft can't fly from a ship, or null when it can.</summary>
    internal static string Refuse(Airframe aircraft, bool hasTailHook)
    {
        if (!AirfieldRules.IsJudged(aircraft) || CarrierBased.Contains(aircraft.Key)) return null;
        if (LandBased.Contains(aircraft.Key)) return "is a land-based aircraft";
        return hasTailHook ? null : "has no tail hook";
    }
}
