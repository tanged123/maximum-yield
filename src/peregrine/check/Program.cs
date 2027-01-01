using System;
using System.IO;
using System.Linq;
using System.Text;
using MaximumYield.Shared;
using Peregrine;

// Checks the parts of the plugin that need neither Unity nor the game. With shapes.bin, wings.bin, the folder liveries and icon.bin as arguments, also checks those files.
int failed = 0;
void Check(bool ok, string what)
{
    if (!ok) failed++;
    Console.WriteLine((ok ? "ok    " : "FAILED ") + what);
}

bool Refuses(byte[] file)
{
    try { _ = new Shapes(file); }
    catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException) { return true; }
    return false;
}

// ---- shapes.bin: a file with one of everything, as model/export.py writes it
byte[] ShapesFile(string mark = "PG01", ushort corner = 2, int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Numbers(int count, float first) { for (int i = 0; i < count; i++) writer.Write(first + i); }
        writer.Write(Encoding.ASCII.GetBytes(mark));
        writer.Write(1);
        writer.Write("door_R0");
        writer.Write((byte)1);
        writer.Write(3);
        writer.Write(3);
        Numbers(24, 5f);
        foreach (ushort c in new ushort[] { 0, 1, corner }) writer.Write(c);
        for (int kind = 0; kind < 2; kind++)
        {
            writer.Write(1);
            for (int stage = 0; stage < Shapes.Stages; stage++) Numbers(8, 100 * kind + 10 * stage);
        }
        foreach (float v in new[] { 0f, 0, 0, -1, -2, -3, 1, 2, 3 }) writer.Write(v);
        foreach (int v in new[] { 1, 1, 1, 8, 4 }) writer.Write(v);
        writer.Write(2.5f);
        writer.Write(3);
        for (int axis = 0; axis < 3; axis++)
        {
            writer.Write(axis);
            writer.Write(0f);
            foreach (int v in new[] { 0, axis * 2, 2, 2 }) writer.Write(v);
        }
        writer.Write(1);
        Numbers(6, 1f);
        writer.Write(2);
        Numbers(6, 7f);
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

var small = new Shapes(ShapesFile());
Check(small.Pieces.Length == 1 && small.Pieces[0].Part == "door_R0" && small.Pieces[0].Sheet == Shapes.Sheet.Glow && small.Pieces[0].Corners[23] == 28f, "a piece is read");
Check(small.Flaps[2][0] == 20f && small.FlapEdges[1][7] == 117f, "the flaps' stages are read");
Check(small.Flame.Most == 2.5f && small.Flame.Sheets[2].Row == 4 && small.Doors[0][5] == 6f && small.Cells[1][2] == 12f, "flame, doors and cells are read");
Check(Refuses(ShapesFile("PG00")), "a file of another version is refused");
Check(Refuses(ShapesFile(corner: 3)), "a triangle with a missing corner is refused");
Check(Refuses(ShapesFile(spare: 1)), "a file that is too long is refused");
Check(Refuses(ShapesFile()[..^6]) && Refuses(ShapesFile()[..40]), "a file that is cut off is refused");

// ---- the enlarged inlets and exhausts: place and normal, before and after, as in the pictures that were agreed on
double[][] warped =
{
    new[] { 2.2, .6, -7.6, 0, 1, 0, 2.0830, .7014, -7.5946, 0, 1, 0 },
    new[] { -3, .5, -7, .6, .8, 0, -3.0383, .5754, -6.8670, .6103, .7919, -.0215 },
    new[] { 1.2, .4, -6, 0, 0, -1, .9743, .4268, -5.7367, .2474, 0, -.9689 },
    new[] { 2.4, -.5, 2, 1, 0, 0, 2.5560, -.5196, 2, 1, 0, 0 },
    new[] { -1, -.3, 1, 0, -1, 0, -.8763, -.3056, 1, 0, -1, -.0005 },
    new[] { 2, .9, -1, 0, 1, 0, 2, .9, -1, 0, 1, 0 },
    new[] { 3.1, .3, -7.3, .6, 0, -.8, 3.1746, .3234, -7.2532, .6059, 0, -.7956 }
};
Check(warped.All(row =>
{
    double x = row[0], y = row[1], z = row[2], nx = row[3], ny = row[4], nz = row[5];
    Warp.Turn(x, y, z, ref nx, ref ny, ref nz);
    Warp.Move(ref x, ref y, ref z);
    return new[] { x, y, z, nx, ny, nz }.Zip(row.Skip(6), (a, b) => Math.Abs(a - b)).Max() < 2e-4;
}), "inlets and exhausts grow as agreed");
bool still = true;
for (double x = -10; x <= 10; x += .37)
for (double y = -1.5; y <= 1.5; y += .29)
for (double z = -10; z <= 9; z += .41)
{
    if (Warp.Near(x, z)) continue;
    double a = x, b = y, c = z;
    Warp.Move(ref a, ref b, ref c);
    still &= Math.Abs(a - x) + Math.Abs(b - y) + Math.Abs(c - z) < .012;
}
Check(still, "nothing moves elsewhere");

// ---- the scramjets, flown at full throttle at 12 km from 1,900 km/h, for ten minutes and then with less throttle
const float step = .02f;
const float Minutes = 10f * 60f;
var scram = new ScramRules();
float speed = 1900f / 3.6f, time = 0f, most = 0f, fast = 0f, slowed = 0f, lit = 0f;
bool goesOut = false, grows = true;
for (; time < Minutes + 60f && slowed == 0f; time += step)
{
    bool full = time < Minutes;
    float blaze = scram.Blaze(speed);
    scram.Step(step, full ? 1f : .8f, speed, 12000f, true);
    speed += (scram.WantedPush(speed) ?? 0f) * step;
    most = Math.Max(most, speed);
    if (lit == 0f && scram.Flame >= 1f) lit = time;
    if (full && lit > 0f) grows &= scram.Blaze(speed) >= blaze - 1e-6f;
    if (fast == 0f && speed > 2900f / 3.6f) fast = time;
    if (full) goesOut |= !scram.Burning;
    else if (speed <= ScramRules.NormalSpeed + 5f) slowed = time - Minutes;
}
Check(!goesOut, "they burn for as long as they are fed");
Check(most > 2950f / 3.6f && most <= 3001f / 3.6f, $"they reach {most * 3.6f:0} km/h, 2,900 after {fast:0} s");
Check(slowed is > 0f and < 25f, $"back at 2,400 km/h {slowed:0} s after they go out");
Check(grows && Try(1f, 1800f, 12000f).Blaze(500f) is > .7f and < .8f && Try(1f, 3000f, 12000f).Blaze(ScramRules.BurstSpeed) == 1f, "the flame grows with the speed");

ScramRules Try(float throttle, float kmh, float height, bool able = true, float seconds = 5f)
{
    var rules = new ScramRules();
    for (float t = 0f; t < seconds; t += step) rules.Step(step, throttle, kmh / 3.6f, height, able);
    return rules;
}
Check(!Try(.9f, 2300f, 12000f).Burning && !Try(1f, 1700f, 12000f).Burning && !Try(1f, 2300f, 7000f).Burning && !Try(1f, 2300f, 12000f, false).Burning,
    "they need full throttle, speed, height, and engines that run");
ScramRules cut = Try(1f, 2300f, 12000f);
Check(cut.Burning && cut.Flaps == 1f && cut.Flame == 1f, "after 5 s flaps are closed and the flame is lit");
cut.Step(step, .97f, 1750f / 3.6f, 7700f, true);
Check(cut.Burning, "a little less of each doesn't put them out");
for (float t = 0f; t < 6f; t += step) cut.Step(step, .8f, 640f, 12000f, true);
Check(!cut.Burning && cut.Flaps == 0f && cut.Flame == 0f && cut.Glow > 0f, "less throttle ends them, the flaps open and the tiles still glow");
cut.Step(step, 1f, 640f, 12000f, true);
Check(cut.Burning, "and they light again at once");
var dive = new ScramRules();
dive.Step(step, .5f, 900f, 12000f, true);
Check(dive.WantedPush(900f) == null, "a fast dive without scramjets is left alone");

// ---- lit for a camera
var shown = new ScramRules();
shown.Show(3f);
bool stayed = true;
for (float t = 0f; t < 2.9f; t += step)
{
    shown.Step(step, .5f, 230f, 3000f, true);
    stayed &= shown.Burning;
}
Check(stayed && shown.Blaze(230f) == 1f && shown.WantedPush(250f) > 0f, "for a camera they burn in full at any speed, height and throttle, and push");
for (float t = 0f; t < 1f; t += step) shown.Step(step, .5f, 300f, 3000f, true);
Check(!shown.Burning && !shown.Slowing && shown.WantedPush(300f) == null, "then they go out and leave no brake behind");
var broken = new ScramRules();
broken.Show(3f);
broken.Step(step, 1f, 230f, 3000f, false);
Check(!broken.Burning, "without engines or fuel a camera gets nothing");

// ---- the sweeping wings
float SweptAt(float kmh, bool burst = false)
{
    var rules = new WingRules();
    for (float t = 0f; t < 4f; t += step) rules.Step(step, kmh / 3.6f, burst);
    return rules.Swept;
}
Check(SweptAt(0f) == 0f && SweptAt(WingRules.SpreadSpeed) == 0f && SweptAt(WingRules.SweptSpeed) > .999f && SweptAt(3600f) == 1f, "the wings are spread when slow and swept when fast");
bool further = true;
for (float kmh = 1050f; kmh <= WingRules.SweptSpeed; kmh += 50f) further &= SweptAt(kmh) > SweptAt(kmh - 50f);
Check(further && SweptAt(1400f) is > .4f and < .6f, "in between, more speed means more sweep");
Check(SweptAt(800f, true) == 1f, "the scramjets sweep them at any speed");

var wingRules = new WingRules();
float sweptBefore = 0f, jump = 0f, sweptAfter = 0f;
for (float t = 0f; t < 6f; t += step)
{
    wingRules.Step(step, 200f, t < 3f);
    if (sweptAfter == 0f && wingRules.Swept >= 1f) sweptAfter = t;
    jump = Math.Max(jump, Math.Abs(wingRules.Swept - sweptBefore));
    sweptBefore = wingRules.Swept;
}
Check(Math.Abs(sweptAfter - WingRules.SweepTime) < .1f && wingRules.Swept == 0f && jump < .02f, $"a sudden change takes {sweptAfter:0.0} s, without a jump");
Check(WingRules.Turn(0f) == 0f && WingRules.Turn(WingRules.FlapsUntil) == 0f && WingRules.Turn(1f) == 1f, "the wing waits for the flaps");
Check(WingRules.Held(0f) == 0f && WingRules.Held(WingRules.FlapsUntil / 2f) is > .4f and < .6f && WingRules.Held(WingRules.FlapsUntil) == 1f && WingRules.Held(1f) == 1f,
    "flaps come to rest gently, and stay there while the wing is swept");

byte[] WingsFile(string mark = "PW02", ushort bending = 1, float lastStage = 1f, int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        writer.Write(Encoding.ASCII.GetBytes(mark));
        foreach (float v in new[] { 10f, 100f }) writer.Write(v);
        writer.Write(2);
        foreach (float v in new[] { .5f, lastStage }) writer.Write(v);
        writer.Write(1);
        writer.Write("NX_Wing_Root_*");
        writer.Write((byte)1);
        writer.Write((byte)1);
        writer.Write((byte)0);
        writer.Write((sbyte)-1);
        writer.Write(3);
        writer.Write(3);
        for (int i = 0; i < 24; i++) writer.Write(i + 5f);
        foreach (ushort c in new ushort[] { 0, 1, 2 }) writer.Write(c);
        writer.Write(1);
        writer.Write(bending);
        for (int i = 0; i < 12; i++) writer.Write((short)(i - 3));
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}
bool WingsRefused(byte[] file)
{
    try { _ = new WingShapes(file); }
    catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException) { return true; }
    return false;
}
WingShapes.Piece piece = new WingShapes(WingsFile()).Pieces.Single();
Check(piece.Part == "NX_Wing_Root_*" && !piece.OfHull && piece.Turns && !piece.Lining && piece.Side == -1 && piece.Corners[23] == 28f, "a piece of the wing is read");
Check(Math.Abs(piece.Bends[0][0] + .3f) < 1e-6 && Math.Abs(piece.Bends[1][5] - .08f) < 1e-6, "and how it bends");
Check(WingsRefused(WingsFile("PW01")) && WingsRefused(WingsFile(bending: 3)) && WingsRefused(WingsFile(lastStage: .4f)) && WingsRefused(WingsFile(spare: 1))
    && WingsRefused(WingsFile()[..^3]), "broken files of the wings are refused");

