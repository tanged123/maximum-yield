# Plane Breakup

Modded aircraft that come apart like the game's own. What an aircraft withstands, and how it flies damaged, stays as it was. The
mods' own files are not changed. The Su-25 has the same in [Su-25 Fixes](../su25-fixes/README.md).

- **Su-35S**: the game breaks 34 parts off this aircraft, but the hull, the tail and each wing of the mod are one shape. The hull
  never came apart, and a lost wingtip took the whole wing with it. Now nose, cockpit, hull, air intakes, engines, fins, tail boom
  and three sections of each wing come off on their own, along torn edges, with bulkheads and broken beams inside.
- **Debris**: in the game, 8 to 43 parts of an aircraft throw a cloud of fragments when they break off. Eleven modded aircraft throw
  none or almost none: B-52J, J-36, F-16M, F-99, OA-27, MC-260, PB-22, FQ-106, OH-58G, AH-16N and PW-Mk.I. Their heavier parts
  throw the game's fragments now, in the size the game gives to parts of that weight.

Each has a switch in `BepInEx/config/tanged123.planebreakup.cfg`, which takes effect at the next start.

## How it works

`Flanker.cs` waits until the mod has looked up its shapes, then takes the cut ones off the mod's list of what to move. `Wreck.cs`
puts the pieces in their place when the first part comes off, so an undamaged Su-35S is the mod's own in every way. Each piece keeps
to the slat, flap or hull it was cut from until the game breaks its part off. The insides are switched on when a part next to them
is gone. The pieces take about 9 MB of graphics memory. They are made ready while the first mission loads
(`../shared/MissionLoading.cs`), so the first Su-35S doesn't hold up the game. The log says `Su-35S prepared while the mission loads`.

`Debris.cs` only touches the aircraft on its list, and leaves them alone once a new version of the mod brings its own debris.

`BepInEx/LogOutput.log` says `Su-35S: comes apart in 36 pieces` for the first one in the air, and how many parts throw debris for each
of the eleven. If a new version of the mod doesn't fit, a line says what is missing, and the mod's own breakup stays.

## Building

The pieces are made from the mod's own model, so they are not in this repository. This makes them, with `UnityPy`, `etcpak`,
`shapely` and `mapbox_earcut` installed:

```
python3 model/su35s.py <Su-35S_0.5.5.dll> data
dotnet build -c Release "-p:GameDir=<game folder>/"
```

`-p:DataDir=<folder>/` names another folder for them. The cutting itself is in [`tools/breakup`](../../tools/breakup/cutting.py), which
Su-25 Fixes shares.

`check/run.sh <game folder> [data folder]` runs the plugin outside the game. It checks that every piece comes off with a part of the
game, meets its neighbours without a gap and is closed inside, that the patch fits the mod, and which parts get debris.
