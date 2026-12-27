using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using BlackWidow;
using MaximumYield.Shared;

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
byte[] ModelFile(string mark = "BW23", int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Numbers(int count, float first) { for (int i = 0; i < count; i++) writer.Write(first + i); }
        writer.Write(Encoding.ASCII.GetBytes(mark));
        writer.Write(1);
        writer.Write("nose");
        writer.Write("door");
        writer.Write((byte)1);
        for (int level = 0; level < Model.Levels; level++)
        {
            writer.Write(3);
            writer.Write(3);
            Numbers(3 * Model.Shape.Numbers, level * 100f);
            foreach (ushort corner in new ushort[] { 0, 2, 1 }) writer.Write(corner);
        }
        writer.Write(1);
        writer.Write("door");
        Numbers(6, 1f);
        writer.Write(1);
        writer.Write("tail");
        writer.Write(4);
        writer.Write(3);
        Numbers(12, 0f);
        foreach (ushort corner in new ushort[] { 0, 1, 3 }) writer.Write(corner);
        writer.Write(1);
        writer.Write(3);
        writer.Write(2);
        writer.Write("strut");
        Numbers(3 * 7, 10f);
        Numbers(2 * 7, 50f);
        for (int wheel = 0; wheel < 3; wheel++) Numbers(3 + 2, wheel * 10f);
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

Model made = Model.Read(ModelFile());
Model.Piece piece = made.Pieces.Single();
Check(piece.Part == "nose" && piece.Holder == "door" && piece.Sheet == "canopy", "model: a piece's part, holder and sheet");
Check(piece.Shapes[2].Count == 3 && piece.Shapes[2].Corners[12] == 212f && piece.Shapes[1].Triangles.SequenceEqual(new ushort[] { 0, 2, 1 }), "model: every level's numbers land in their place");
Check(made.Hinges["door"].At[2] == 3f && made.Hinges["door"].Line[0] == 4f, "model: a hinge's point and direction");
Check(made.Solids.Single().Points.Length == 12 && made.Solids.Single().Triangles[2] == 3, "model: a solid shape");
Check(made.Gear["strut"].Fold.Length == 21 && made.Gear["strut"].Press[0] == 50f && made.Wheels[2].Middle[0] == 20f && made.Wheels[2].Rise[1] == 24f, "model: the landing gear's movements and wheels");
Check(Refuses(() => Model.Read(ModelFile(spare: 4))), "model: a file that is too long is refused");
Check(Refuses(() => Model.Read(ModelFile("F15S"))), "model: another plugin's file is refused");

// A square from 10 to 30, once clockwise and once not, in a picture wider than high.
var picture = new Silhouette(48, 40);
picture.Fill(new Vector2(10, 10), new Vector2(30, 10), new Vector2(30, 30));
picture.Fill(new Vector2(10, 10), new Vector2(10, 30), new Vector2(30, 30));
byte[] outline = picture.Pixels(1f, 2f, 0.2f), solid = picture.Pixels(1f, 0f, 1f);
int Alpha(byte[] pixels, int x, int y) => pixels[(y * picture.Width + x) * 4 + 3];
Check(Alpha(outline, 20, 20) == 51 && Alpha(outline, 10, 20) == 255 && Alpha(outline, 13, 20) == 51 && Alpha(outline, 9, 20) == 0, "silhouette: a bright edge two pixels wide round a dim inside");
Check(Enumerable.Range(0, picture.Width * picture.Height).Count(i => solid[i * 4 + 3] == 255) == 400, "silhouette: the area is filled exactly, whichever way round");

string folder = Directory.CreateTempSubdirectory("widow-check").FullName, packed = Path.Combine(folder, "nose.bin");
using (var gzip = new GZipStream(File.Create(packed), CompressionLevel.Fastest)) gzip.Write(ModelFile());
PackedFile.Prepare(folder);
Check(PackedFile.Take(packed).SequenceEqual(ModelFile()), "files: one unpacked in advance is the same");
Check(PackedFile.Take(packed).SequenceEqual(ModelFile()), "files: taking it a second time reads it again");
Directory.Delete(folder, true);

if (args.Length > 0)
{
    // The real file, which is not in the repository.
    Model model = Model.Read(PackedFile.Take(args[0]));
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Triangles.All(corner => corner < shape.Count))), "real model: every triangle has its corners");
    Check(model.Pieces.All(p => p.Shapes.All(shape => shape.Corners.All(float.IsFinite))), "real model: every number is one");
    Check(model.Solids.All(s => s.Triangles.All(corner => corner < s.Points.Length / 3)), "real model: so do the solid shapes");
    foreach (int level in Enumerable.Range(0, Model.Levels)) Console.WriteLine($"      level {level}: {model.Pieces.Sum(p => p.Shapes[level].Triangles.Length) / 3} triangles");
}
Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
return failed == 0 ? 0 : 1;
