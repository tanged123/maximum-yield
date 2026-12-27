using System.Collections.Generic;

namespace AirfieldLimits;

/// <summary>What the rules look at in an aircraft. Lengths are in metres.</summary>
internal readonly struct Airframe
{
    internal readonly string Key;
    internal readonly float Span, TakeoffDistance;
    internal readonly bool VerticalLanding;

    internal Airframe(string key, float span, float takeoffDistance, bool verticalLanding)
    {
        Key = key;
        Span = span;
        TakeoffDistance = takeoffDistance;
        VerticalLanding = verticalLanding;
    }
}

internal readonly struct Strip
{
    internal readonly float Length, Width;

    internal Strip(float length, float width)
    {
        Length = length;
        Width = width;
    }
}

/// <summary>
/// Which modded aircraft fit an airfield on land. The game never compares an aircraft with the runway in front of its
/// hangar: every hangar has a fixed list, and mods add themselves to it. How the game places its own aircraft is the
/// measure here, so nothing below is stricter than what it does with those.
/// </summary>
internal static class AirfieldRules
{
    /// <summary>
    /// Up to this take-off distance any field will do. It is what the game gives its lightest aircraft. Helicopters have
    /// 0 and submarines, which mods build as aircraft, have 1.
    /// </summary>
    internal const float ShortTakeoff = 100f;

    /// <summary>
    /// The game lets its fighters, which need 1200 m, use South Boscali's 1199 m runway. So 1% may be missing.
    /// </summary>
    internal const float Tolerance = 0.99f;

    /// <summary>
    /// The widest aircraft the game sends to a small field is the Darkreach with 36.5 m. Anything clearly wider is large.
    /// </summary>
    internal const float LargeSpan = 41f;

    /// <summary>
    /// What a large aircraft needs, whatever take-off distance its mod gives. The shortest runway from which the game flies
    /// its own large aircraft, the C-75, is 1883 m long and 30 m wide.
    /// </summary>
    internal const float LargeLength = 1850f, LargeWidth = 30f;

    /// <summary>From this span on, an aircraft fits only a hangar that takes the C-75, which has 75 m.</summary>
    internal const float GiantSpan = 60f;

    internal static bool IsModded(Airframe aircraft) => aircraft.Key != null && !UnitTables.Vanilla.Contains(aircraft.Key);

    /// <summary>On land the game offers these at helipads only, so a hangar that lists one is a helipad.</summary>
    internal static bool IsVanillaHelicopter(string key) => key == "UtilityHelo1" || key == "AttackHelo1";

    internal static bool IsJudged(Airframe aircraft) =>
        IsModded(aircraft) && !aircraft.VerticalLanding
        && aircraft.TakeoffDistance > ShortTakeoff;

    /// <summary>Returns why the aircraft can't fly from here, or null when it can.</summary>
    internal static string Refuse(Airframe aircraft, IReadOnlyList<Strip> runways, bool hangarTakesC75)
    {
        if (!IsJudged(aircraft)) return null;
        bool large = aircraft.Span > LargeSpan;
        if ((aircraft.Span > GiantSpan || UnitTables.LargeHangarOnly.Contains(aircraft.Key)) && !hangarTakesC75)
            return $"is {aircraft.Span:0} m wide and needs a large hangar";

        float length = aircraft.TakeoffDistance * Tolerance;
        if (large && length < LargeLength) length = LargeLength;
        float width = large ? LargeWidth : 0f;
        for (int i = 0; i < runways.Count; i++)
            if (runways[i].Length >= length && runways[i].Width >= width) return null;
        return large ? $"needs a runway of {length:0} x {width:0} m" : $"needs a runway of {length:0} m";
    }
}