// ---- micromissiles
var salvo = new SalvoRules();
Check(Enumerable.Range(0, 6).Count(i => salvo.Allow(1, i * .25f)) == 4, "four at one target");
Check(salvo.Allow(2, 1.5f), "but more at another");
Check(!salvo.Allow(1, 5.9f) && salvo.Allow(1, 6.1f), "and at the first again after a while");

// ---- the flame: the sheets add up to the light on the line of sight, from every side
Shapes.FlameData even = new Shapes.FlameData { Low = new[] { -1.5f, -.4f, -12f }, High = new[] { 1.5f, .4f, 1f }, Counts = new[] { 13, 9, 60 }, Side = 64, Frames = 4 };
even.Sheets = Enumerable.Range(0, 3).SelectMany(axis => Enumerable.Range(0, even.Counts[axis]).Select(i => new Shapes.FlameSheet
    { Axis = axis, Place = even.Low[axis] + (even.High[axis] - even.Low[axis]) * (i + .5f) / even.Counts[axis] })).ToArray();
var sheets = new FlameSheets(even);
var places = new float[sheets.Corners * 3];
var weights = new float[sheets.Corners];
sheets.Build(places, new float[sheets.Corners * 2]);
double worst = 0;
var random = new Random(3);
for (int i = 0; i < 400; i++)
{
    double angle = random.NextDouble() * 6.28, tilt = (random.NextDouble() - .5) * 3;
    double[] d = { Math.Cos(tilt) * Math.Cos(angle), Math.Sin(tilt), Math.Cos(tilt) * Math.Sin(angle) };
    sheets.Weigh(places, (float)d[0] * 4000, (float)d[1] * 4000, (float)d[2] * 4000 - 5, 1f, weights);
    // A line through the middle of the box, and how much of it is inside.
    double[] middle = { .02, .01, -5.5 };
    double from = -1e9, to = 1e9;
    for (int a = 0; a < 3; a++)
    {
        double p = (even.Low[a] - middle[a]) / d[a], q = (even.High[a] - middle[a]) / d[a];
        from = Math.Max(from, Math.Min(p, q));
        to = Math.Min(to, Math.Max(p, q));
    }
    double seen = 0;
    for (int s = 0; s < even.Sheets.Length; s++)
    {
        double t = (even.Sheets[s].Place - middle[even.Sheets[s].Axis]) / d[even.Sheets[s].Axis];
        if (t > from && t < to) seen += weights[s * 4];
    }
    worst = Math.Max(worst, Math.Abs(seen / (to - from) - 1));
}
Check(worst < .2, $"the flame is as bright from every side, within {worst:P0}");

