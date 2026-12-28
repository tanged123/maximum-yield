using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Lawin;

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
byte[] ModelFile(string mark = "FS9B", int spare = 0)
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

Check(PartRules.Bare("wing1_L") == "wing1" && PartRules.Bare("cockpit_R") == "cockpit_R" && PartRules.Side("wing1_L") == -1 && PartRules.Side("fuselage_R") == 0, "parts: names and sides, with the rear hull parts in the middle");
(string Name, PartRules.Entry Rule, int Count)[] parts = PartRules.Parts
    .Select(p => (p.Key, p.Value, p.Key == "$" || Math.Abs(p.Value.X) < .01f ? 1 : 2)).ToArray();
double weight = parts.Sum(p => p.Rule.Mass * p.Count), wings = 0, lift = 0;
Check(Math.Abs(weight - PartRules.EmptyWeight) < 1, $"parts: they weigh {weight:0} kg together, as the card says");
Check(PartRules.FrontTank + PartRules.RearTank + PartRules.BackTank + 2 * (PartRules.EngineTank + PartRules.RootTank + PartRules.WingTank) == PartRules.Fuel, "parts: the tanks hold all the fuel");
// Fin and rudder stand upright, so they don't hold it up.
foreach (var part in parts.Where(p => !p.Name.StartsWith("vstab") && p.Name != "rudder"))
{
    wings += part.Rule.Wing * part.Count;
    lift += part.Rule.Wing * part.Count * part.Rule.LiftZ;
}
double Balance(params (double Mass, double Z)[] load) =>
    (parts.Sum(p => p.Rule.Mass * p.Count * p.Rule.Z) + load.Sum(l => l.Mass * l.Z)) / (weight + load.Sum(l => l.Mass));
float At(string part) => PartRules.Parts[part].Z;
(double, double)[] fuel =
{
    (PartRules.FrontTank, At("$")), (PartRules.RearTank, At("cockpit_R")), (PartRules.BackTank, At("fuselage_R")),
    (2 * PartRules.EngineTank, At("engine")), (2 * PartRules.RootTank, At("wingroot2")), (2 * PartRules.WingTank, At("wing1"))
};
// The pylons under the wings, and where the wheels stand, along the aircraft.
const double Pylons = -.2, MainWheels = -.6, NoseWheel = 5.59;
foreach ((string what, double middle) in new[] { ("empty", Balance()), ("full of fuel", Balance(fuel)), ("with fuel and 3 t of bombs", Balance(fuel.Append((3000, Pylons)).ToArray())), ("with 3 t of bombs and no fuel", Balance((3000, Pylons))) })
{
    Check(middle > lift / wings, $"balance {what}: the weight is {middle - lift / wings:0.00} m ahead of the lift");
    Check((middle - MainWheels) / (NoseWheel - MainWheels) > .02, $"balance {what}: it doesn't sit down on its tail");
}

Check(SurfaceRules.Flap(-20f) == -30f && SurfaceRules.Flap(0f) == 0f, "surfaces: flaps go down further than the T/A-30's");
Check(Math.Abs(SurfaceRules.Tail(40f) - 22f) < .01f && SurfaceRules.Tail(0f) == 0f, "surfaces: tailplanes swing less than the T/A-30's");
Check(SurfaceRules.Aileron(0f, 0f) == 0f && SurfaceRules.Aileron(0f, 1f) == 18f && SurfaceRules.Aileron(-10f, 1f) == 8f, "surfaces: both ailerons rise as an airbrake, and still steer");
Check(SurfaceRules.Limit(40f, 25f) == 25f && SurfaceRules.Limit(-40f, 25f) == -25f && SurfaceRules.Limit(5f, 25f) == 5f, "surfaces: never further than they can go");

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
