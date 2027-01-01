using System;
using System.Collections.Generic;
using System.Globalization;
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
        internal uint[] Near;
        internal Dictionary<string, (uint unit, string voice)> Roles; // who speaks for each role that many units share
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
    private readonly Dictionary<string, double> spoken = new Dictionary<string, double>(); // when they were heard last
    private readonly Dictionary<Script.Trigger, Queue<string>> lately = new Dictionary<Script.Trigger, Queue<string>>();
    private readonly List<Exchange> queue = new List<Exchange>();
    private Exchange current;
    private float quietSince = float.NegativeInfinity;
    private uint lastSpeaker;

    /// <summary>Who a unit is, by its number; null if nobody there can speak any more.</summary>
    public Func<uint, Person?> Who = unit => new Person(null);

    /// <summary>Seconds that also pass between sessions.</summary>
    public Func<double> Wall = () => 0;

    /// <summary>Seconds before the packs for every mission say the same words again. An event with nothing fresh to say stays silent.</summary>
    public const double Rest = 1200;

    public Director(int seed) => random = new Random(seed);

    /// <summary>The exchanges that wait until the others of their trigger were heard, and when they were: to keep for the next session.</summary>
    public IEnumerable<string> Heard =>
        heard.Union(spoken.Where(s => Wall() - s.Value < Rest).Select(s => s.Key)).Select(key => spoken.TryGetValue(key, out double when)
            ? key + "\t" + when.ToString("0", CultureInfo.InvariantCulture) + (heard.Contains(key) ? "" : "\tagain") : key);

    /// <summary>What an earlier session kept of <see cref="Heard"/>.</summary>
    public void Remember(IEnumerable<string> exchanges)
    {
        foreach (string[] kept in exchanges.Select(e => e.Split('\t')))
        {
            if (kept.Length < 3) heard.Add(kept[0]);
            if (kept.Length > 1 && double.TryParse(kept[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double when)) spoken[kept[0]] = when;
        }
    }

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
        bool takesOver = false;
        uint[] near = happening.Near ?? new[] { happening.Voice };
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
            if (trigger.Play.Length > 0 && !trigger.Play.Any(p => Fresh(script, trigger, p) && Roles(script, p, near) != null)) continue;
            (hit ??= new List<Script.Trigger>()).Add(trigger);
            played.Add(trigger);
            if (trigger.Cooldown > 0f) rests[rest] = now + trigger.Cooldown;
            if (trigger.Play.Length == 0) continue;
            takesOver |= !trigger.Show;
            float from = now + trigger.After;
            queue.Add(new Exchange { Script = script, Trigger = trigger, Near = near, From = from, Until = from + Patience(trigger) });
        }
        // After all triggers were tested, so that their order in the script doesn't decide what one event does.
        if (hit != null)
            foreach (string flag in hit.SelectMany(t => t.Set))
                if (flag[0] == '!') flags.Remove(flag.Substring(1));
                else flags.Add(flag);
        return takesOver;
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
            {
                if (blocked && current.Trigger.Priority < Priority.Urgent) return null;
                if (Speak(current) is Cue next) return next;
            }
            current = null;
            quietSince = now;
        }
        queue.RemoveAll(e => now > e.Until || (now >= e.From && (!Holds(e.Trigger.If) || Hushed(e.Script))));
        while (true)
        {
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
            if (!Pick(best) || !(Speak(best) is Cue first)) continue; // whoever could have said it is gone
            current = best;
            return first;
        }
    }

    /// <summary>The exchange's next line, or null if its speaker is gone.</summary>
    private Cue? Speak(Exchange e)
    {
        Script.Line line = e.Lines[e.Next];
        string voice = null, name = null;
        if (e.Roles.TryGetValue(line.By, out var role))
        {
            if (!(Who(role.unit) is Person speaker)) return null;
            name = speaker.Name;
            voice = role.voice;
            lastSpeaker = role.unit;
        }
        e.Next++;
        return new Cue(e.Script, line, voice, name, e.Trigger.Priority);
    }

    /// <summary>
    /// Finds somebody for each role that many units share: each a unit of its own, with a voice of its own that the role's lines
    /// were recorded in. Null if there is nobody. Only now and then does the last speaker speak again.
    /// </summary>
    private Dictionary<string, (uint unit, string voice)> Roles(Script script, string[] exchange, uint[] near)
    {
        var roles = new Dictionary<string, (uint unit, string voice)>();
        Script.Line[][] parts = exchange.Select(id => script.Lines[id]).Distinct().GroupBy(l => l.By).Select(g => g.ToArray())
            .Where(g => script.Cast[g[0].By].Voices?.Length > 0).ToArray();
        if (parts.Length == 0) return roles;
        uint[] units = near.OrderBy(unit => unit == lastSpeaker ? 1 : 0).ToArray();
        bool Fill(int part)
        {
            if (part == parts.Length) return true;
            string by = parts[part][0].By;
            foreach (uint unit in units)
            {
                if (roles.Values.Any(r => r.unit == unit) || !(Who(unit) is Person person)) continue;
                string voice = VoiceOf(script.Cast[by], person, unit);
                if (voice == null || roles.Values.Any(r => r.voice == voice) || parts[part].Any(l => l.Voices != null && Array.IndexOf(l.Voices, voice) < 0)) continue;
                roles[by] = (unit, voice);
                if (Fill(part + 1)) return true;
                roles.Remove(by);
            }
            return false;
        }
        return Fill(0) ? roles : null;
    }

    /// <summary>A unit keeps its voice: the one it has elsewhere on the radio, or else one that its number decides.</summary>
    private static string VoiceOf(Script.Speaker role, Person person, uint unit)
    {
        if (person.Voice != null && Array.IndexOf(role.Voices, person.Voice) >= 0) return person.Voice;
        return role.Own && (person.Voice != null || person.Taken) ? null : role.Voices[unit % (uint)role.Voices.Length];
    }

    /// <summary>Whether these words have rested. A mission's story says what it has to say.</summary>
    private bool Fresh(Script script, Script.Trigger trigger, string[] exchange) =>
        script.Mission != null || trigger.Repeat || !spoken.TryGetValue(Key(exchange), out double when) || Math.Abs(Wall() - when) >= Rest;

    /// <summary>
    /// One of a trigger's exchanges, like a card from a shuffled deck: none comes back before all the others were heard that
    /// somebody here could say, and the second half of a round isn't in the first draws of the next.
    /// </summary>
    private bool Pick(Exchange e)
    {
        Script.Trigger trigger = e.Trigger;
        var ready = trigger.Play.Where(p => Fresh(e.Script, trigger, p)).Select(p => (play: p, roles: Roles(e.Script, p, e.Near))).Where(p => p.roles != null).ToList();
        if (ready.Count == 0) return false;
        if (!lately.TryGetValue(trigger, out Queue<string> recent)) lately[trigger] = recent = new Queue<string>();
        if (ready.All(p => heard.Contains(Key(p.play)))) heard.ExceptWith(trigger.Play.Select(Key));
        ready.RemoveAll(p => heard.Contains(Key(p.play)));
        var rested = ready.FindAll(p => !recent.Contains(Key(p.play)));
        if (rested.Count > 0) ready = rested; // an exchange of two triggers can be heard in one and recent in the other
        var choice = ready[random.Next(ready.Count)];
        string key = Key(choice.play);
        if (trigger.Play.Length > 1) heard.Add(key);
        spoken[key] = Wall();
        recent.Enqueue(key);
        if (recent.Count > trigger.Play.Length / 2) recent.Dequeue();
        e.Lines = choice.play.Select(id => e.Script.Lines[id]).ToArray();
        e.Roles = choice.roles;
        return true;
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
