using System;
using System.Collections.Generic;
using System.Linq;

namespace RadioDirector;

/// <summary>One line, ready to be spoken.</summary>
public readonly struct Cue
{
    public readonly Script Script;
    public readonly Script.Line Line;
    public readonly string Voice; // null for a speaker who is one person
    public readonly Priority Priority;

    /// <summary>What the caption calls the speaker.</summary>
    public readonly string Caller;

    public Cue(Script script, Script.Line line, string voice, string caller, Priority priority)
    {
        Caller = caller ?? script.Cast[line.By].Name;
        Script = script;
        Line = line;
        Voice = voice;
        Priority = priority;
    }

    public Script.Speaker Speaker => Script.Cast[Line.By];
}

/// <summary>
/// Decides what is said next: matches events with the scripts' triggers, keeps the flags and the queue, and drops what came
/// too late. It knows no Unity types and is told the time, so the checks can play a whole mission in a moment.
/// </summary>
public sealed class Director
{
    /// <summary>Seconds of silence between two exchanges, and before background talk.</summary>
    public const float Breath = 0.6f;
    public float ChatterGap = 12f;

    private sealed class Exchange
    {
        internal Script Script;
        internal Script.Trigger Trigger;
        internal Script.Line[] Lines;
        internal uint Voice;
        internal string Caller;
        internal float From, Until;
        internal int Next;
    }

    private readonly Random random;
    private readonly List<Script> scripts = new List<Script>();
    private readonly Dictionary<string, List<(Script script, Script.Trigger trigger)>> listeners =
        new Dictionary<string, List<(Script, Script.Trigger)>>();
    private readonly HashSet<string> flags = new HashSet<string>();
    private readonly Dictionary<Script.Trigger, int> seen = new Dictionary<Script.Trigger, int>();
    private readonly HashSet<Script.Trigger> played = new HashSet<Script.Trigger>();
    private readonly Dictionary<object, float> rests = new Dictionary<object, float>(); // by trigger, or by group name
    private readonly HashSet<string> heard = new HashSet<string>(); // exchanges, by their lines
    private readonly Dictionary<Script.Trigger, Queue<string>> lately = new Dictionary<Script.Trigger, Queue<string>>();
    private readonly List<Exchange> queue = new List<Exchange>();
    private Exchange current;
    private float quietSince = float.NegativeInfinity;

    public Director(int seed) => random = new Random(seed);

    /// <summary>The exchanges that wait until the others of their trigger were heard: to keep from one session to the next.</summary>
    public IReadOnlyCollection<string> Heard => heard;

    /// <summary>What an earlier session kept of <see cref="Heard"/>.</summary>
    public void Remember(IEnumerable<string> exchanges) => heard.UnionWith(exchanges);

    /// <summary>While a mission has this flag up, packs for every mission keep quiet.</summary>
    public const string Quiet = "quiet";

    /// <summary>A line that is being spoken should stop, because something more urgent waits.</summary>
    public bool Interrupts => current != null && current.Trigger.Priority < Priority.Urgent
                              && queue.Exists(e => e.Trigger.Priority == Priority.Urgent);

    /// <summary>A new mission: these scripts, nothing said yet. What was said lately is remembered, so repeats stay rare.</summary>
    public void Start(IEnumerable<Script> now)
    {
        scripts.Clear();
        listeners.Clear();
        flags.Clear();
        seen.Clear();
        played.Clear();
        rests.Clear();
        queue.Clear();
        current = null;
        quietSince = float.NegativeInfinity;
        foreach (Script script in now)
        {
            scripts.Add(script);
            foreach (Script.Trigger trigger in script.Triggers)
            {
                if (!listeners.TryGetValue(trigger.On, out var list)) listeners[trigger.On] = list = new List<(Script, Script.Trigger)>();
                list.Add((script, trigger));
            }
        }
    }

    /// <summary>Whether a script waits for this event, so that nobody has to work out its details for nothing.</summary>
    public bool Listens(string name) => listeners.ContainsKey(name);

    /// <summary>
    /// Something happened. Returns true if a script speaks a mission's message, which then needn't be on the screen as well.
    /// </summary>
    public bool Raise(in Happening happening, float now)
    {
        if (!listeners.TryGetValue(happening.Name, out var list)) return false;
        bool spoken = false;
        List<Script.Trigger> hit = null;
        foreach ((Script script, Script.Trigger trigger) in list)
        {
            if (!Matches(trigger.When, happening) || !Holds(trigger.If) || Hushed(script)) continue;
            seen[trigger] = seen.TryGetValue(trigger, out int times) ? times + 1 : 1;
            if (trigger.Nth > 0 && seen[trigger] != trigger.Nth) continue;
            if (trigger.Once && played.Contains(trigger)) continue;
            object rest = trigger.Group ?? (object)trigger;
            if (rests.TryGetValue(rest, out float until) && now < until) continue;
            if (trigger.Chance < 1f && random.NextDouble() >= trigger.Chance) continue;
            (hit ??= new List<Script.Trigger>()).Add(trigger);
            played.Add(trigger);
            if (trigger.Cooldown > 0f) rests[rest] = now + trigger.Cooldown;
            if (trigger.Play.Length == 0) continue;
            string[] lines = Pick(trigger);
            spoken |= !trigger.Show;
            float from = now + trigger.After;
            queue.Add(new Exchange
            {
                Script = script, Trigger = trigger, Voice = happening.Voice, Caller = happening.Caller, From = from, Until = from + Patience(trigger),
                Lines = lines.Select(id => script.Lines[id]).ToArray()
            });
        }
        // After all triggers were tested, so that their order in the script doesn't decide what one event does.
        if (hit != null)
            foreach (string flag in hit.SelectMany(t => t.Set))
                if (flag[0] == '!') flags.Remove(flag.Substring(1));
                else flags.Add(flag);
        return spoken;
    }

