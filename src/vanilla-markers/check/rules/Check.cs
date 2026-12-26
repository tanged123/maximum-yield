// Tries the marker rules on units like those in the pack. Runs without the game.
using System;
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

Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
return failures == 0 ? 0 : 1;
