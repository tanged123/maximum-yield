// Tries the marker rules on units like those in the pack. Runs without the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VanillaMarkers;

int failures = 0;
void Hud(string expected, UnitKind kind, string code = null, float air = 0, float surface = 0, float radar = 0)
{
    string marker = MarkerRules.Hud(kind, code, air, surface, radar);
    That(marker == expected, $"{kind} {code} gets {expected}, got {marker}");
}
void That(bool ok, string what)
{
    Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    if (!ok) failures++;
}

Hud("aircraft", UnitKind.Aircraft, "J-20A", 1, 0.2f, 1);
Hud("ship", UnitKind.Submarine, "SSBN");
Hud("missile", UnitKind.Missile, "MSL");
Hud("ship", UnitKind.Ship, "SHP");
Hud("carrier", UnitKind.Carrier, "SHP");
Hud("armor", UnitKind.Vehicle, "MBT");
Hud("radar", UnitKind.Vehicle, "RDR", 1, 0, 1);
Hud("sam", UnitKind.Vehicle, "9K35", 0.74f, 0, 0);
Hud("armor", UnitKind.Vehicle, "FRCV", 0.2f, 0.7f);
Hud("radar", UnitKind.Vehicle, "P-12", 0, 0, 1);
Hud("supply", UnitKind.Vehicle);
Hud("aaa", UnitKind.Building, "AAA");
Hud("radar", UnitKind.Building, "Dome", 0, 0, 1);
Hud("building", UnitKind.Building, "CD-203", 0, 0.7f);
Hud("building", UnitKind.Other, "CTNR");

That(MarkerRules.ForSide("aircraft", true) == "hudIcon_aircraft", "aircraft have one picture for both sides");
That(MarkerRules.ForSide("ship", true) == "hudIcon_ship_hostile", "ships have one for enemies");
That(MarkerRules.ForSide("ship", false) == "hudIcon_ship_friendly", "and one for friends");
That(!MarkerRules.IsHudMarker("J20_Icon") && !MarkerRules.IsHudMarker("mapIcon_revoker") && !MarkerRules.IsHudMarker(null), "a map outline is no HUD marker");
That(MarkerRules.HasOwnMapPicture(UnitKind.Aircraft) && !MarkerRules.HasOwnMapPicture(UnitKind.Vehicle), "aircraft keep their outline on the map, vehicles share one");
That(MarkerRules.Map(UnitKind.Building) == null, "buildings are plain rectangles on the map");

void Symbol(string expected, UnitKind kind, string key, string code = null, float air = 0, float surface = 0, float radar = 0)
{
    string symbol = MapSymbols.For(kind, key, code, air, surface, radar);
    That(symbol == expected, $"{kind} {key} is drawn as {expected ?? "itself"}, got {symbol ?? "itself"}");
}
Symbol("tank", UnitKind.Vehicle, "MBT", "MBT");
Symbol("railgun", UnitKind.Vehicle, "Gunmaggedon_R230", "R-230", 1);
Symbol("sam_fixed", UnitKind.Vehicle, "SAMTrailer1", "SAM R", 1);
Symbol("cruiser", UnitKind.Ship, "Ticonderoga_CG");
Symbol("flying_ship", UnitKind.Carrier, "P1112_Aigaion");
Symbol("submarine", UnitKind.Submarine, "LVT_Borei");
Symbol("frigate", UnitKind.Ship, "a new mod's ship");
Symbol("carrier", UnitKind.Carrier, "a new mod's carrier");
Symbol("sam_radar", UnitKind.Vehicle, "a new mod's launcher", "XM-1", 1);
Symbol("radar", UnitKind.Vehicle, "a new mod's radar", null, 0, 0, 1);
Symbol("supply", UnitKind.Vehicle, null);
Symbol(null, UnitKind.Aircraft, "COIN");
Symbol(null, UnitKind.Building, "factory_large", "RDR");
Symbol("ammo_crate", UnitKind.Other, "MunitionsPallet1", "CTNR");
Symbol("naval_crate", UnitKind.Other, "NavalSupplyContainer1", "CTNR");
Symbol("fuel_crate", UnitKind.Other, "FuelContainer3", "FUEL");
Symbol(null, UnitKind.Other, "ContainerStack1", "OBJ");
Symbol("aa_gun_fixed", UnitKind.Building, "Emplacement1_23mm", "AAA");

