// Drives a simulated Courier through turns and touchdowns, with the mod's own landing gear and with the changed one, and
// holds the exhaust haze against the wing. Then it reads the new gear's model and compares its poses with the renders'.
using System;
using System.Collections.Generic;
using System.Linq;
using CourierFixes;

const float LogTonnes = 412.6f, FullTonnes = 490f; // the aircraft that broke in the game's log, and the heaviest possible
int failures = 0;

// The accident in the game's log: 123 km/h, full rudder, tail swinging at 10 to 17 degrees a second.
var stock = Taxi.Run(LogTonnes, 123f, fixedGear: false, slide: 14f);
That(stock.Broken >= 6, $"the mod's own gear breaks on one side in the logged turn ({stock.Broken} wheels at {stock.BrokeAtKmh:F0} km/h)");
foreach (float tonnes in new[] { LogTonnes, FullTonnes })
    foreach (float brake in new[] { 0f, 1f })
    {
        var held = Taxi.Run(tonnes, 123f, fixedGear: true, brake: brake, slide: 10f);
        That(held.Broken == 0 && held.MaxLean < 10f, $"{tonnes} t, brakes {brake:P0}: the changed gear holds a swing of 10 degrees a second ({held.Deepest:P0} pressed in, leaning {held.MaxLean:F0} degrees)");
    }

float deepest = 0f, hardest = 0f;
bool whole = true;
foreach (float tonnes in new[] { 232f, LogTonnes, FullTonnes })
    foreach (float brake in new[] { 0f, 0.5f, 1f })
        foreach (float kmh in new[] { 20f, 45f, 60f, 92f, 123f, 200f })
        {
            var turn = Taxi.Run(tonnes, kmh, fixedGear: true, brake: brake);
            whole &= turn.Broken == 0;
            deepest = Math.Max(deepest, turn.Deepest);
            hardest = Math.Max(hardest, turn.HardestTurn);
        }
That(whole && deepest < 0.75f, $"full rudder at any taxi speed and weight never presses it in more than {deepest:P0}");
That(hardest is > 0.2f and < 0.35f, $"the hardest turn is brisk but no skid ({hardest:F2} g)");

float before = Taxi.Run(232f, 20f, fixedGear: false).HardestTurn, after = Taxi.Run(232f, 20f, fixedGear: true).HardestTurn;
That(Math.Abs(before - after) < 0.01f, "slow turns are as tight as before");
That(Math.Abs(Taxi.Run(232f, 20f, false).StaticMain - Taxi.Run(232f, 20f, true).StaticMain) < 0.005f, "a light aircraft stands as high as before");

That(Taxi.Run(LogTonnes, 250f, true, sinkSpeed: 7f, seconds: 3f).Broken == 0, "a hard landing at 7 m/s holds");
That(Taxi.Run(LogTonnes, 250f, true, sinkSpeed: 12f, seconds: 3f).Broken >= 6, "a crash at 12 m/s still breaks the gear");

That(GearRules.Stiffness(0f, 1f) == 1f && GearRules.Stiffness(0.3f, 1f) == 1f && GearRules.Stiffness(0.5f, 0f) == 1f, "a lightly pressed or unknown strut keeps its own spring");
That(GearRules.SteeringLimit(45f, 0f, 28f) == 45f && GearRules.SteeringLimit(45f, 300f, 28f) == GearRules.LeastSteering, "the steering limit runs from the full lock to its smallest angle");

// The lowest thing above each engine's axis from its tail cone back, measured on the mod's model with the flaps up. The
// inner engines have a flap track fairing 1.2 m away; the wing itself is 1.7 to 1.9 m up.
const float LowestAbove = 1.2f;
float highest = 0f, widest = 0f;
for (float throttle = 0f; throttle <= 1f; throttle += 0.1f)
    for (float behind = 0f; behind <= HazeRules.Reach(throttle); behind += 0.25f)
    {
        highest = Math.Max(highest, HazeRules.Top(behind, throttle));
        widest = Math.Max(widest, HazeRules.HalfWidth(behind, throttle));
    }
That(highest < LowestAbove - 0.35f, $"the exhaust haze stays {LowestAbove - highest:F1} m below the wing");
That(widest < 1.8f, $"and off the engine beside it, 3.6 m away ({widest:F1} m to each side)");
That(HazeRules.Reach(0f) < 3f && HazeRules.Reach(1f) is > 6f and < 10f, $"it is {HazeRules.Reach(0f):F1} m long at idle and {HazeRules.Reach(1f):F1} m at full throttle");

var model = ModelFile.Read("gear.bin");
That(model.Problem == null, $"the gear model is whole: {model.Triangles.Count} meshes {model.Problem}");
string[] shown = GearPose.BogieParts.Concat(GearPose.DoorParts).Concat(GearPose.NoseParts).Append("Underside").Distinct().ToArray();
That(shown.All(part => model.Triangles.ContainsKey(part + ".0")), "every moving part has a mesh");
int near = GearPose.BogieParts.Sum(part => model.Triangles[part + ".0"]) * 4 + GearPose.NoseParts.Sum(part => model.Triangles[part + ".0"]);
int far = GearPose.BogieParts.Sum(part => model.Triangles.GetValueOrDefault(part + ".2")) * 4 + GearPose.NoseParts.Sum(part => model.Triangles.GetValueOrDefault(part + ".2"));
That(near < 250_000 && far < 25_000, $"legs and wheels draw {near:N0} triangles from close up and {far:N0} from far away");

var pose = new GearPose(model.Layout);
var (farthest, compared) = PoseFile.Compare(pose);
That(compared > 200 && farthest < 0.002f, $"{compared} part positions match the renders ({farthest * 1000f:F2} mm at most)");

var engine = ModelFile.Read("engine.bin");
int[] drawn = Enumerable.Range(0, 3).Select(i => (engine.Triangles["Cowl." + i] + engine.Triangles["Fan." + i]) * 8).ToArray();
That(engine.Problem == null && engine.Triangles.Count == 6, $"the engine model is whole {engine.Problem}");
That(drawn[0] < 120_000 && drawn[1] < 50_000 && drawn[2] < 20_000, $"eight engines draw {drawn[0]:N0} triangles from close up, {drawn[1]:N0} from further off and {drawn[2]:N0} from far away");
if (typeof(ModelFile).Assembly.GetManifestResourceNames().Contains("fittings.bin"))
{
    var fittings = ModelFile.Read("fittings.bin");
    That(fittings.Problem == null && fittings.Triangles.Count == 36, $"the fittings are whole {fittings.Problem}");
    That(fittings.Triangles.Where(m => m.Key.EndsWith(".0")).Sum(m => m.Key.Contains("Side") ? m.Value * 2 : m.Value) < 28_000, "and light");
}
else Console.WriteLine("skip  the fittings: data/fittings.bin isn't here");
Console.WriteLine(failures == 0 ? "All checks passed" : $"{failures} checks FAILED");
return failures == 0 ? 0 : 1;

void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}
