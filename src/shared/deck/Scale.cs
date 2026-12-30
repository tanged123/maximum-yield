using System;

namespace MaximumYield.Shared.Deck;

/// <summary>What moves a part of a cockpit. deck.py uses the same order.</summary>
internal enum Drive : byte
{
    /// <summary>The game's own script moves these two.</summary>
    Stick, Throttle,

    /// <summary>Degrees: how far the aircraft leans to the right, points up, and which way it heads.</summary>
    Roll, Pitch, Heading,

    /// <summary>Feet above the sea, feet above the ground, knots, feet per minute.</summary>
    Height, Ground, Speed, Climb,

    /// <summary>Times the speed of sound, and times the weight of the pilot.</summary>
    Mach, Load,

    /// <summary>From 0 to 1: how fast each engine turns, and how much fuel is left.</summary>
    LeftEngine, RightEngine, Fuel,

    /// <summary>Hours, with fractions.</summary>
    Clock,

    /// <summary>The controls, from -1 to 1. For second sticks, yokes and pedals.</summary>
    StickPitch, StickRoll, Pedals,

    /// <summary>From 0 to 1.</summary>
    Lever
}

/// <summary>How a dial turns a value into an angle in degrees, or a lever into a distance in metres. It says nothing about Unity, so that it can be checked.</summary>
internal readonly struct Scale
{
    internal readonly float Low, High, From, To;

    /// <summary>The needle goes round again and again, as on an altimeter. Otherwise it stops at both ends.</summary>
    internal readonly bool Endless;

    internal Scale(float low, float high, float from, float to, bool endless)
    {
        Low = low;
        High = high;
        From = from;
        To = to;
        Endless = endless;
    }

    internal float Of(float value)
    {
        float share = High == Low || float.IsNaN(value) ? 0f : (value - Low) / (High - Low);
        if (!Endless) share = Math.Clamp(share, 0f, 1f);
        float place = From + (To - From) * share;
        return Endless ? place % 360f : place;
    }
}