using (var reader = new StreamReader(typeof(MapSymbols).Assembly.GetManifestResourceStream("symbols.txt")!))
{
    var drawn = new HashSet<string>(reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(name => name.Trim()));
    var used = new HashSet<string>(MapSymbols.Used);
    That(used.IsSubsetOf(drawn), "every symbol of the rules is on the sheet " + string.Join(" ", used.Except(drawn)));
    That(drawn.IsSubsetOf(used), "and every one on the sheet is used " + string.Join(" ", drawn.Except(used)));
}

// A bar of 4 x 16 points in a 32 x 32 picture, once white on clear and once light grey on nearly black.
byte[] Bar(bool onBlack)
{
    var rgba = new byte[32 * 32 * 4];
    for (int i = 0; i < 32 * 32; i++)
    {
        bool bar = i % 32 is >= 2 and < 6 && i / 32 is >= 8 and < 24;
        byte light = (byte)(bar ? 220 : onBlack ? 20 : 255);
        rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = light;
        rgba[i * 4 + 3] = (byte)(bar || onBlack ? 255 : 0);
    }
    return rgba;
}
foreach (bool onBlack in new[] { false, true })
{
    byte[] made = OutlineShape.Fit(Bar(onBlack), 32, 32, 64, out float scale);
    string ground = onBlack ? "on black" : "on clear";
    That(made[0] == 0 && made[63] == 0 && made[32 * 64 + 5] == 0, $"a picture {ground} gets a clear ground");
    That(made[32 * 64 + 32] == 255 && made[5 * 64 + 32] == 255 && made[1 * 64 + 32] < 128, $"and its drawing {ground} fills the middle up to the margin");
    That(Math.Abs(scale - 0.5f / (60f / 64f)) < 0.001f, $"a drawing {ground} that took half its picture keeps its size on the map");
}
That(OutlineShape.Fit(new byte[8 * 8 * 4], 8, 8, 64, out _) == null, "an empty picture stays as it is");

// The marks for the map, from a square symbol of 32 x 32 points in the middle of a 64 x 64 picture.
var square = new byte[64 * 64];
for (int i = 0; i < square.Length; i++) square[i] = (byte)(i % 64 is >= 16 and < 48 && i / 64 is >= 16 and < 48 ? 255 : 0);
int Point(int x, int y) => y * 64 + x;
MapMark.Rim(square, 64, out byte[] shade, out byte[] alpha);
That(shade[Point(32, 32)] == 255 && alpha[Point(32, 32)] == 255, "an outline keeps the colour of the side");
That(shade[Point(32, 16)] < 40 && alpha[Point(32, 16)] == 255 && shade[Point(32, 47)] < 40 && alpha[Point(32, 47)] == 255, "with a dark rim on all sides");
That(alpha[Point(32, 8)] == 0 && alpha[0] == 0, "and a clear ground around it");

MapMark.Frame(square, 64, out shade, out alpha);
That(shade[0] < 20 && alpha[0] == 255, "a frame has a dark rim");
That(shade[Point(3, 32)] == 255 && shade[Point(32, 3)] == 255 && shade[Point(60, 32)] == 255, "and a line in the colour of the side on all sides");
That(shade[Point(10, 32)] < 20 && alpha[Point(10, 32)] is > 200 and < 255, "its plate is dark and lets a little of the map through");
That(shade[Point(32, 32)] == 255 && alpha[Point(32, 32)] == 255, "and the symbol in it has the colour of the side");

// A rotor blade two points wide, and the haze that the game's picture of the attack helicopter has around its drawing.
var blade = new byte[64 * 64];
for (int i = 0; i < blade.Length; i++) blade[i] = (byte)(i % 64 is 31 or 32 && i / 64 is >= 8 and < 56 ? 255 : 0);
int Light() { int sum = 0; for (int x = 0; x < 64; x++) sum += shade[Point(x, 32)] * alpha[Point(x, 32)] / 255; return sum; }
MapMark.Rim(blade, 64, out shade, out alpha);
That(Light() > 2 * 255 * 0.84f + 60, "an aircraft's thin lines get thicker");
var hazy = Bar(false);
for (int i = 3; i < hazy.Length; i += 4) hazy[i] = Math.Max(hazy[i], (byte)20);
MapMark.Rim(OutlineShape.Fit(hazy, 32, 32, 64, out _), 64, out shade, out alpha);
bool fringe = false;
for (int i = 0; i < shade.Length; i++) fringe |= alpha[i] < 128 && shade[i] > 40;
That(!fringe && alpha[0] == 0, "haze around a drawing leaves no light points outside the rim");

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
