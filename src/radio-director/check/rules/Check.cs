// Plays small scripts through the director, a tenth of a second at a time, and compares what is said with what should be.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RadioDirector;
using RadioDirector.Battlefield;

int failed = 0;

const string Cast = "\"cast\": {\"hq\": {\"name\": \"HQ\"}, \"foe\": {\"name\": \"FOE\", \"enemy\": true}, "
    + "\"pilot\": {\"name\": \"PILOT\", \"voices\": [\"v0\", \"v1\", \"v2\"]}, \"tank\": {\"name\": \"TANK\", \"voices\": [\"v0\", \"v1\", \"v2\"]}},"
    + "\"lines\": {" + "\"p\": {\"by\": \"pilot\", \"say\": \"p\"}, \"t\": {\"by\": \"tank\", \"say\": \"t\"},";

Script Make(string triggers, string mission = "M")
{
    string lines = string.Join(",", "abcdef".Select(c => $"\"{c}\": {{\"by\": \"hq\", \"say\": \"{c}\"}}"));
    return Script.Parse($"{{{(mission == null ? "" : $"\"mission\": \"{mission}\",")} {Cast} {lines}}}, \"triggers\": [{triggers}]}}");
}

// Says what is spoken when these events come at these times. A line takes two seconds.
string Run(IEnumerable<Script> scripts, (float at, Happening what)[] events, Func<float, bool> blocked = null, float seconds = 60f, int seed = 1)
{
    var director = new Director(seed);
    director.Start(scripts);
    var said = new List<string>();
    float until = 0f;
    int next = 0;
    for (int tick = 0; tick < seconds * 10; tick++)
    {
        float now = tick / 10f;
        for (; next < events.Length && events[next].at <= now; next++) director.Raise(events[next].what, now);
        if (now < until && !director.Interrupts) continue;
        if (director.Next(now, blocked != null && blocked(now)) is not Cue cue) continue;
        said.Add(cue.Voice == null ? cue.Line.Id : cue.Line.Id + cue.Voice);
        until = now + 2f;
    }
    return string.Join(" ", said);
}

Happening E(string name, string unit = null, string by = null, float amount = 0f, float distance = -1f, uint voice = 0, string text = null) =>
    new Happening(name) { Unit = unit, By = by, Amount = amount, Distance = distance, Voice = voice, Text = text };

void Is(string what, string got, string expected)
{
    if (got == expected) return;
    failed++;
    Console.WriteLine($"FAILED {what}: \"{got}\" instead of \"{expected}\"");
}

void One(string what, string triggers, string expected, params (float, Happening)[] events) => Is(what, Run(new[] { Make(triggers) }, events), expected);

One("an exchange in order", "{\"on\": \"x\", \"play\": [[\"a\", \"b\"]]}", "a b", (1, E("x")));
One("another event", "{\"on\": \"x\", \"play\": [[\"a\"]]}", "", (1, E("y")));
One("a mission's message with special signs", "{\"on\": \"message\", \"when\": {\"text\": \"Go | now*\"}, \"play\": [[\"a\"]]}", "a", (1, E("message", text: "Go | now*")));
One("names with a star, and several", "{\"on\": \"x\", \"when\": {\"unit\": \"Lancer*|Felon 1\"}, \"play\": [[\"a\"]]}", "a a",
    (1, E("x", "Lancer 2")), (5, E("x", "Felon 1")), (10, E("x", "Felon 2")), (15, E("x")));
One("who did it, how far, how much", "{\"on\": \"x\", \"when\": {\"by\": \"you\", \"within\": 100, \"min\": 5}, \"play\": [[\"a\"]]}", "a",
    (1, E("x", by: "you", amount: 5, distance: 50)), (5, E("x", by: "own", amount: 5, distance: 50)), (10, E("x", by: "you", amount: 4, distance: 50)),
    (15, E("x", by: "you", amount: 5, distance: 101)), (20, E("x", by: "you", amount: 5)));
