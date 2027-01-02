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
Symbol("infantry", UnitKind.Vehicle, "LEO_INF_STANDARD_SQUAD", "Infantry Squad", 0.1f, 0.5f);
Symbol("infantry_manpads", UnitKind.Vehicle, "LEO_INF_MANPADS", "Infantry MANPADS Team", 1);
Symbol("infantry", UnitKind.Vehicle, "LEO_INF_MECH_SQUAD", "Infantry Squad", 0.1f, 0.5f);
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
    byte[] made = OutlineShape.Fit(Bar(onBlack), 32, 32, 64);
    string ground = onBlack ? "on black" : "on clear";
    That(made[0] == 0 && made[63] == 0 && made[32 * 64 + 5] == 0, $"a picture {ground} gets a clear ground");
    That(made[32 * 64 + 32] == 255 && made[5 * 64 + 32] == 255 && made[1 * 64 + 32] < 128, $"and its drawing {ground} fills the middle up to the margin");
}
That(OutlineShape.Fit(new byte[8 * 8 * 4], 8, 8, 64) == null, "an empty picture stays as it is");
That(OutlineShape.Length(Bar(false), 32, 32) == 0.5f && OutlineShape.Length(Bar(true), 32, 32) == 0.5f, "a drawing that takes half its picture is measured, on both grounds");
That(OutlineShape.Length(new byte[8 * 8 * 4], 8, 8) == 0f, "and an empty picture has no length");
That(MarkerRules.ShipSize(4f, 1f) == 2f && MarkerRules.ShipSize(5f, 0.8f) == 2.5f, "a long ship becomes two boxes long on the map");
That(MarkerRules.ShipSize(1.5f, 1f) == 1.5f && MarkerRules.ShipSize(3f, 0.5f) == 3f && MarkerRules.ShipSize(4f, 0f) == 4f, "a short one keeps its size, as does one that can't be measured");

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
