using System;

namespace RadioDirector;

/// <summary>What other plugins use: events go in here, and what is being said can be read here.</summary>
public static class Radio
{
    /// <summary>One of our lines is being spoken.</summary>
    public static bool Talking => Speech.Talking;

    /// <summary>
    /// Set by whoever shows captions: speaker, words, whether it is an enemy, and seconds. Without anyone, lines go to the
    /// game's message box.
    /// </summary>
    public static Action<string, string, bool, float> Caption;

    /// <summary>Set by whoever knows the other voices: whether one of them has the radio, so that ours wait.</summary>
    public static Func<bool> Blocked;

    /// <summary>
    /// Whether a script waits for this event in the mission that is running. Ask before working out an event's details: the
    /// answer costs next to nothing.
    /// </summary>
    public static bool Listens(string name) => Speech.On && Speech.Director.Listens(name);

    /// <summary>Tells the scripts about an event. Returns true if one of them speaks a mission's message.</summary>
    public static bool Raise(in Happening happening) => Speech.On && Speech.Director.Raise(happening, Speech.Clock);

    /// <summary>An event about a unit: its name, type, kind, side and distance filled in.</summary>
    public static Happening About(string name, Unit unit) => Events.About(name, unit);
}
