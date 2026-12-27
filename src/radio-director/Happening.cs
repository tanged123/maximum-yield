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

    /// <summary>Which unit speaks, for a role with several voices: the same number always gets the same voice.</summary>
    public uint Voice;

    /// <summary>What the caption calls that unit; null for the name in the cast.</summary>
    public string Caller;

    public Happening(string name) : this()
    {
        Name = name;
        Distance = -1f;
    }
}
