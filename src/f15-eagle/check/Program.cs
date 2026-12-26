using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using F15Eagle;

// Checks the parts of the plugin that need neither Unity nor the game. With F15.model.gz as argument, also checks that file.
int failed = 0;
void Check(bool ok, string what)
{
    if (!ok) failed++;
    Console.WriteLine((ok ? "ok    " : "FAILED ") + what);
}

bool Refuses(Action action)
{
    try { action(); }
    catch (Exception ex) when (ex is ArgumentException || ex is InvalidDataException) { return true; }
    return false;
}

// A model file with one piece, as model/convert.py writes it.
byte[] ModelFile(string place, int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Text(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
        writer.Write(Encoding.ASCII.GetBytes("F15S"));
        writer.Write(Model.Levels);
        writer.Write(1);
        Text(place);
        Text("skin");
        for (int level = 0; level < Model.Levels; level++)
        {
            writer.Write(3);
            writer.Write(3);
            for (int i = 0; i < 24; i++) writer.Write(level * 100f + i);
            foreach (int corner in new[] { 0, 2, 1 }) writer.Write(corner);
        }
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

Model.Piece door = Model.Read(new MemoryStream(ModelFile("gearbay_L/closed:LandingGear_19"))).Pieces.Single();
Check(door.Part == "gearbay_L" && door.Pivot == "LandingGear_19" && door.Closed && door.Sheet == "skin", "model: a closed door's part, hinge and sheet");
Check(door.Shapes[2].Points[8] == 208f && door.Shapes[2].Normals[0] == 209f && door.Shapes[2].Places[5] == 223f && door.Shapes[1].Triangles.SequenceEqual(new[] { 0, 2, 1 }), "model: every level's numbers land in their place");
Model.Piece skin = Model.Read(new MemoryStream(ModelFile("nose"))).Pieces.Single();
Check(skin.Part == "nose" && skin.Pivot == null && !skin.Closed, "model: skin has no hinge");
Check(Refuses(() => Model.Read(new MemoryStream(ModelFile("nose", 4)))), "model: a file of the wrong length is refused");

// One corner at the hinge of the left nozzle and one at its exit.
float[] petal = { -0.686f, 0.5f, -5.8f, -0.686f + 0.34f, 0f, -6.7f }, open = Nozzle.Open(petal, 1f);
Check(open.Take(3).SequenceEqual(petal.Take(3)), "nozzle: the hinge stays");
Check(MathF.Abs(open[3] + 0.686f - Nozzle.ExitRadius(1f)) < 0.0001f && open[5] == petal[5] && Nozzle.ExitRadius(1f) > Nozzle.ExitRadius(0f), "nozzle: the exit opens as wide as the flame expects");
Check(Nozzle.Open(petal, 0f).SequenceEqual(petal), "nozzle: closed is how the model has it");

Check(Variant.All.Select(variant => variant.Key).Distinct().Count() == 2 && Variant.All.Select(variant => variant.NetworkId).Distinct().Count() == 2, "variants: each has its own key and network number");
Check(Variant.All.All(variant => variant.Answer.Length == 16 && variant.EmptyMass + variant.Fuel < variant.MaxWeight), "variants: complete tuning, and room for weapons with full tanks");
Check(Variant.Of("F15C_Eagle") == Variant.Plain && Variant.Of("F15EX_MTD") == null, "variants: found by key");

// Weight: numbers like the F-15EX's, two groups and one part that only scales.
float[] weights = { 3000f, 2000f, 5000f }, places = { 5f, -4f, 0.5f };
float[] shared = Balance.Share(weights, places, new[] { 1, -1, 0 }, 8000f, 0.2f, 0.4f);
Check(MathF.Abs(shared.Sum() - 8000f) < 0.01f && MathF.Abs(shared[2] - 4000f) < 0.01f, "balance: the total is right and ungrouped parts keep their share");
Check(MathF.Abs(Balance.Centre(shared, places) - 0.2f) < 0.0001f, "balance: the centre of gravity is on target");
Check(Refuses(() => Balance.Share(weights, places, new[] { 1, -1, 0 }, 8000f, 4f, 0.35f)), "balance: a target out of reach is refused");

// A square from 10 to 30, once clockwise and once not, in a picture wider than high.
var picture = new Silhouette(48, 40);
picture.Fill(new Vector2(10, 10), new Vector2(30, 10), new Vector2(30, 30));
picture.Fill(new Vector2(10, 10), new Vector2(10, 30), new Vector2(30, 30));
byte[] outline = picture.Pixels(1f, 2f, 0.2f), solid = picture.Pixels(1f, 0f, 1f);
int Alpha(byte[] pixels, int x, int y) => pixels[(y * picture.Width + x) * 4 + 3];
Check(Alpha(outline, 20, 20) == 51 && Alpha(outline, 10, 20) == 255 && Alpha(outline, 11, 20) == 255 && Alpha(outline, 13, 20) == 51 && Alpha(outline, 9, 20) == 0, "silhouette: a bright edge two pixels wide round a dim inside");
Check(Enumerable.Range(0, picture.Width * picture.Height).Count(i => solid[i * 4 + 3] == 255) == 400, "silhouette: the area is filled exactly, whichever way round");
picture.Fill(new Vector2(-50, -50), new Vector2(200, -50), new Vector2(20, 5));
Check(Alpha(picture.Pixels(1f, 0f, 1f), 20, 0) == 255, "silhouette: shapes that reach outside the picture are cut off");

string folder = Directory.CreateTempSubdirectory("f15-check").FullName, packed = Path.Combine(folder, "nose.gz");
using (var gzip = new GZipStream(File.Create(packed), CompressionLevel.Fastest)) gzip.Write(ModelFile("nose"));
PackedFile.Prepare(folder);
Check(PackedFile.Open(packed).ToArray().SequenceEqual(ModelFile("nose")), "files: one unpacked in advance is the same");
Check(PackedFile.Open(packed).ToArray().SequenceEqual(ModelFile("nose")), "files: opening it a second time reads it again");
Directory.Delete(folder, true);

if (args.Length > 0)
{
    // The real file, which is not in the repository.
    using MemoryStream file = PackedFile.Open(args[0]);
    Model model = Model.Read(file);
    Check(model.Pieces.All(piece => piece.Shapes.All(shape => shape.Triangles.All(corner => corner >= 0 && corner < shape.Points.Length / 3))), "real model: every triangle has its corners");
    Check(model.Pieces.Count(piece => piece.Part.StartsWith("nozzle_")) == 2 && model.Pieces.Count(piece => piece.Pivot == "LandingGear_01" && piece.Sheet == "glass") == 1, "real model: two nozzles and one lamp glass");
    foreach (int level in Enumerable.Range(0, Model.Levels)) Console.WriteLine($"      level {level}: {model.Pieces.Sum(piece => piece.Shapes[level].Triangles.Length) / 3} triangles");
}
Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} checks failed.");
return failed == 0 ? 0 : 1;
