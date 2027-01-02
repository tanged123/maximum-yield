// Plays battles through Battle.cs and checks what people would talk about. Prints "fine" and returns 0 if all is well.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RadioDirector;
using RadioDirector.Battlefield;

int failed = 0;
void Is(string what, IEnumerable<string> got, params string[] wanted)
{
    if (got.SequenceEqual(wanted)) return;
    failed++;
    Console.WriteLine($"{what}: wanted [{string.Join(", ", wanted)}], got [{string.Join(", ", got)}]");
}
Loss Of(float time, Kind kind, bool ours, float value = 100f, bool me = false, bool wasMe = false, bool ace = false, bool drone = false) =>
    new Loss { Time = time, Kind = kind, Ours = ours, Value = value, ByPlayer = me, WasPlayer = wasMe, WasAce = ace, WasDrone = drone };

// The player's streak: each step is told once, to friends and foes, and starts again after a loss.
var b = new Battle();
Is("first kill", b.Add(Of(1, Kind.Aircraft, false, me: true)), "enemy.down", "first.kill");
Is("second kill", b.Add(Of(2, Kind.Aircraft, false, me: true)), "enemy.down");
Is("third kill", b.Add(Of(3, Kind.Aircraft, false, me: true)), "player.streak3", "enemy.streak3", "enemy.down");
Is("fourth kill", b.Add(Of(4, Kind.Aircraft, false, me: true)), "enemy.down");
Is("shot down", b.Add(Of(5, Kind.Aircraft, true, wasMe: true)), "player.down", "enemy.playerdown");
Is("shot down again, unnoticed", b.Add(Of(6, Kind.Aircraft, true, wasMe: true)), "player.down");
Is("one kill after that", b.Add(Of(7, Kind.Aircraft, false, me: true)), "enemy.down");

// Nobody was aboard a drone: a loss like any other, but nobody mourns it or looks for a parachute.
b = new Battle();
Is("our drone", b.Add(Of(1, Kind.Aircraft, true, drone: true)));
Is("the player's own drone", b.Add(Of(2, Kind.Aircraft, true, wasMe: true, drone: true)));
Is("their drone", b.Add(Of(3, Kind.Aircraft, false, me: true, drone: true)), "first.kill");
Is("three of their drones", Enumerable.Range(4, 2).SelectMany(i => b.Add(Of(i, Kind.Aircraft, false, me: true, drone: true))), "player.streak3", "enemy.streak3");

// A bomb on a column is not ten kills.
b = new Battle();
var column = Enumerable.Range(0, 7).SelectMany(i => b.Add(Of(i, Kind.Vehicle, false, 5f, me: true))).ToList();
Is("seven vehicles", column.Where(e => e.StartsWith("player.")));
Is("the ninth", Enumerable.Range(7, 2).SelectMany(i => b.Add(Of(i, Kind.Vehicle, false, 5f, me: true))).Where(e => e.StartsWith("player.")), "player.streak3");

// Aces and ships.
b = new Battle();
Is("an ace", b.Add(Of(1, Kind.Aircraft, false, me: true, ace: true)), "player.ace", "first.kill");
Is("a ship", b.Add(Of(2, Kind.Ship, false, me: true)), "player.ship", "player.streak3", "enemy.streak3", "enemy.ship");
Is("somebody else's ship", b.Add(Of(3, Kind.Ship, false)), "ship.sunk");
Is("our ship", b.Add(Of(4, Kind.Ship, true)), "ship.lost");
Is("a building", b.Add(Of(5, Kind.Building, false)));