if (args.Length > 0)
{
    var shapes = new Shapes(NativeBytes.Unpack(args[0]).ToArray());
    string[] ours = { "dome", "NX_Canopy_Frame", "bay_R", "bay_L", "cap_R", "cap_L", "missile_R", "missile_L", "door_R0", "door_L7" };
    Check(ours.All(name => shapes.Pieces.Any(piece => piece.Part == name)), "all own parts are there");
    Check(shapes.Doors.Length == 8 && shapes.Cells.Length == 16, "8 doors and 16 cells on each side");
    Check(shapes.Pieces.All(piece => piece.Corners.All(float.IsFinite)), "all numbers are numbers");
    Check(shapes.Flaps.All(stage => stage.Length == shapes.Flaps[0].Length && stage.Length % 24 == 0), "the flaps are made of whole triangles");
    Check(shapes.Flame.Sheets.Length == shapes.Flame.Counts.Sum(), "the flame has all its sheets");
}

if (args.Length > 1)
{
    var wings = new WingShapes(NativeBytes.Unpack(args[1]).ToArray());
    Check(wings.Pieces.Where(piece => piece.Part.Contains("Slat") || piece.Part.Contains("Tiperon")).All(piece => piece.Turns), "slats and tips belong to the wing");
    Check(new[] { "NX_Elevon_Inner_", "NX_Elevon_OuterUpper_", "NX_Elevon_OuterLower_", "NX_Slat_Inner_", "NX_Slat_Mid_", "NX_Slat_Outer_", "FOLD_Tiperon_" }
        .All(flap => wings.Pieces.Any(piece => piece.Part.StartsWith(flap) && !piece.OfHull)), "each flap and slat has its own stretch of the dark edge");
    Check(wings.Pieces.All(piece => piece.Corners.All(float.IsFinite)), "all numbers of the wings are numbers");
    Check(wings.Pieces.Count(piece => piece.Side == 1) == wings.Pieces.Count(piece => piece.Side == -1), "both wings have the same pieces");
}

