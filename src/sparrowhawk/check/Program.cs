using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Sparrowhawk;

// Checks the parts of the plugin that need neither Unity nor the game. With shapes.bin as argument, also checks that file.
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
byte[] ModelFile(string mark = "RS68", int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Numbers(int count, float first) { for (int i = 0; i < count; i++) writer.Write(first + i); }
        writer.Write(Encoding.ASCII.GetBytes(mark));
        writer.Write(1);
        writer.Write("wingtip_L");
        writer.Write("rotor_L");
        writer.Write((byte)1);
        for (int level = 0; level < Model.Levels; level++)
        {
            writer.Write(3);
            writer.Write(3);
            Numbers(3 * Model.Shape.Numbers, level * 100f);
            foreach (ushort corner in new ushort[] { 0, 2, 1 }) writer.Write(corner);
        }
        writer.Write(1);
        writer.Write("rotor_L");
        writer.Write("wingtip_L");
        writer.Write("nacelle_L");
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
Check(piece.Part == "wingtip_L" && piece.Holder == "rotor_L" && piece.Sheet == Model.Sheet.Metal, "model: a piece's part, holder and cover");
Check(piece.Shapes[2].Count == 3 && piece.Shapes[2].Corners[12] == 212f && piece.Shapes[1].Triangles.SequenceEqual(new ushort[] { 0, 2, 1 }), "model: every level's numbers land in their place");
Model.Mover rotor = made.Movers["rotor_L"];
Check(rotor.Part == "wingtip_L" && rotor.Parent == "nacelle_L" && rotor.At[2] == 3f && rotor.Line[0] == 4f && rotor.Angle == 7f, "model: a hinge's line, angle and what carries it");
Check(made.Solids.Single().Points.Length == 12 && made.Solids.Single().Triangles[2] == 3, "model: a solid shape");
Check(Refuses(() => Model.Read(ModelFile(spare: 4))), "model: a file that is too long is refused");
Check(Refuses(() => Model.Read(ModelFile("BW23"))), "model: another plugin's file is refused");

float Tilt(float jets, float height, float speed) => TiltRules.Wanted(jets, height, speed);
Check(Tilt(0f, 100f, 150f) == 0f && Tilt(90f, 100f, 0f) == 90f && Tilt(120f, 100f, 0f) == TiltRules.Most, "engines: in the air they point where the jets do, and never too far back");
Check(Tilt(0f, 0f, 0f) == 90f && Tilt(90f, 0f, 0f) == 90f, "engines: parked with the rotors on top");
Check(Enumerable.Range(0, 80).All(speed => Tilt(0f, 0f, speed) >= TiltRules.LowestNearGround), "engines: the rotors stay clear of the ground at any speed");
// The rotors' hubs are 1.3 m above the origin and 1.25 m ahead of the tilting axis, their radius is 3.64 m, and the ground is 1.72 m below the origin.
double lean = TiltRules.LowestNearGround * Math.PI / 180;
Check(1.3 + 1.254 * Math.Sin(lean) - 3.64 * Math.Cos(lean) + 1.72 > 1.5, "engines: that leaves 1.5 m under the blades");
Check(Near(TiltRules.Step(0f, 90f, 1f), TiltRules.Rate) && TiltRules.Step(89f, 90f, 1f) == 90f && Near(TiltRules.Step(90f, 0f, 1f), 90f - TiltRules.Rate), "engines: they take their time and stop where they should");

Check(SpeedRules.Thrust.Zip(SpeedRules.Thrust.Skip(1)).All(pair => pair.First.Speed < pair.Second.Speed && pair.First.Force > pair.Second.Force), "rotors: they push less the faster it flies");

Check(SurfaceRules.Flaps(0f, 0f) == (0f, 0f) && SurfaceRules.Tail(0f, 0f, true) == 0f, "surfaces: at rest when the VT-7's are");
(float inner, float outer) = SurfaceRules.Flaps(-30f, 0f);
Check(inner == -30f && outer < 0f && outer > inner, "surfaces: the flaps hang, the outer ones less");
Check(SurfaceRules.Tail(10f, 0f, true) == SurfaceRules.Tail(10f, 0f, false) && SurfaceRules.Tail(0f, 10f, true) == -SurfaceRules.Tail(0f, 10f, false) && SurfaceRules.Tail(0f, 10f, true) > 0f, "surfaces: the V-tail pitches together and yaws against each other");
Check(SurfaceRules.Limit(40f, 18f) == 18f && SurfaceRules.Limit(-40f, 18f) == -18f && SurfaceRules.Limit(5f, 18f) == 5f, "surfaces: never further than they can go");

if (args.Length > 0)
{
    // The real file, which is not in the repository.
    using var unpacked = new MemoryStream();
    using (var gzip = new GZipStream(File.OpenRead(args[0]), CompressionMode.Decompress)) gzip.CopyTo(unpacked);
    Model model = Model.Read(unpacked.ToArray());
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Triangles.All(corner => corner < shape.Count))), "real model: every triangle has its corners");
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Corners.All(float.IsFinite))), "real model: every number is one");
    Check(model.Solids.All(s => s.Triangles.All(corner => corner < s.Points.Length / 3)), "real model: so do the solid shapes");
    Check(model.Pieces.All(p => p.Holder.Length == 0 || model.Movers.ContainsKey(p.Holder)), "real model: whatever moves has its hinge");
    Check(model.Movers.Values.All(m => m.Parent.Length == 0 || model.Movers.ContainsKey(m.Parent)), "real model: whatever carries a hinge is there");
    foreach (int level in Enumerable.Range(0, Model.Levels)) Console.WriteLine($"      level {level}: {model.Pieces.Sum(p => p.Shapes[level].Triangles.Length) / 3} triangles");
}
Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
return failed == 0 ? 0 : 1;
