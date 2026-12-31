# Plane Breakup

Modded aircraft that come apart like the game's own. What an aircraft withstands, and how it flies damaged, stays as it was. The
mods' own files are not changed. The Su-25 has the same in [Looks](../looks/su25/README.md).

- **Su-35S**: the game breaks 34 parts off this aircraft, but the hull, the tail and each wing of the mod are one shape. The hull
  never came apart, and a lost wingtip took the whole wing with it. Now nose, cockpit, hull, air intakes, engines, fins, tail boom
  and three sections of each wing come off on their own, along torn edges, with bulkheads and broken beams inside.
- **Debris**: in the game, 8 to 43 parts of an aircraft throw a cloud of fragments when they break off. Eleven modded aircraft throw
  none or almost none: B-52J, J-36, F-16M, F-99, OA-27, MC-260, PB-22, FQ-106, OH-58G, AH-16N and PW-Mk.I. Their heavier parts
  throw the game's fragments now, in the size the game gives to parts of that weight.
- **JF-17**: the mod moves its own wreckage and takes height 0 for the sea. The game moves the world along with the camera, so seen from
  high up that is somewhere in the sky, and the pieces of a JF-17 stopped there. They fall to the real ground or sea now. Dropped fuel
  tanks had the same fault.
- **MiG-29 and MiG-29SMT**: the mods paint bullet holes where a shot hits, but not on the tailplanes, ailerons and flaps, whose skin they
  looked for in the wrong place. Those show holes too now.
- **All aircraft**, the game's own too: an aircraft far from the camera gets simpler physics. A part shot off in that very frame ended up
  without a physics body, and an error in every physics step stopped lift and drag for all aircraft until the part was gone. In one
  match that happened twice, for 7 and 10 seconds. Such a part breaks off a frame later now.

Each has a switch in `BepInEx/config/tanged123.planebreakup.cfg`, which takes effect at the next start.

## How it works

`Flanker.cs` waits until the mod has looked up its shapes, then takes the cut ones off the mod's list of what to move. `Wreck.cs`
puts the pieces in their place when the first part comes off, so an undamaged Su-35S is the mod's own in every way. Each piece keeps
to the slat, flap or hull it was cut from until the game breaks its part off. The insides are switched on when a part next to them
is gone. The pieces take about 9 MB of graphics memory. They are made ready while the first mission loads
(`../shared/MissionLoading.cs`), so the first Su-35S doesn't hold up the game. The log says `Su-35S prepared while the mission loads`.

`Debris.cs` only touches the aircraft on its list, and leaves them alone once a new version of the mod brings its own debris.

`Thunder.cs` moves the JF-17's pieces in place of the mod's code, with the mod's numbers but the game's real ground and sea, and tells the
mod when a wreck is down. Which pieces there are and how they look stays the mod's.

`Skins.cs` hands the MiG-29s' own hole painter the six skins that it misses, before it paints its first hole on an aircraft.

`Merging.cs` holds back the game's order to break a part off while parts of that aircraft still have the bodies that Unity removes at the
end of the frame. The order then runs as it was given, once for each part.

`BepInEx/LogOutput.log` says `All aircraft: a part shot off while its aircraft's physics change waits a frame`, `MiG-29s: bullet holes show on tailplanes, ailerons and flaps too`, `JF-17: wreckage falls to the real ground and sea`, `Su-35S: comes apart in 36 pieces` for the first one in the air, and how many parts throw debris for each
of the eleven. If a new version of the mod doesn't fit, a line says what is missing, and the mod's own breakup stays.

## Building

The pieces are made from the mod's own model, so they are not in this repository. This makes them, with `UnityPy`, `etcpak`,
`shapely` and `mapbox_earcut` installed:

```
python3 model/su35s.py <Su-35S_0.5.5.dll> data
dotnet build -c Release "-p:GameDir=<game folder>/"
```

`-p:DataDir=<folder>/` names another folder for them. The cutting itself is in [`tools/breakup`](../../tools/breakup/cutting.py), which
the Su-25 in Looks shares.

`check/run.sh <game folder> [data folder]` runs the plugin outside the game. It checks that every piece comes off with a part of the
game, meets its neighbours without a gap and is closed inside, that the patches fit
the mods, which parts get debris, that the JF-17's wreckage falls at any height of the camera, and that a part waits for the old bodies before it breaks off.