One("once", "{\"on\": \"x\", \"once\": true, \"play\": [[\"a\"]]}", "a", (1, E("x")), (5, E("x")));
One("the second time", "{\"on\": \"x\", \"nth\": 2, \"play\": [[\"a\"]]}", "a", (1, E("x")), (5, E("x")), (10, E("x")));
One("a cooldown shared by a group", "{\"on\": \"x\", \"cooldown\": 20, \"group\": \"g\", \"play\": [[\"a\"]]}, {\"on\": \"y\", \"cooldown\": 20, \"group\": \"g\", \"play\": [[\"b\"]]}",
    "a b", (1, E("x")), (5, E("y")), (25, E("y")));
One("flags choose the ending", "{\"on\": \"x\", \"set\": [\"f\"]}, {\"on\": \"y\", \"if\": [\"f\"], \"play\": [[\"a\"]]}, {\"on\": \"y\", \"if\": [\"!f\"], \"play\": [[\"b\"]]}",
    "b a", (1, E("y")), (5, E("x")), (6, E("y")));
One("a flag put up by an event doesn't change that event", "{\"on\": \"x\", \"set\": [\"f\"], \"play\": [[\"a\"]]}, {\"on\": \"x\", \"if\": [\"f\"], \"play\": [[\"b\"]]}",
    "a a b", (1, E("x")), (10, E("x")));
One("a delayed line that no longer fits", "{\"on\": \"x\", \"after\": 10, \"if\": [\"!f\"], \"play\": [[\"a\"]]}, {\"on\": \"y\", \"set\": [\"f\"]}", "", (1, E("x")), (5, E("y")));
One("stories before the rest", "{\"on\": \"x\", \"play\": [[\"a\"]]}, {\"on\": \"x\", \"play\": [[\"b\"]]}, {\"on\": \"x\", \"priority\": \"story\", \"play\": [[\"c\"]]}", "c a b", (1, E("x")));
One("a warning cuts in and the cut exchange ends", "{\"on\": \"x\", \"priority\": \"story\", \"play\": [[\"a\", \"b\"]]}, {\"on\": \"y\", \"priority\": \"urgent\", \"play\": [[\"c\"]]}",
    "a c", (1, E("x")), (2, E("y")));
One("too late", "{\"on\": \"x\", \"play\": [[\"a\", \"b\", \"c\"]]}, {\"on\": \"y\", \"stale\": 3, \"play\": [[\"d\"]]}", "a b c", (1, E("x")), (2, E("y")));
One("background talk needs quiet", "{\"on\": \"x\", \"play\": [[\"a\"]]}, {\"on\": \"y\", \"priority\": \"chatter\", \"play\": [[\"b\"]]}", "a b",
    (1, E("x")), (4, E("y")), (20, E("y")));

// Lines come like cards from a shuffled deck, which the next mission and the next session go on with.
Script deck = Make("{\"on\": \"x\", \"play\": [[\"a\"], [\"b\"], [\"c\"], [\"d\"], [\"e\"], [\"f\"]]}");
// The line before counts as over at the first call, and the next comes after a breath.
string Spoken(Director director, float now) => (director.Next(now, false) ?? director.Next(now + 1f, false)).Value.Line.Id;
for (int seed = 1; seed <= 20; seed++)
{
    var played = new List<string>();
    string[] kept = Array.Empty<string>();
    for (int session = 0; session < 6; session++) // two lines each, so three sessions are a round
    {
        var director = new Director(seed + session);
        director.Remember(kept);
        director.Start(new[] { deck });
        for (int i = 0; i < 2; i++)
        {
            director.Raise(E("x"), i * 10f);
            played.Add(Spoken(director, i * 10f + 1f));
        }
        kept = director.Heard.ToArray();
    }
    Is("every line once in a round", played.Take(6).Distinct().Count() + " " + played.Skip(6).Distinct().Count(), "6 6");

    var one = new Director(seed);
    one.Start(new[] { deck });
    string before = null;
    for (int i = 0; i < 60; i++)
    {
        one.Raise(E("x"), i * 10f);
        string now = Spoken(one, i * 10f + 1f);
        if (now == before) Is("the same line twice in a row", now, "another");
        before = now;
    }
}
One("a unit keeps its voice, a second role gets another", "{\"on\": \"x\", \"play\": [[\"p\", \"t\", \"p\"]]}", "pv1 tv0 pv1", (1, Near("x", 4, 3)));