// Which way it goes: only with enough losses, never twice in a row, and the way back is noticed.
b = new Battle();
var even = Enumerable.Range(0, 40).SelectMany(i => b.Add(Of(i * 5, Kind.Vehicle, i % 2 == 0))).ToList();
Is("an even battle", even.Where(e => e.StartsWith("turn.")));
b = new Battle();
var turns = new List<string>();
for (int i = 0; i < 20; i++) turns.AddRange(b.Add(Of(i * 5, Kind.Vehicle, true)).Where(e => e.Contains("turn.") || e.Contains("ing")));
Is("a losing battle", turns, "turn.lose", "enemy.winning");
turns.Clear();
for (int i = 0; i < 60; i++) turns.AddRange(b.Add(Of(100 + i * 5, Kind.Vehicle, false)).Where(e => e.Contains("turn.") || e.Contains("ing")));
Is("turned around", turns, "turn.back", "turn.win", "enemy.losing");
b = new Battle();
turns = Enumerable.Range(0, 7).SelectMany(i => b.Add(Of(i, Kind.Vehicle, true))).ToList();
Is("too few losses", turns);
b = new Battle();
b.Add(Of(0, Kind.Ship, true, 1000000f));
turns = Enumerable.Range(1, 20).SelectMany(i => b.Add(Of(i, Kind.Vehicle, false, 100f))).Where(e => e.StartsWith("turn.")).ToList();
Is("a big ship still counts for more than twenty trucks", turns, "turn.lose");

// The general pack and the code must agree: every event that is raised has lines for everybody who may speak about it.
string folder = AppContext.BaseDirectory;
while (!Directory.Exists(Path.Combine(folder, "packs"))) folder = Path.GetDirectoryName(folder) ?? throw new Exception("Run this from the repository");
Script general = Script.Parse(File.ReadAllText(Path.Combine(folder, "packs", "general", "script.json")));
var spoken = general.Triggers.Select(t => t.On + " " + t.When.Kind).ToHashSet();
var expected = new HashSet<string>();
var kinds = new Dictionary<char, string> { ['p'] = "aircraft", ['g'] = "vehicle", ['s'] = "ship", ['c'] = "command" };
foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(folder, "General", "Tell.cs")), "\\{ \"([a-z0-9.]+)\", \"([pgsc]+)\" \\}"))
    foreach (char who in m.Groups[2].Value) expected.Add(m.Groups[1].Value + " " + kinds[who]);
var raised = Directory.GetFiles(Path.Combine(folder, "General"), "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"([a-z]+\\.[a-z0-9.]+|quiet|win|lose)\"").Select(m => m.Groups[1].Value)).ToHashSet();
foreach (string name in raised.Where(r => r.StartsWith("enemy.") && r != "enemy.")) expected.Add(name + " aircraft");
expected.UnionWith(new[] { "enemy.streak3 aircraft", "enemy.streak6 aircraft", "enemy.streak10 aircraft" }); // made from the player's
foreach (string kind in kinds.Values.Where(k => k != "command")) expected.Add("player.saved " + kind);
Is("events without lines", expected.Except(spoken).OrderBy(x => x));
Is("drone reports the commander needn't hear", new[] { "ready", "attack", "fuel" }.Where(w => RtsWords.Drones(w) != null));
Is("lines without an event", spoken.Except(expected).OrderBy(x => x));
Is("events nobody raises", general.Triggers.Select(t => t.On).Distinct().Except(raised).Where(n => !n.StartsWith("enemy.streak")));

// Nobody is just "a pilot": whoever shares a role goes by their own name, so two of them never talk without being two units.
Is("small talk needs two roles", general.Triggers.Where(t => t.On.StartsWith("quiet")).SelectMany(t => t.Play)
    .Where(e => e.Length > 1 && e.Select(id => general.Lines[id].By).Distinct().Count() < 2).Select(e => e[0]));

// The RTS pack: everything Theater Command reports leads to lines, and no line waits for something nobody reports.
Script rts = Script.Parse(File.ReadAllText(Path.Combine(folder, "packs", "rts", "script.json")));
string[] words = { "order.move", "order.attack", "order.capture", "order.hold", "order.retreat", "order.guard", "order.patrol", "order.shell",
    "order.done", "order.drones.send", "order.drones.keep", "order.drones.recall", "order.failed", "build.started", "build.finished", "build.lost", "unit.ready", "money.short", "research.done", "base.attacked" };
