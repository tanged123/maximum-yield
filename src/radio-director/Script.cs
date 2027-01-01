using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace RadioDirector;

/// <summary>
/// A pack's script.json: who speaks, what they say and when. README.md describes the format. No Unity types here, so the
/// checks can read scripts without the game.
/// </summary>
public sealed class Script
{
    /// <summary>The mission it belongs to, by the name the game shows; null for a pack that works in every mission.</summary>
    public string Mission;

    public Dictionary<string, Speaker> Cast = new Dictionary<string, Speaker>();
    public Dictionary<string, Line> Lines = new Dictionary<string, Line>();
    public List<Trigger> Triggers = new List<Trigger>();

    /// <summary>The folder with the recordings.</summary>
    [JsonIgnore] public string Folder;

    public sealed class Speaker
    {
        /// <summary>What the caption calls them.</summary>
        public string Name;

        public bool Enemy;

        /// <summary>
        /// For a role that many units share ("tank crew"): its voices. A unit keeps the voice it is given. Without any, the
        /// speaker is one person, and their id is the voice.
        /// </summary>
        public string[] Voices;

        /// <summary>Only units whose voice on the radio is one of these, or who have none yet, take the role.</summary>
        public bool Own;
    }

    public sealed class Line
    {
        [JsonIgnore] public string Id;

        /// <summary>Id of the speaker in the cast.</summary>
        public string By;

        /// <summary>The voices that say it, if not all of the role's.</summary>
        public string[] Voices;

        /// <summary>The words, as the caption shows them.</summary>
        public string Say;

        /// <summary>The words for the recording, where the caption would be read out wrong ("B-1Bs"). Only the recording scripts use it.</summary>
        public string Speak;

        /// <summary>How it is said: a mood the recording scripts know. Not used in the game.</summary>
        public string Feel;
    }

    public sealed class Trigger
    {
        /// <summary>The event that sets it off; see README.md for the list.</summary>
        public string On;

        /// <summary>What must be true of the event. Each key left out matches anything.</summary>
        public Test When = new Test();

        /// <summary>Flags that must be up, or with "!" in front must not be, both when the event comes and when the first line starts.</summary>
        public string[] If = Array.Empty<string>();

        /// <summary>Exchanges to choose from. Each is a list of line ids, spoken in a row.</summary>
        public string[][] Play = Array.Empty<string[]>();

        /// <summary>Flags to put up, or with "!" in front to take down, when the event comes.</summary>
        public string[] Set = Array.Empty<string>();

        public Priority Priority = Priority.Normal;

        /// <summary>Only on this one of the matching events, counted from 1; 0 for all of them.</summary>
        public int Nth;

        public bool Once;

        /// <summary>From 0 to 1.</summary>
        public float Chance = 1f;

        /// <summary>Seconds from the event until the exchange may start.</summary>
        public float After;

        /// <summary>Seconds an exchange may wait for its turn before it is dropped; 0 for what suits its priority.</summary>
        public float Stale;

        /// <summary>Seconds before the trigger may go off again.</summary>
        public float Cooldown;

        /// <summary>Triggers with the same group share their cooldowns.</summary>
        public string Group;

        /// <summary>The same words may come back soon: for answers to the player, which must never fail to come.</summary>
        public bool Repeat;

        /// <summary>For a mission's message: leave it on the screen as well, for a warning that must also be read.</summary>
        public bool Show;
    }

    /// <summary>Conditions on an event. Names may end in "*". Several names are separated by "|".</summary>
    public sealed class Test
    {
        public string Text, Unit, Type, Kind, Side, By;

        /// <summary>At most this far from the player's camera, in metres. An event without a place never matches.</summary>
        public float? Within;

        /// <summary>Limits for the event's number, both included.</summary>
        public float? Min, Max;
    }

    /// <summary>Reads a script and checks that it hangs together. Throws <see cref="InvalidDataException"/> if it doesn't.</summary>
    public static Script Parse(string json)
    {
        Script script;
        try
        {
            script = JsonConvert.DeserializeObject<Script>(json, new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });
        }
        catch (JsonException e)
        {
            throw new InvalidDataException(e.Message, e);
        }
        if (script == null) throw new InvalidDataException("it is empty");
        foreach (KeyValuePair<string, Line> entry in script.Lines)
        {
            entry.Value.Id = entry.Key;
            if (string.IsNullOrWhiteSpace(entry.Value.Say)) throw new InvalidDataException($"line {entry.Key} has no words");
            if (entry.Value.By == null || !script.Cast.ContainsKey(entry.Value.By))
                throw new InvalidDataException($"line {entry.Key} has no speaker from the cast");
            if (entry.Value.Voices != null && (script.Cast[entry.Value.By].Voices == null || entry.Value.Voices.Length == 0
                                               || Array.Exists(entry.Value.Voices, v => Array.IndexOf(script.Cast[entry.Value.By].Voices, v) < 0)))
                throw new InvalidDataException($"line {entry.Key} has a voice that isn't its speaker's");
        }
        foreach (KeyValuePair<string, Speaker> entry in script.Cast)
            if (string.IsNullOrWhiteSpace(entry.Value.Name)) throw new InvalidDataException($"speaker {entry.Key} has no name");
        foreach (Trigger trigger in script.Triggers)
        {
            if (string.IsNullOrEmpty(trigger.On)) throw new InvalidDataException("a trigger has no event");
            foreach (string[] exchange in trigger.Play)
            {
                if (exchange.Length == 0) throw new InvalidDataException($"a trigger on {trigger.On} plays an empty exchange");
                foreach (string id in exchange)
                    if (!script.Lines.ContainsKey(id)) throw new InvalidDataException($"a trigger on {trigger.On} plays {id}, which is no line");
            }
        }
        return script;
    }

    /// <summary>The recording of a line by a voice: "line.ogg" for one person, "line@voice.ogg" for a role.</summary>
    public string Recording(Line line, string voice) => voice == null ? line.Id + ".ogg" : line.Id + "@" + voice + ".ogg";
}

/// <summary>What comes first when several exchanges wait.</summary>
public enum Priority
{
    /// <summary>Background talk. Dropped, not queued, while anything else is being said or happened just before.</summary>
    Chatter,
    Normal,
    /// <summary>A mission's own scenes.</summary>
    Story,
    /// <summary>A warning about the next few seconds. Cuts off whoever is talking.</summary>
    Urgent
}
