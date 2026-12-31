using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Nightjar;

// Checks the parts of the plugin that need neither Unity nor the game. Arguments: shapes.bin, to check that file; a folder with
// deck.bin and plates.bin; and a folder that then gets the small screens as pictures.
int failed = 0;
void Check(bool ok, string what)
{
    if (!ok) failed++;
    Console.WriteLine((ok ? "ok    " : "FAILED ") + what);
}

bool Refuses(Action action)
{
    try { action(); }
    catch (Exception ex) when (ex is InvalidDataException || ex is EndOfStreamException) { return true; }
    return false;
}

bool Near(float a, float b) => Math.Abs(a - b) < .01f;

// A model with one of everything, as model/export.py writes it.
byte[] ModelFile(string mark = "NJ72", int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Numbers(int count, float first) { for (int i = 0; i < count; i++) writer.Write(first + i); }
        writer.Write(Encoding.ASCII.GetBytes(mark));
        writer.Write(1);
        writer.Write("cockpit");
        writer.Write("light_L");
        writer.Write((byte)1);
        for (int level = 0; level < Model.Levels; level++)
        {
            writer.Write(3);
            writer.Write(3);
            Numbers(3 * Model.Shape.Numbers, level * 100f);
            foreach (ushort corner in new ushort[] { 0, 2, 1 }) writer.Write(corner);
        }
        writer.Write(1);
        writer.Write("BayF0");
        writer.Write("fuselage_F");
        writer.Write("weaponDoor_FL_hinge2");
        Numbers(7, 1f);
        writer.Write(1);
        writer.Write("tail_L");
        writer.Write(4);
        writer.Write(3);
        Numbers(12, 0f);
        foreach (ushort corner in new ushort[] { 0, 1, 3 }) writer.Write(corner);
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

Model made = Model.Read(ModelFile());
Model.Piece piece = made.Pieces.Single();
Check(piece.Part == "cockpit" && piece.Holder == "light_L" && piece.Light, "model: a piece's part and holder, and that it glows");
Check(piece.Shapes[2].Count == 3 && piece.Shapes[2].Corners[12] == 212f && piece.Shapes[1].Triangles.SequenceEqual(new ushort[] { 0, 2, 1 }), "model: every level's numbers land in their place");
Model.Mover door = made.Movers["BayF0"];
Check(door.Part == "fuselage_F" && door.Source == "weaponDoor_FL_hinge2" && door.At[2] == 3f && door.Line[0] == 4f && door.Angle == 7f, "model: a door's line, angle and the one it follows");
Check(made.Solids.Single().Points.Length == 12 && made.Solids.Single().Triangles[2] == 3, "model: a solid shape");
Check(Refuses(() => Model.Read(ModelFile(spare: 4))), "model: a file that is too long is refused");
Check(Refuses(() => Model.Read(ModelFile("BW23"))), "model: another plugin's file is refused");

var push = new (float, float)[] { (0f, 1f), (100f, 3f) };
Check(Near(SpeedRules.At(push, -50f), 1f) && Near(SpeedRules.At(push, 50f), 2f) && Near(SpeedRules.At(push, 400f), 3f), "speed: between the given heights in a straight line, level beyond them");
SpeedRules Flown(float throttle, float speed, float height, float seconds, SpeedRules before = null, bool able = true)
{
    before ??= new SpeedRules();
    for (float time = 0f; time < seconds; time += .02f) before.Step(.02f, throttle, speed / 3.6f, height, able);
    return before;
}

Check(Flown(1f, 1900f, 12000f, 3f).Flame > .99f && Flown(1f, 1900f, 12000f, 3f).Thrust(12000f) > Flown(1f, 1500f, 12000f, 3f).Thrust(12000f), "scramjets: full throttle above 11 km and 1,800 km/h lights them, and they push harder");
Check(Flown(1f, 1900f, 9000f, 3f).Flame == 0f && Flown(1f, 1700f, 12000f, 3f).Flame == 0f && Flown(.9f, 1900f, 12000f, 3f).Flame == 0f, "scramjets: not lower, slower or with less throttle");
Check(Flown(.6f, 5000f, 25000f, 1200f, Flown(1f, 1900f, 12000f, 3f)).Flame > .99f, "scramjets: once lit they burn on, also with less throttle and for as long as there is fuel");
Check(Flown(.2f, 5000f, 25000f, 3f, Flown(1f, 1900f, 12000f, 3f)).Flame == 0f && Flown(1f, 5000f, 25000f, 3f, Flown(1f, 1900f, 12000f, 3f), false).Flame == 0f, "scramjets: closing the throttle, or a dead engine or empty tank, puts them out");
Check(Near(new SpeedRules().EngineSpeed, SpeedRules.TurbineSpeed) && Near(Flown(1f, 1900f, 12000f, 3f).EngineSpeed, SpeedRules.ScramSpeed), "speed: the engines work up to a higher speed with the scramjets lit");
Check(Near(Flown(1f, 1900f, 12000f, 3f).Show(SpeedRules.LightSpeed), .7f) && Near(Flown(1f, 1900f, 12000f, 3f).Show(2000f), 1f) && new SpeedRules().Show(2000f) == 0f, "scramjets: the flame grows with speed, and there is none unlit");
Check(Near(SpeedRules.Heat(0f), 1f) && Near(SpeedRules.Heat(SpeedRules.WarmSpeed), 1f) && Near(SpeedRules.Heat(SpeedRules.HotSpeed), 4f) && Near(SpeedRules.Heat(3000f), 4f), "heat: none when slow, four times as bright at most");

Check(SpeedRules.Wings(400f, 30000f) == 1f && SpeedRules.Wings(1200f, 12000f) == 1f && Near(SpeedRules.Wings(1200f, 30000f), 3.5f), "lift: the shock wave carries it only high up and fast");

Model.Shape fire = FireShape.Make();
bool inside = true, backwards = true;
for (int i = 0; i < fire.Count; i++)
{
    float x = fire.Corners[i * 12], y = fire.Corners[i * 12 + 1];
    (float roof, float floor) = FireShape.At(fire.Corners[i * 12 + 2]);
    inside &= Math.Abs(x) < FireShape.HalfWidth && y < roof && y > floor;
}
for (int i = 0; i < fire.Triangles.Length; i += 3)
{
    int a = fire.Triangles[i] * 12, b = fire.Triangles[i + 1] * 12, c = fire.Triangles[i + 2] * 12;
    float[] f = fire.Corners;
    backwards &= (f[b] - f[a]) * (f[c + 1] - f[a + 1]) - (f[b + 1] - f[a + 1]) * (f[c] - f[a]) < 0f;
}
Check(inside && backwards, "fire: every layer stays inside the exhaust and is seen from behind");

Check(SurfaceRules.Flaps(0f, 0f, 0f, 0f, 0f) == (0f, 0f) && SurfaceRules.Fins(0f, 0f) == 0f, "surfaces: at rest when the KR-67's are");
(float inner, float outer) = SurfaceRules.Flaps(0f, 0f, 0f, 10f, 10f);
Check(inner > 0f && outer > 0f && SurfaceRules.Fins(10f, 10f) == 0f, "surfaces: both tails together raise all flaps and leave the fins alone");
(inner, outer) = SurfaceRules.Flaps(0f, 0f, 0f, 10f, -10f);
Check(inner == 0f && outer == 0f && SurfaceRules.Fins(10f, -10f) == -SurfaceRules.Fins(-10f, 10f) && SurfaceRules.Fins(-10f, 10f) != 0f, "surfaces: tails against each other turn only the fins");
(inner, outer) = SurfaceRules.Flaps(0f, 0f, 30f, 0f, 0f);
Check(inner > 0f && Near(inner, -outer), "surfaces: the airbrake opens the flaps against each other");
Check(SurfaceRules.Limit(40f, 18f) == 18f && SurfaceRules.Limit(-40f, 18f) == -18f && SurfaceRules.Limit(5f, 18f) == 5f, "surfaces: never further than they can go");

// The flight deck: one plain and one covered material, and a needle.
byte[] DeckFile(int material = 1, int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        writer.Write(Encoding.ASCII.GetBytes("ND72"));
        writer.Write(2);
        foreach ((string name, string picture) in new[] { ("Titanium", "metal"), ("Label ink", "") })
        {
            writer.Write(name);
            writer.Write(picture);
            for (int i = 0; i < 6; i++) writer.Write(i * .1f);
        }
        writer.Write(1);
        writer.Write("needle_vsi");
        writer.Write(material);
        writer.Write(3);
        writer.Write(3);
        for (int i = 0; i < 3 * Model.Shape.Numbers; i++) writer.Write((float)i);
        foreach (ushort corner in new ushort[] { 0, 1, 2 }) writer.Write(corner);
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

CabinData deck = CabinData.Read(new MemoryStream(DeckFile()));
Check(deck.Finishes[0].Picture == "metal" && Near(deck.Finishes[1].Colour[2], .2f) && Near(deck.Finishes[1].Glow, .5f), "flight deck: a material's picture, colour and glow");
Check(deck.Pieces.Single().Group == "needle_vsi" && deck.Pieces[0].Finish == 1 && deck.Pieces[0].Shape.Corners[35] == 35f, "flight deck: a piece's group, material and shape");
Check(Refuses(() => CabinData.Read(new MemoryStream(DeckFile(material: 2)))) && Refuses(() => CabinData.Read(new MemoryStream(DeckFile(spare: 1)))), "flight deck: broken files are refused");

// Two triangles that share an edge, one behind and one ahead of z = 5.
var strip = new Model.Shape { Corners = new float[4 * Model.Shape.Numbers], Triangles = new ushort[] { 0, 1, 2, 3, 2, 1 } };
foreach ((int corner, float z) in new[] { (0, 0f), (1, 6f), (2, 7f), (3, 8f) }) strip.Corners[corner * Model.Shape.Numbers + 2] = z;
Model.Shape front = strip.Ahead(5f);
Check(front.Count == 3 && front.Triangles.SequenceEqual(new ushort[] { 0, 1, 2 }) && front.Corners[2] == 8f && front.Corners[2 * Model.Shape.Numbers + 2] == 6f, "shape: only what lies ahead stays, with its corners");
Check(strip.Ahead(7f) == null, "shape: nothing ahead");

Check(Screens.Turn(0, new Reading()) == 0f && Screens.Turn(0, new Reading { Climb = 500f }) == -135f, "needles: the climb dial rests level and stops at its end");
Check(Screens.Turn(1, new Reading()) == 135f && Math.Abs(Screens.Turn(1, new Reading { Height = 19812f }) + 135f) < .1f, "needles: the height dial goes from the ground to 65,000 ft");
Check(Screens.Turn(2, new Reading { LeftEngine = .8f }) < Screens.Turn(2, new Reading()), "needles: running engines give more volts");

// Empty plates, and signs that are all ink: whatever is drawn must stay on the page, however wild the numbers.
byte[] Plates()
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
        foreach ((int wide, int high) in new[] { (512, 320), (512, 320), (512, 512), (408, 86) })
        {
            writer.Write((ushort)wide);
            writer.Write((ushort)high);
            writer.Write(Enumerable.Repeat((byte)(high == 86 ? 255 : 0), wide * high * 4).ToArray());
        }
    return memory.ToArray();
}

Screens.Prepare(Plates());
var usual = new Reading { Mach = 2.35f, Height = 14200f, Climb = 18f, Ground = 13950f, LeftEngine = .92f, RightEngine = .91f, Fuel = .74f, Heat = .45f };
int Inked(Screens.Page page) => page.Dots.Count(dot => dot.r + dot.g + dot.b > 0);
float[] climbing = Enumerable.Range(0, Screens.Seconds + 1).Select(i => 13000f + 20f * i).ToArray();
int level = Inked(Screens.Flight(usual, new float[] { 1f }, 1)), graph = Inked(Screens.Flight(usual, climbing, climbing.Length));
Check(level > 0 && graph > level, "screens: the flight page has its values and the graph");
int calm = Inked(Screens.Engines(usual));
Check(calm > 0 && Inked(Screens.Engines(new Reading())) < calm, "screens: the engine page's bars grow");
var wild = new Reading { Mach = 99f, Height = -1e7f, Climb = 1e6f, Ground = -5f, LeftEngine = 50f, RightEngine = -3f, Fuel = 9f, Heat = -9f, Lit = true, Feet = true };
Screens.Flight(wild, new[] { -1e6f, 1e6f, 0f }, 3);
Screens.Engines(wild);
Check(true, "screens: wild numbers draw without an error");

if (args.Length > 1)
{
    // The real flight deck and plates, and a folder for a look at them.
    byte[] Unpacked(string name)
    {
        using var unpacked = new MemoryStream();
        using (var gzip = new GZipStream(File.OpenRead(Path.Combine(args[1], name)), CompressionMode.Decompress)) gzip.CopyTo(unpacked);
        return unpacked.ToArray();
    }

    CabinData real = CabinData.Read(new MemoryStream(Unpacked("deck.bin")));
    Check(real.Pieces.All(p => p.Shape.Triangles.All(corner => corner < p.Shape.Count) && p.Shape.Corners.All(float.IsFinite)), "real flight deck: every triangle and number is sound");
    Screens.Prepare(Unpacked("plates.bin"));
    void Save(string name, Screens.Page page)
    {
        using var file = new BinaryWriter(File.Create(Path.Combine(args[2], name + ".ppm")));
        file.Write(Encoding.ASCII.GetBytes($"P6 {page.Wide} {page.High} 255\n"));
        for (int y = page.High - 1; y >= 0; y--)
            for (int x = 0; x < page.Wide; x++) { Screens.Dot dot = page.Dots[y * page.Wide + x]; file.Write(dot.r); file.Write(dot.g); file.Write(dot.b); }
    }

    if (args.Length > 2)
    {
        Save("flight", Screens.Flight(usual, climbing, climbing.Length));
        Save("engines", Screens.Engines(usual));
        var fast = new Reading { Mach = 4.71f, Height = 20100f, Climb = -127f, Ground = 19800f, LeftEngine = 1f, RightEngine = 1f, Fuel = .11f, Heat = .95f, Lit = true, Feet = true };
        Save("flight-feet", Screens.Flight(fast, climbing, climbing.Length));
        Save("engines-fast", Screens.Engines(fast));
    }
}

if (args.Length > 0)
{
    // The real file, which is not in the repository.
    using var unpacked = new MemoryStream();
    using (var gzip = new GZipStream(File.OpenRead(args[0]), CompressionMode.Decompress)) gzip.CopyTo(unpacked);
    Model model = Model.Read(unpacked.ToArray());
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Triangles.All(corner => corner < shape.Count))), "real model: every triangle has its corners");
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Corners.All(float.IsFinite))), "real model: every number is one");
    Check(model.Solids.All(s => s.Triangles.All(corner => corner < s.Points.Length / 3)), "real model: so do the solid shapes");
    Check(model.Pieces.All(p => p.Holder.Length == 0 || p.Light || model.Movers.ContainsKey(p.Holder)), "real model: whatever moves has its hinge");
    foreach (int detail in Enumerable.Range(0, Model.Levels)) Console.WriteLine($"      level {detail}: {model.Pieces.Sum(p => p.Shapes[detail].Triangles.Length) / 3} triangles");
}
Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
return failed == 0 ? 0 : 1;