Is("orders nobody hears", words.Where(w => RtsWords.Answer(w) == null && RtsWords.Report(w, true) == null));
Is("reports about the enemy", words.Where(w => RtsWords.Report(w, false) != null), "research.done");
var told = words.SelectMany(w => new[] { RtsWords.Answer(w), RtsWords.Report(w, true), RtsWords.Report(w, false) })
    .Concat(raised.Concat(expected.Select(e => e.Split(' ')[0])).Select(RtsWords.Taunt)).Append(RtsWords.Start).Concat(new[] { "away", "lost", "aboard", "last" }.Select(RtsWords.Drones))
    .Concat(new[] { 1, 0, -1 }.Select(RtsWords.Standing)).Concat(new[] { true, false }.Select(ours => RtsWords.Report("research.done", ours, "SuperweaponProgramme"))).Where(e => e != null).ToHashSet();
var answered = rts.Triggers.Select(t => t.On).ToHashSet();
Is("RTS events without lines", told.Except(answered));
Is("enemy research that isn't worth a word", new[] { "NightShifts", "PeerReview", "SpacedArmour" }.Where(r => RtsWords.Report("research.done", false, r) != null));
// Every subject a line names is one that the code can give it.
var named = "gun sam tank truck heli jet ship sub mine factory dock lab radar defence weapon airdef armour economy sensor builders super".Split(' ').ToHashSet();
Is("subjects nobody gives", rts.Triggers.Select(t => t.When.Text).Where(t => t != null).Distinct().Except(named));
Is("RTS lines without an event", answered.Except(told));

// Squads of soldiers: what one says as it lands, fights and loses people.
var squad = new SquadTalk();
var news = new List<string>();
void Squad(int from, int to, bool foot, bool fire, int alive)
{
    for (int second = from; second < to; second++)
        if (squad.Look(new SquadLook { OnFoot = foot, UnderFire = fire, Alive = alive }, second) is string said) news.Add(second + " " + said);
}
Squad(0, 10, true, false, 8);
Is("a squad that stands around", news);
Squad(10, 20, false, false, 8);
Squad(20, 40, true, false, 8);
Is("a squad flown in", news, "24 squad.landed");
news.Clear();
Squad(40, 45, true, true, 8);
Squad(45, 46, true, true, 7);
Squad(46, 50, true, false, 7);
Squad(50, 55, true, true, 7); // the same fight goes on
Squad(55, 90, true, false, 7);
Is("a fight", news, "40 squad.contact", "45 squad.hurt", "74 squad.clear");
news.Clear();
Squad(90, 91, true, true, 3);
Squad(91, 92, true, true, 3);
Squad(92, 93, true, true, 2);
Squad(93, 94, true, true, 0);
Is("a squad nearly gone, and then gone", news, "90 squad.contact", "92 squad.few");
squad = new SquadTalk();
news.Clear();
Squad(0, 5, false, false, 8);
Squad(5, 6, true, true, 8);
Squad(6, 12, true, false, 8);
Is("shot at on landing", news, "5 squad.contact");

Script soldiers = Script.Parse(File.ReadAllText(Path.Combine(folder, "packs", "squads", "script.json")));
var heard = soldiers.Triggers.Select(t => t.On).ToHashSet();
var says = new HashSet<string>(new[] { SquadWords.Contact, SquadWords.Hurt, SquadWords.Few, SquadWords.Clear, SquadWords.Landed, SquadWords.Taken, SquadWords.Lost });
says.UnionWith(words.Select(w => SquadWords.Instead(RtsWords.Answer(w) ?? RtsWords.Report(w, true) ?? "")).Where(w => w != null));
Is("squad events without lines", says.Except(heard));
Is("squad lines without an event", heard.Except(says));
var called = "mortar aa at recon infantry tank truck gun sam heli jet ship sub".Split(' ');
Is("subjects no squad gives", soldiers.Triggers.Select(t => t.When.Text).Where(t => t != null).Distinct().Except(called));
Is("the kinds of squad", new[] { "LEO_INF_MANPADS", "LEO_INF_STANDARD_SQUAD", "MBT1" }.Select(k => SquadWords.Kind(k) ?? "none"), "aa", "none", "none");

Console.WriteLine(failed == 0 ? "fine" : failed + " wrong");
return failed == 0 ? 0 : 1;