// Units 1 and 4 would sound alike, 7 is gone, 100 to 102 have a voice elsewhere on the radio, and 200's isn't one of ours.
Happening Near(string name, params uint[] units) => new Happening(name) { Near = units };
Person? Known(uint unit) => unit == 7 ? null : unit == 200 ? new Person("U200", null, true) : new Person("U" + unit, unit >= 100 ? "v" + (unit - 100) : null);
string Cues(Script script, Happening what)
{
    var director = new Director(1) { Who = Known };
    director.Start(new[] { script });
    director.Raise(what, 1f);
    var said = new List<string>();
    while (director.Next(2f, false) is Cue cue) said.Add(cue.Caller + ":" + cue.Line.Id + cue.Voice);
    return string.Join(" ", said);
}
const string Talk = "{\"on\": \"x\", \"play\": [[\"p\", \"t\", \"p\"]]}";
Is("everybody goes by their own name", Cues(Make(Talk), Near("x", 4, 3)), "U4:pv1 U3:tv0 U4:pv1");
Is("nobody talks to himself", Cues(Make(Talk), Near("x", 4)), "");
Is("nor to somebody who sounds the same", Cues(Make(Talk), Near("x", 4, 1)), "");
Is("the dead are silent", Cues(Make("{\"on\": \"x\", \"play\": [[\"p\"]]}"), Near("x", 7)), "");
Is("another takes over", Cues(Make("{\"on\": \"x\", \"play\": [[\"p\"]]}"), Near("x", 7, 3)), "U3:pv0");
var fading = new Director(1) { Who = Known };
fading.Start(new[] { Make(Talk) });
fading.Raise(Near("x", 4, 3), 1f);
string last = fading.Next(2f, false)?.Caller;
fading.Who = unit => null;
Is("who dies in the middle of a talk ends it", last + " " + (fading.Next(4f, false)?.Caller ?? "nobody"), "U4 nobody");
Is("a voice from elsewhere on the radio", Cues(Make("{\"on\": \"x\", \"play\": [[\"p\"]]}"), Near("x", 102)), "U102:pv2");
Script Own(string more) => Script.Parse("{" + Cast.Replace("\"PILOT\",", "\"PILOT\", \"own\": true,").Replace("\"say\": \"p\"", more + "\"say\": \"p\"").TrimEnd(',') + "}, \"triggers\": [{\"on\": \"x\", \"play\": [[\"p\"]]}]}");
Is("a role for our own voices", Cues(Own(""), Near("x", 200)) + "," + Cues(Own(""), Near("x", 200, 101)), ",U101:pv1");
Is("a line that only some have recorded", Cues(Own("\"voices\": [\"v2\"], "), Near("x", 101)) + "," + Cues(Own("\"voices\": [\"v2\"], "), Near("x", 101, 102)), ",U102:pv2");

// Outside of the stories the same words rest for twenty minutes of real time, also between sessions. Answers don't.
foreach (bool repeat in new[] { false, true })
{
    Script rested = Make("{\"on\": \"x\", " + (repeat ? "\"repeat\": true, " : "") + "\"play\": [[\"a\"], [\"b\"]]}", null);
    string[] keep = Array.Empty<string>();
    string heardWords = "";
    foreach (double minute in new double[] { 0, 1, 2, 19, 20.5, 22, 30 })
    {
        var director = new Director(1) { Wall = () => minute * 60 };
        director.Remember(keep);
        director.Start(new[] { rested });
        director.Raise(E("x"), 1f);
        heardWords += director.Next(2f, false) is Cue ? "+" : "-";
        keep = director.Heard.ToArray();
    }
    Is(repeat ? "answers always come" : "words rest", heardWords, repeat ? "+++++++" : "++--++-");
}

