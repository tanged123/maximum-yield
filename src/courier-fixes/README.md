# Courier Fixes

Fixes for the JFD-28 Courier and BG-280 Bastion. The mod's files are not touched. Every part has a setting in
`BepInEx/config/tanged123.courierfixes.cfg`.

## Landing gear

A Courier with 180 t of vehicles in it stands with its main wheels pressed in 0.45 m of the 1 m they can take. In the
game's log one turned at 123 km/h with full rudder and brakes. The weight went over to the right side, all six wheels
there ran out of travel and broke, and the hull came apart on the ground.

- **Stiffer when pressed.** The springs keep the mod's strength up to 35% of their travel and then get stiffer, up to
  four times at the end, like a real strut. An empty aircraft stands and rolls as before.
- **Gentler steering at speed.** Full rudder turns the nose wheel 45 degrees at walking pace and less the faster the
  aircraft rolls, for a turn of about a quarter of gravity.

`GearRules.cs` holds the numbers. `check/gear` drives a simulated Courier on them, with the forces of the game's
`LandingGear.FixedUpdate`:

| | The mod's gear | With the fix |
| --- | --- | --- |
| The turn from the log, 413 t | Six wheels break | - |
| Tail swinging at 10 degrees a second, 490 t (the heaviest possible) | - | Holds, 76% pressed in |
| Touchdown at 7 m/s, 413 t | Holds | Holds |
| Crash at 12 m/s | Breaks | Breaks |

The simulation has no rudder or wing forces and swings less by itself than the aircraft in the log did, so the check adds
that swing from outside.

### New look

The mod shows thirteen thin single legs under a plain pod. The plugin hides them and shows a landing gear of its own: two
six-wheel bogies a side on short thick struts, a new four-wheel nose gear, a deeper pod underside and folding doors. The
bogies go straight up into the pod on jacks. Only the looks change: the mod's thirteen contacts still carry the aircraft,
and the wheels, struts and steering follow them. A wheel pair goes with its contact when that breaks, and a bogie goes
whole when it loses its middle pair or two pairs. The pod and doors wear the aircraft's livery.

- `NewGear.cs` attaches the parts and moves them; if anything is missing in the mod, its own gear stays and the log says why.
- `GearPose.cs` works out where each part stands during the retraction.
- `PartModel.cs` reads the meshes and textures from `gear.bin`: 7 MB unpacked, shared by all aircraft. Up close legs and
  wheels are 210,000 triangles, far away 6,000.
- The setting `New landing gear model` turns it off.

`model/` makes `gear.bin` with Blender as a Python module (`pip install bpy etcpak pillow numpy`), in about six minutes:

```
python model/build.py gear <work folder>
python model/bake.py gear <work folder>
python model/export.py gear <work folder> gear.bin
python model/pose.py check/gear/poses.txt
```

`check/gear` compares `GearPose.cs` with `model/pose.py`, which the model was designed with, and reads through `gear.bin`.
`check/run.sh` checks the mod's side and that the livery runs on across the shut doors.

### New engines

The mod's engines have coarse, faceted cowls and a crude fan. The plugin hides them and shows its own eight: round cowls
in the mod's outline, so that pylons and fairings still meet them, with polished intake lips, 22 curved fan blades,
guide vanes, a bypass duct and exhaust cones. The cowls wear the livery and break off with their engine, and the fan
sits on the pivot that the mod turns. `NewEngines.cs` attaches them, `model/engine.py` is the model, and `engine.bin` is
made like `gear.bin`, with `engine` in place of `gear`. The setting `New engine model` turns it off.

### Nose and fittings

The hull ends in a pinched point, its windows are bare cut-outs, and nothing sticks out of it. `Fittings.cs` adds a grey
radome with lightning strips, frames and posts round the windows, wipers, pitot tubes, vanes, blade antennas, a satellite
dome, missile warning eyes, light strips and beacons. Nothing of the mod is hidden, each part comes off with its hull section, and the
window posts disappear in the cockpit view. `model/fittings.py` is the model; `hull.json` holds places measured on
the hull, the same on both aircraft, that it is fitted to. The setting `Nose and fittings` turns it off.

### Gear pods and wing roots

