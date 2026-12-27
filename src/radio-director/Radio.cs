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
    /// Something worth an alert and a mark on the map happened, for whoever shows those: what (General/README.md has the
    /// list), the name of what it is about or null, the unit or null, and its position in the scene, or zero if it has
    /// none. It comes once per event, as it happens, also when the voices leave it out to avoid repeats.
    /// </summary>
    public static event Action<string, string, Unit, UnityEngine.Vector3> Reported;

    /// <summary>
    /// Whether a script waits for this event in the mission that is running. Ask before working out an event's details: the
    /// answer costs next to nothing.
    /// </summary>
    public static bool Listens(string name) => Speech.On && Speech.Director.Listens(name);

    /// <summary>Tells the scripts about an event. Returns true if one of them speaks a mission's message.</summary>
    public static bool Raise(in Happening happening) => Speech.On && Speech.Director.Raise(happening, Speech.Clock);

    /// <summary>
    /// Whether the pilot with this callsign ("Viper 2-1") speaks with a voice of ours on Overwatch's radio, for whoever
    /// changes the sound of Overwatch's own.
    /// </summary>
    public static bool HasOwnVoice(string callsign) => Battlefield.PilotVoices.Knows(callsign) || Battlefield.CrewVoices.Knows(callsign);

    internal static void Report(string what, string about, Unit unit, UnityEngine.Vector3 place)
    {
        if (Reported == null) return;
        foreach (Action<string, string, Unit, UnityEngine.Vector3> show in Reported.GetInvocationList())
            try { show(what, about, unit, place); }
            catch (Exception e) { Plugin.Log.LogWarning($"A plugin that shows reports failed on {what}: {e.Message}"); }
    }

    /// <summary>An event about a unit: its name, type, kind, side and distance filled in.</summary>
    public static Happening About(string name, Unit unit) => Events.About(name, unit);
}
