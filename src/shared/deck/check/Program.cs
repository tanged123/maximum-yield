using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using MaximumYield.Shared.Deck;

// Checks the reader of the cockpits and the sums behind their dials. With deck.bin files as arguments, also checks those.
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

bool Near(float a, float b) => Math.Abs(a - b) < .001f;

// A cockpit with a screen, a yoke on a column and a needle, as shared/model/deck.py writes it.
byte[] Cockpit(string mark = "DECK", int carrier = 0, byte drive = (byte)Drive.StickRoll, int finish = 1, int spare = 0)
{
    using var memory = new MemoryStream();
    using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
    {
        void Numbers(params float[] all) { foreach (float number in all) writer.Write(number); }
        void Finish(string name, DeckData.Look look, string colour)
        {
            writer.Write(name);
            writer.Write((byte)look);
            foreach (string picture in new[] { colour, "", "", "glow" }) writer.Write(picture);
            Numbers(1, 2, 3, 4, 5, 6, 7, 8, 9);
        }
        void Mover(string name, int parent, byte moves, bool slides, bool endless, params float[] scale)
        {
            writer.Write(name);
            writer.Write(parent);
            writer.Write(moves);
            Numbers(1, 2, 3, 0, 0, 1);
            writer.Write(slides);
            Numbers(scale);
            writer.Write(endless);
        }
        writer.Write(Encoding.ASCII.GetBytes(mark));
        writer.Write(1);
        Numbers(.1f, .2f, .3f);
        writer.Write(2);
        Finish("cabin", DeckData.Look.Solid, "colour");
        Finish("screen", DeckData.Look.Screen, "");
        writer.Write(3);
        Mover("column", -1, (byte)Drive.StickPitch, false, false, -1, 1, -7, 7);
        Mover("yoke", carrier, drive, false, false, -1, 1, 50, -50);
        Mover("altimeter", -1, (byte)Drive.Height, true, true, 0, 1000, 0, -360);
        writer.Write(1);
        writer.Write(1);
        writer.Write(finish);
        writer.Write((byte)DeckData.Page.WithCamera);
        writer.Write(3);
        writer.Write(3);
        Numbers(Enumerable.Range(0, 3 * DeckData.Shape.Numbers).Select(i => (float)i).ToArray());
        foreach (ushort corner in new ushort[] { 0, 2, 1 }) writer.Write(corner);
        writer.Write(new byte[spare]);
    }
    return memory.ToArray();
}

DeckData Read(byte[] bytes) => DeckData.Read(new MemoryStream(bytes));

DeckData made = Read(Cockpit());
Check(made.Eye.SequenceEqual(new[] { .1f, .2f, .3f }), "cockpit: the pilot's eye");
Check(made.Finishes[0].Colour == "colour" && made.Finishes[0].Glow == "glow" && made.Finishes[0].Tint[3] == 4f && made.Finishes[0].Light[0] == 5f && made.Finishes[0].Smooth == 9f && made.Finishes[1].Look == DeckData.Look.Screen,
    "cockpit: what covers a piece");
Check(made.Movers[1].Parent == 0 && made.Movers[1].Drive == Drive.StickRoll && made.Movers[1].Axis[2] == 1f && made.Movers[2].Slides && made.Movers[2].Scale.Endless, "cockpit: a yoke on its column, and a needle");
Check(made.Pieces.Single().Page == DeckData.Page.WithCamera && made.Pieces[0].Shape.Count == 3 && made.Pieces[0].Shape.Corners[35] == 35f && made.Pieces[0].Shape.Triangles[1] == 2, "cockpit: a screen's shape and page");
Check(Refuses(() => Read(Cockpit("FS9B"))), "cockpit: another file is refused");
Check(Refuses(() => Read(Cockpit(carrier: 1))), "cockpit: a yoke that hangs on itself is refused");
Check(Refuses(() => Read(Cockpit(drive: 200))), "cockpit: an unknown drive is refused");
Check(Refuses(() => Read(Cockpit(finish: 2))), "cockpit: a piece without a material is refused");
Check(Refuses(() => Read(Cockpit(spare: 4))), "cockpit: a file that is too long is refused");
Check(Refuses(() => Read(Cockpit()[..^1])), "cockpit: a file that is cut off is refused");

var speed = new Scale(0f, 100f, 135f, -135f, false);
Check(Near(speed.Of(0f), 135f) && Near(speed.Of(50f), 0f) && Near(speed.Of(100f), -135f), "dials: both ends and the middle");
Check(Near(speed.Of(-20f), 135f) && Near(speed.Of(250f), -135f), "dials: a needle stops at its ends");
Check(Near(speed.Of(float.NaN), 135f), "dials: a needle rests while there is no number");
var height = new Scale(0f, 1000f, 0f, -360f, true);
Check(Near(height.Of(250f), -90f) && Near(height.Of(3250f), -90f), "dials: an endless needle goes round again");
Check(Near(new Scale(5f, 5f, 10f, 20f, false).Of(7f), 10f), "dials: a scale without a length rests");

foreach (string file in args)
{
    using var packed = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
    using var plain = new MemoryStream();
    packed.CopyTo(plain);
    DeckData cockpit = Read(plain.ToArray());
    string folder = Path.GetDirectoryName(Path.GetFullPath(file));
    string[] pictures = cockpit.Finishes.SelectMany(each => new[] { each.Colour, each.Relief, each.Gloss, each.Glow }).Where(name => name.Length > 0).Distinct().ToArray();
    Check(pictures.All(name => File.Exists(Path.Combine(folder, $"deck-{name}.bin"))), $"{file}: all {pictures.Length} pictures are there");
    Check(cockpit.Pieces.All(piece => piece.Shape.Triangles.All(corner => corner < piece.Shape.Count)), $"{file}: {cockpit.Pieces.Sum(piece => piece.Shape.Triangles.Length / 3)} triangles have their corners");
    Check(cockpit.Pieces.Any(piece => cockpit.Finishes[piece.Finish].Look == DeckData.Look.Screen && piece.Page != DeckData.Page.WithCamera), $"{file}: it has a screen for the map");
}

Console.WriteLine(failed == 0 ? "All good." : $"{failed} failed.");
return failed == 0 ? 0 : 1;