    /// <summary>
    /// The next line, if one may start now. Call it whenever nothing is being spoken; the last line then counts as over.
    /// blocked says that another mod's voice has the radio: only a warning goes ahead then.
    /// </summary>
    public Cue? Next(float now, bool blocked)
    {
        if (current == null && queue.Count == 0) return null;
        if (current != null)
        {
            bool cut = queue.Exists(e => e.Trigger.Priority == Priority.Urgent) && current.Trigger.Priority < Priority.Urgent;
            if (!cut && current.Next < current.Lines.Length)
                return blocked && current.Trigger.Priority < Priority.Urgent ? (Cue?)null : Speak(current);
            current = null;
            quietSince = now;
        }
        queue.RemoveAll(e => now > e.Until || (now >= e.From && (!Holds(e.Trigger.If) || Hushed(e.Script))));
        Exchange best = null;
        foreach (Exchange e in queue)
        {
            if (now < e.From) continue;
            if (best == null || e.Trigger.Priority > best.Trigger.Priority) best = e; // the same priority: first come, first served
        }
        if (best == null) return null;
        if (best.Trigger.Priority < Priority.Urgent)
        {
            float silence = now - quietSince;
            if (best.Trigger.Priority == Priority.Chatter && (blocked || silence < ChatterGap))
            {
                queue.Remove(best);
                return null;
            }
            if (blocked || silence < Breath) return null;
        }
        queue.Remove(best);
        current = best;
        return Speak(best);
    }

    private static Cue Speak(Exchange e)
    {
        Script.Line line = e.Lines[e.Next++];
        string[] voices = e.Script.Cast[line.By].Voices;
        // A unit keeps its voice. A second role in the same exchange takes the next one, so that two people never sound alike.
        int role = e.Lines.Select(l => l.By).Distinct().ToList().IndexOf(line.By);
        string voice = voices == null || voices.Length == 0 ? null : voices[(e.Voice + (uint)role) % (uint)voices.Length];
        return new Cue(e.Script, line, voice, role == 0 && voice != null ? e.Caller : null, e.Trigger.Priority);
    }

    /// <summary>
    /// One of a trigger's exchanges, like a card from a shuffled deck: none comes back before all the others were heard, and
    /// the second half of a round isn't in the first draws of the next.
    /// </summary>
    private string[] Pick(Script.Trigger trigger)
    {
        if (trigger.Play.Length == 1) return trigger.Play[0];
        if (!lately.TryGetValue(trigger, out Queue<string> recent)) lately[trigger] = recent = new Queue<string>();
        if (trigger.Play.All(p => heard.Contains(Key(p)))) heard.ExceptWith(trigger.Play.Select(Key));
        string[][] fresh = trigger.Play.Where(p => !heard.Contains(Key(p))).ToArray(), rested = fresh.Where(p => !recent.Contains(Key(p))).ToArray();
        if (rested.Length > 0) fresh = rested; // an exchange of two triggers can be heard in one and recent in the other
        string[] choice = fresh[random.Next(fresh.Length)];
        heard.Add(Key(choice));
        recent.Enqueue(Key(choice));
        if (recent.Count > trigger.Play.Length / 2) recent.Dequeue();
        return choice;
    }

    private static string Key(string[] exchange) => string.Join("|", exchange);

    private static float Patience(Script.Trigger trigger) => trigger.Stale > 0f ? trigger.Stale : trigger.Priority switch
    {
        Priority.Urgent => 2f,
        Priority.Story => 45f,
        Priority.Normal => 8f,
        _ => 3f
    };

    private bool Holds(string[] conditions)
    {
        foreach (string flag in conditions)
            if (flag[0] == '!' ? flags.Contains(flag.Substring(1)) : !flags.Contains(flag)) return false;
        return true;
    }

    private bool Hushed(Script script) => script.Mission == null && flags.Contains(Quiet);

    private static bool Matches(Script.Test test, in Happening h) =>
        Fits(test.Text, h.Text) && Fits(test.Unit, h.Unit) && Fits(test.Type, h.Type) && Fits(test.Kind, h.Kind)
        && Fits(test.Side, h.Side) && Fits(test.By, h.By)
        && (test.Within == null || (h.Distance >= 0f && h.Distance <= test.Within))
        && (test.Min == null || h.Amount >= test.Min) && (test.Max == null || h.Amount <= test.Max);

    internal static bool Fits(string pattern, string value)
    {
        if (pattern == null) return true;
        if (value == null) return false;
        if (pattern == value) return true; // first, because a mission's message may contain any of the signs below
        foreach (string one in pattern.Split('|'))
            if (one.EndsWith("*", StringComparison.Ordinal)
                    ? value.StartsWith(one.Substring(0, one.Length - 1), StringComparison.Ordinal)
                    : one == value) return true;
        return false;
    }
}
