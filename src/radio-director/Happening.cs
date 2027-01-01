namespace RadioDirector;

/// <summary>Something that happened in the battle. A struct, so that raising one costs nothing when no script listens.</summary>
public struct Happening
{
    /// <summary>The event's name, such as "destroyed".</summary>
    public string Name;

    /// <summary>A mission's message, or an objective's name.</summary>
    public string Text;

    /// <summary>The unit's own name in the mission, and its type's key in the game's files.</summary>
    public string Unit, Type;

    /// <summary>"aircraft", "ship", "vehicle", "building" or "missile".</summary>
    public string Kind;

    /// <summary>The unit's side: "own" or "enemy", as the player sees it.</summary>
    public string Side;

    /// <summary>Who did it: "you", "own" or "enemy".</summary>
    public string By;

    /// <summary>A number that goes with the event; README.md says which.</summary>
    public float Amount;

    /// <summary>Metres from the player's camera; negative if the event has no place.</summary>
    public float Distance;

    /// <summary>The unit's number, 0 for none. It is the one to speak, for a role that many units share, unless there are <see cref="Near"/>.</summary>
    public uint Voice;

    /// <summary>The units that could speak about it, or null. Two of them can talk to each other.</summary>
    public uint[] Near;

    public Happening(string name) : this()
    {
        Name = name;
        Distance = -1f;
    }
}

/// <summary>Somebody who speaks for a role that many units share.</summary>
public readonly struct Person
{
    /// <summary>What the caption calls them: their callsign, or what they fly.</summary>
    public readonly string Name;

    /// <summary>The voice they have everywhere else on the radio, if it is one of ours; null if they have none yet.</summary>
    public readonly string Voice;

    /// <summary>They have a voice elsewhere that isn't ours, so they would sound like two people.</summary>
    public readonly bool Taken;

    public Person(string name, string voice = null, bool taken = false)
    {
        Name = name;
        Voice = voice;
        Taken = taken;
    }
}
