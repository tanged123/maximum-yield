using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Nightjar;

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

Check(Near(SpeedRules.At(SpeedRules.EngineSpeed, -50f), 430f) && Near(SpeedRules.At(SpeedRules.EngineSpeed, 4500f), 465f) && Near(SpeedRules.At(SpeedRules.EngineSpeed, 40000f), 1230f), "speed: between the given heights in a straight line, level beyond them");
Check(Enumerable.Range(0, 30).All(km => SpeedRules.At(SpeedRules.EngineSpeed, km * 1000f) <= SpeedRules.At(SpeedRules.EngineSpeed, (km + 1) * 1000f)), "speed: higher is never slower");
Check(!SpeedRules.WeaponsLocked(2850f / 3.6f) && SpeedRules.WeaponsLocked(2950f / 3.6f), "speed: weapons lock above 2,900 km/h");
Check(!SpeedRules.WeaponsLocked(1.2f * SpeedRules.At(SpeedRules.EngineSpeed, 9000f)), "speed: below 9 km it can always shoot");
Check(Near(SpeedRules.Heat(0f), 1f) && Near(SpeedRules.Heat(SpeedRules.WarmSpeed), 1f) && Near(SpeedRules.Heat(SpeedRules.HotSpeed), 4f) && Near(SpeedRules.Heat(3000f), 4f), "heat: none when slow, four times as bright at most");

Check(SurfaceRules.Flaps(0f, 0f, 0f, 0f, 0f) == (0f, 0f) && SurfaceRules.Fins(0f, 0f) == 0f, "surfaces: at rest when the KR-67's are");
(float inner, float outer) = SurfaceRules.Flaps(0f, 0f, 0f, 10f, 10f);
Check(inner > 0f && outer > 0f && SurfaceRules.Fins(10f, 10f) == 0f, "surfaces: both tails together raise all flaps and leave the fins alone");
(inner, outer) = SurfaceRules.Flaps(0f, 0f, 0f, 10f, -10f);
Check(inner == 0f && outer == 0f && SurfaceRules.Fins(10f, -10f) == -SurfaceRules.Fins(-10f, 10f) && SurfaceRules.Fins(-10f, 10f) != 0f, "surfaces: tails against each other turn only the fins");
(inner, outer) = SurfaceRules.Flaps(0f, 0f, 30f, 0f, 0f);
Check(inner > 0f && Near(inner, -outer), "surfaces: the airbrake opens the flaps against each other");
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
    Check(model.Pieces.All(p => p.Holder.Length == 0 || p.Light || model.Movers.ContainsKey(p.Holder)), "real model: whatever moves has its hinge");
    foreach (int level in Enumerable.Range(0, Model.Levels)) Console.WriteLine($"      level {level}: {model.Pieces.Sum(p => p.Shapes[level].Triangles.Length) / 3} triangles");
}
Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
return failed == 0 ? 0 : 1;
