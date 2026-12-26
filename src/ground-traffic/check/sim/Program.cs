// Checks the rules one by one, then runs traffic on airfields and counts what gets away, what jams and what touches.
//   dotnet run --project src/ground-traffic/check/sim                      two made-up airfields, fails on a jam
//   dotnet run --project src/ground-traffic/check/sim -- <airfields.json>  the ones in the file as well
//   ... --game                                                             also with the game's own rules, to compare
using System;
using System.Collections.Generic;
using System.Linq;
using GroundTraffic;
using GroundTraffic.Simulation;

bool compare = args.Contains("--game"), verbose = args.Contains("--trace");
string only = args.FirstOrDefault(a => a.StartsWith("--only="))?[7..];
var fields = new List<Airfield> { Airfield.BothSides(), Airfield.Crossing() };
foreach (string file in args.Where(a => a.EndsWith(".json"))) fields.AddRange(Airfield.Read(file));
if (only != null) fields.RemoveAll(f => !f.Name.Contains(only));
int trace = int.Parse(args.FirstOrDefault(a => a.StartsWith("--seed="))?[7..] ?? "1");
bool failed = !Rules.Check();
var totals = new Dictionary<string, (int Off, int Jams, int Left, int Touches)>();
foreach (Airfield field in fields)
{
    if (field.Hangars.Count == 0) { Console.WriteLine($"{field.Name}: no hangar on its taxiways, skipped"); continue; }
    foreach (string rules in compare ? new[] { "game", "ours, no limit", "ours" } : new[] { "ours" })
    {
        var sum = new Result();
        var runs = Enumerable.Range(1, 4).AsParallel().Select(seed => new Simulation(field, rules == "game", rules == "ours", seed) { Trace = verbose && seed == trace }.Run()).ToList();
        foreach (Result run in runs) sum.Add(run);
        Console.WriteLine($"{field.Name,-32} {rules,-15} {sum}");
        (int off, int jams, int left, int touches) = totals.GetValueOrDefault(rules);
        totals[rules] = (off + sum.Departed, jams + sum.Jams, left + sum.Left, touches + sum.Touches);
        if (rules == "ours" && (sum.Jams > 0 || sum.Departed == 0)) failed = true;
    }
}
foreach (var (rules, t) in totals) Console.WriteLine($"TOTAL {rules}: {t.Off} took off, {t.Jams} jams, {t.Left} sent away, {t.Touches} touches");
Console.WriteLine(failed ? "FAILED" : "OK");
return failed ? 1 : 0;