string calls = Run(new[] { Make("{\"on\": \"x\", \"play\": [[\"a\"], [\"b\"], [\"c\"], [\"d\"]]}") }, Enumerable.Range(0, 10).Select(i => (i * 5f, E("x"))).ToArray());
string[] order = calls.Split(' ');
for (int i = 2; i < order.Length; i++)
    if (order[i] == order[i - 1] || order[i] == order[i - 2]) Is("no line again while half of them rest", calls, "different ones");
Is("ten calls", order.Length.ToString(), "10");

var both = new[] { Make("{\"on\": \"x\", \"set\": [\"quiet\"], \"play\": [[\"a\"]]}"), Make("{\"on\": \"y\", \"play\": [[\"b\"]]}", null) };
Is("a mission silences the packs for every mission", Run(both, new[] { (1f, E("y")), (5f, E("x")), (10f, E("y")) }), "b a");
var story = new[] { Make("{\"on\": \"x\", \"priority\": \"story\", \"play\": [[\"a\"]]}, {\"on\": \"y\", \"priority\": \"urgent\", \"play\": [[\"b\"]]}") };
Is("another voice has the radio", Run(story, new[] { (1f, E("x")), (3f, E("y")) }, now => now < 10f), "b a");

foreach (string broken in new[]
         {
             "", "{", "{\"cost\": 1}", "{\"lines\": {\"a\": {\"by\": \"x\", \"say\": \"a\"}}}", "{\"triggers\": [{\"on\": \"x\", \"play\": [[\"a\"]]}]}",
             "{\"triggers\": [{\"play\": []}]}"
         })
    try
    {
        Script.Parse(broken);
        Is("a broken script", broken, "refused");
    }
    catch (InvalidDataException) { }

// Squadrons: "own" and "same" are variants with a recorded name, "new" has a name that nobody recorded.
SquadronNames Names() => new(new() { ["own"] = "Longhorn", ["same"] = "Longhorn", ["new"] = "Lancet", ["new2"] = "Lancet", ["f16"] = "Viper" }, new[] { "Longhorn" });
var names = Names();
Is("a type has its own name", names.For("own", false, 0f), "Longhorn");
Is("a variant shares it", names.For("same", false, 1f), "Longhorn");
Is("an unrecorded name borrows one", names.For("new", false, 2f), "Viper");
Is("its variant borrows the same", names.For("new2", false, 3f), "Viper");
Is("a lent name isn't given twice", names.For("f16", false, 4f), "Hornet");
Is("a helicopter borrows a helicopter's", names.For("unknown", true, 5f), "Cujo");
Is("a type keeps its name while it flies", names.For("f16", false, 50f), "Hornet");
Is("and after a pause if nobody took it", names.For("new", false, 500f), "Viper");
names = Names();
var given = Enumerable.Range(0, 21).Select(i => names.For("type" + i, false, i)).ToArray();
Is("twenty types have twenty names", given.Take(20).Distinct().Count().ToString(), "20");
Is("then there is none left", given[20] ?? "none", "none");
Is("until a squadron is gone for a minute", names.For("late", false, 61f), given[0]);
names.For("type1", false, 61f);
Is("and it returns under another name", names.For("type0", false, 62.5f), given[2]);

// Pilots: Viper 1-1 and Colt 1-1 are the same person, Viper 2-1 is another.
const string Pilots = """
    {"calm": ["up"],
     "callsigns": {"Viper 1-1": {"voice": "a", "text": "Viper one-one", "calm": "v11c", "fight": "v11f"},
                   "Colt 1-1": {"voice": "a", "text": "Colt one-one", "calm": "c11c", "fight": "c11f"},
                   "Viper 2-1": {"voice": "b", "text": "Viper two-one", "calm": "v21c", "fight": "v21f"}},
     "voices": {"a": {"up": [{"file": "u", "text": "Up."}], "fox": [{"file": "1", "text": "1"}, {"file": "2", "text": "2"}, {"file": "3", "text": "3"}]},
                "b": {"up": [{"file": "w", "text": "Wheels up."}]}}}
    """;
