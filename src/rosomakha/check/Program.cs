using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Rosomakha;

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

// A model with one of everything, as model/export.py writes it.
byte[] ModelFile(string mark = "KR37", int spare = 0)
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

// Where the joints point the push of the right nozzle: turned about the slanted line of the second joint, then about the engine's length.
(double X, double Y, double Z) Push(float down)
{
    (float first, float second) = NozzleRules.Joints(down);
    double a = -second * Math.PI / 180, b = first * Math.PI / 180;
    // Straight ahead, swung by the second joint, is off by x to the side and y upwards.
    double z = (1 + Math.Cos(a)) / 2, x = (1 - Math.Cos(a)) / 2, y = Math.Sin(a) * Math.Sqrt(.5);
    return (x * Math.Cos(b) - y * Math.Sin(b), x * Math.Sin(b) + y * Math.Cos(b), z);
}
Check(NozzleRules.Joints(0f) == (0f, 0f), "nozzles: straight joints in level flight");
Check(Enumerable.Range(0, 91).All(down => Math.Abs(Push(down).X) < 1e-3 && Math.Abs(Push(down).Y - Math.Sin(down * Math.PI / 180)) < 1e-3 && Math.Abs(Push(down).Z - Math.Cos(down * Math.PI / 180)) < 1e-3), "nozzles: at every angle the push stays in line with the engine");
Check(NozzleRules.Joints(120f) == NozzleRules.Joints(90f) && NozzleRules.Joints(-5f) == (0f, 0f), "nozzles: never past straight down or up");

Check(SurfaceRules.Pitch(0f) == (0f, 0f) && SurfaceRules.Rudder(0f, 0f, true) == 0f, "surfaces: at rest when the FS-20's are");
Check(SurfaceRules.Pitch(10f).Tail > 0f && SurfaceRules.Pitch(10f).Canard < 0f, "surfaces: tailplanes and canards pitch together, one behind and one ahead");
Check(SurfaceRules.Rudder(5f, 0f, true) == SurfaceRules.Rudder(5f, 0f, false) && SurfaceRules.Rudder(0f, 1f, true) == -SurfaceRules.Rudder(0f, 1f, false), "surfaces: the rudders steer together and brake against each other");
Check(SurfaceRules.Limit(40f, 18f) == 18f && SurfaceRules.Limit(-40f, 18f) == -18f && SurfaceRules.Limit(5f, 18f) == 5f, "surfaces: never further than they can go");

// The whole aircraft, full of fuel, has to lift off straight up with some weapons. The FS-20 weighs 9,580 kg and holds 2,950 kg of fuel.
// The nozzles push 5.28 m behind the middle of the weight, and the fans 4.91 m ahead of it.
double holds = (SizeRules.Thrust - SizeRules.FanLoss) * (1 + 5.28 / 4.91) / 9.81, full = (9580 + 2950) * SizeRules.Weight;
Check(holds - full > 4000 && holds - full < 9000, $"size: it hovers full of fuel with {holds - full:0} kg of weapons");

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