The gear pods end in blunt tips and meet the hull in a hard corner, and so does the wing. `Fittings.cs` lays a smooth skin
over each pod and a fillet along the wing root, in the aircraft's livery: the camouflage runs on from the hull without a
step (`HullPlace` holds the place on the livery sheet). The skin leaves out the wells of the new gear. It belongs to
`Nose and fittings` too, and `model/fairings.py` is its model.

### Tail

Beside the cargo ramp stand two strakes in the livery, as on other big transports with a rear ramp, with fairings over the
ramp's locks, a dark seal along the whole edge and a formation light strip. They sit on the hull, so the Courier's ramp
opens between them.

### Aircraft that are only shown

The mod gives moving parts only to an aircraft that flies. The one in the hangar or the encyclopedia never gets them, so
`LooksView.Hook` attaches our parts there after the game's own physics setup instead, and the gear then finds the legs by
name and stands still. The log has a line for each part and aircraft, such as `Bastion landing gear (shown): …` and
`(flying)`.

## Skin detail

The mod paints the hull with one livery sheet: a colour with 2 to 8 cm to the pixel, no relief, and one gloss for all of it. The plugin
lays panels, seams, rivets, hatches and some wear over it, under every livery. It is a tile of 8 x 8 m that the game's
own shader repeats on top of the paint (`_DetailAlbedoMap` and `_DetailNormalMap`; the game's materials use the same
shader variant), so it stays sharp up close and costs 8 MB for all aircraft together.

`SkinDetail.cs` measures on each mesh how many metres the livery sheet spans there and sets the tile's size to match,
in coarse steps so that seams run on between hull sections. `model/skin.py` draws the tile: `python model/skin.py skin.bin`.
The setting `Skin detail` turns it off.

## Cargo

The Courier's bay is the game's own cargo bay, only larger: 6.1 x 4.1 x 32 m for 200 t. The mod covers the cargo screen
with an organizer of its own, with deck plans and rocket kits. The plugin takes that off again, so the Courier loads,
drops and unloads like a C-75:

- The same cargo screen (NOWT's, when it is installed), unit list, prices and packing.
- Dropped in the air, only units with a parachute land safely.
- Vehicles wider than 5 m stay out, as in the mod's organizer. The bay would take them, but the ramp doesn't.

Saved deck plans stay in the mod's config, unused.

## Bomb bay

The Bastion has three bomb magazines, up to 420 GBM-500LR together, which can hold its side guns instead. They are ordinary
weapon stations, but the mod hides them behind a "Manage armament" button on the game's loadout menu, which NOWT's hangar
covers. The mod shows the stations itself when it can't measure the bay doors, and the plugin always picks that. The
magazines then follow Modpack Balance's loadout rules too.

The organizer could also place single ARAD-116, AGM-99 and AGM-68 in the bay. The stations don't offer those; the AGM-99
and AGM-68 still go under the wings.

## Engines

The mod was made for an older game, where each engine had its own sound. Now the aircraft mixes one set of jet sounds by
where you hear it from, and only with a switch that the mod leaves off. The mod also copies its sounds from the first
aircraft it comes across, which in a large pack can be a helicopter. The plugin takes the sounds from the game's C-75. The
log says which aircraft they came from.

The exhaust haze is the C-75's effect in another shape. There it is made of 4 to 5 m wide puffs that drift sideways and
start inside the engine, which under the Courier's low wing covered the wing root and the wheels. Here it is a jet as wide
as the nozzle, which starts behind the tail cone and points 8 degrees down. It is 2.5 m long and barely visible at idle, and
8 m long at full throttle. `HazeRules.cs` holds the numbers, and `check/gear` checks that it stays clear of the wing. The
setting `Exhaust haze` turns it off.

## Build and check

`fittings.bin` and `hull.json` are measured on or shaped to the mod's own hull, so they are not in this repository. The build looks for
`fittings.bin` in `data/`, or in the folder that `-p:DataDir=<folder>/` names, and `model/fittings.py` for `data/hull.json`.

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/gear
check/run.sh <game folder> <folder of the Courier's DLLs>
```

`check/run.sh` puts the mod's cargo patches on the game's real code and checks that the plugin takes them off and brings the bomb bay back. It needs
Mono. How the engines sound and look can only be judged in the game.