var pack = PilotPack.Parse(Pilots, new Random(1));
string Says(string callsign, string occasion) => pack.Next(callsign, occasion, out var call) ? $"{call.Name.File} {call.Name.Text} {call.Phrase.File}" : "nothing";
Is("a routine call is calm", Says("Viper 1-1", "up"), "v11c Viper one-one u");
Is("each pilot has own words", Says("Viper 2-1", "up"), "v21c Viper two-one w");
Is("a call in a fight isn't", Says("Viper 1-1", "fox").Substring(0, 4), "v11f");
Is("an event without a phrase", Says("Viper 2-1", "fox") + " " + pack.Has("Viper 2-1", "fox"), "nothing False");
Is("an unknown callsign", Says("Nomad 1-1", "up") + " " + pack.Knows("Nomad 1-1") + " " + pack.Knows(null), "nothing False False");
pack = PilotPack.Parse(Pilots, new Random(2));
var fox = Enumerable.Range(0, 300).Select(i => Says(i % 2 == 0 ? "Viper 1-1" : "Colt 1-1", "fox").Last()).ToArray();
Is("a pilot says everything before repeating, under both names", Enumerable.Range(0, 100).All(i => fox.Skip(3 * i).Take(3).Distinct().Count() == 3).ToString(), "True");
Is("and never the same twice in a row", Enumerable.Range(1, 299).Any(i => fox[i] == fox[i - 1]).ToString(), "False");
foreach (string broken in new[] { "{}", Pilots.Replace("\"b\": {", "\"c\": {") })
    try
    {
        PilotPack.Parse(broken, new Random());
        Is("a broken list of pilots", broken, "refused");
    }
    catch (InvalidDataException) { }

// Drones that do the same thing within a moment make one call.
var drones = new DroneCalls();
string Calls(float now)
{
    var said = new List<string>();
    while (drones.Next(now, out string what, out int number)) said.Add(what + number);
    return string.Join(" ", said);
}
drones.Add("lost", 2, 0f);
drones.Add("attack", 1, 0.1f);
drones.Add("attack", 3, 0.3f);
Is("a moment is waited", Calls(0.5f), "");
Is("two drones, one call", Calls(1f), "lost2 attack0");
drones.Add("attack", 1, 2f);
drones.Add("attack", 1, 2.1f);
Is("one drone twice is still that drone", Calls(3f), "attack1");
Is("said once", Calls(4f), "");
Script dronePack = args.Length > 1 ? Script.Parse(File.ReadAllText(args[1])) : null;
foreach (string what in new[] { "away", "attack", "escort", "hold", "hunt", "unable", "missile", "empty", "empty.target", "fuel", "lost", "returning", "aboard", "ready", "last" })
    foreach (string who in dronePack == null ? Array.Empty<string>() : new[] { "1", "8", "several" })
        Is($"drone.{what} of {who}", Run(new[] { dronePack }, new[] { (20f, E("drone." + what, who)) }), what + "-" + who);

// The stories themselves must at least read.
foreach (string file in args.Length > 0 ? Directory.GetFiles(args[0], "story.json", SearchOption.AllDirectories) : Array.Empty<string>())
    try
    {
        Script script = Script.Parse(File.ReadAllText(file));
        Console.WriteLine($"{script.Mission}: {script.Lines.Count} lines, {script.Triggers.Count} triggers");
    }
    catch (InvalidDataException e)
    {
        failed++;
        Console.WriteLine($"FAILED {file}: {e.Message}");
    }

Console.WriteLine(failed == 0 ? "All rules hold" : $"{failed} failed");
return failed == 0 ? 0 : 1;