if (args.Length > 2)
{
    // A picture with all its smaller copies, in blocks of 16 bytes for 4 by 4 pixels, behind its own few bytes of size.
    static int Blocks(int size) => size == 0 ? 0 : Math.Max(1, size / 4) * Math.Max(1, size / 4) * 16 + Blocks(size / 2);
    string[] hulls = Directory.GetFiles(args[2], "*_hull.bin");
    Check(hulls.Length == 4, "there are four liveries besides the standard one");
    Check(hulls.All(file => NativeBytes.Unpack(file).Length - Blocks(4096) is >= 0 and < 64), "each has a whole picture for the hull");
    Check(hulls.All(file => NativeBytes.Unpack(file.Replace("_hull", "_parts")).Length - Blocks(2048) is >= 0 and < 64), "each has a whole picture for our shapes");
}

if (args.Length > 3)
{
    ILookup<string, System.Numerics.Vector2[]> regions = Regions.Read(NativeBytes.Unpack(args[3]).ToArray());
    string[] sides = { "Elevon_Inner", "Elevon_Outer", "Engine", "Engine_Aft", "Intake", "Slat_Inner", "Slat_Mid", "Slat_Outer", "Tiperon", "Wing_LERX", "Wing_Mid", "Wing_Outer", "Wing_Root" };
    string[] wanted = sides.SelectMany(name => new[] { $"NX_{name}_L", $"NX_{name}_R" }).Concat(new[] { "$", "NX_Fuselage_Cockpit", "NX_Fuselage_Nose", "NX_Fuselage_Tail" }).ToArray();
    Check(regions.Select(region => region.Key).OrderBy(name => name).SequenceEqual(wanted.OrderBy(name => name)), "every region of the Huntsman's damage display has a shape");
    Check(regions.All(region => region.All(corners => corners.All(at => Math.Abs(at.X) < 135 && Math.Abs(at.Y) < 135))), "the whole aircraft fits the damage display");
    Check(sides.All(name => regions[$"NX_{name}_L"].All(corners => corners.All(at => at.X < 2)) && regions[$"NX_{name}_R"].All(corners => corners.All(at => at.X > -2))), "left is left and right is right");
}

Console.WriteLine(failed == 0 ? "All good." : $"{failed} failed.");
return failed == 0 ? 0 : 1;
