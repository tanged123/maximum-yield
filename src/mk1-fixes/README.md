# Mk.1 Fixes

Fits the Project Wingman Mk.1 0.0.4 by assassin1076 into this pack. The aircraft is not included, and its files stay
as its author made them. Without it, this plugin does nothing.

The mod is a superplane with railguns that aim themselves, a launcher that fires dozens of missiles upwards at once, and a
250 kt bomb. With its landing skids out it hovers and drives like a car; with them in it is a normal jet.

## What was wrong

**Its engines don't load on game version 0.35.** The mod was made for 0.34. The game's `IEngine` has a new method since
then, `SetCockpitSounds`, and the mod's own engine class doesn't have it, so Mono refuses the class. A plugin comes too late to
mend that. `Mk1Patcher.dll` goes into `BepInEx/patchers`, and when BepInEx loads `PWMk1.dll`, it writes a copy with the
method added to `BepInEx/cache/Mk1Fixes` and loads the copy. A version of the mod that has the method is left alone.

Its engines' turbine sound is gone from the game too, so they get the one of the game's own fighters.

The rest of its 0.34 leftovers, such as missing sounds and warnings, are in [Legacy Mod Compat](../legacy-mod-compat).

**It ends every fight in seconds**, on purpose, as its author says. The other superplanes are the measure here:

| | Author | Now |
| --- | --- | --- |
| Thrust | 2 x 1000 kN, and 4 g of push on top with no top speed | 2 x 220 kN, and 2 x 110 kN more from the afterburners in the last tenth of the throttle; level flight ends near 2800 km/h at 12 km and 1800 above the sea, by calculation. The hangar shows 2800 km/h and 13 g instead of 1500 and 9 |
| Fuel | never runs out | 33 minutes without the afterburners, 12 with them |
| Pull | over 100 g | 13 g; the others have 8 to 19.5 |
| Railgun | 30 bursts of 5, aims itself within 15 degrees to 80 km, hits all within 100 m, and its trail hurts for 6 s | 6 single shots, 20 s apart, within 5 degrees to 30 km, hits what it touches, no harm from the trail |
| Railgun hit | 50,000 | 2,500: any aircraft, but not a whole ship |
| Railgun blast | none around the hit | each shot goes off once like the game's 1.5 kt bomb, shock wave included: on what it hits, or in the air within 80 m of an enemy aircraft or a selected target. Nearer than 1.5 km only a hit sets it off. Friends inside the blast are hurt |
| Railgun and hills | shot through them | stopped by them |
| Spare rounds in the air | none | both weapons weigh something now, so Ace Combat Reloads counts them; the pack sets one full load: 6 shots and 4 salvos, 60 s each |
| Missile launcher | 30 salvos of 82, each with 500 kg | 4 salvos of 32, each with 40 kg, 20 seconds apart |
| Those missiles | came without a warning, up to 2160 km/h targets | warn, and fall short of any aircraft above 1400 km/h; missiles they can catch, see below |
| Bomb | hit twice, with the game's blast and the mod's | once |
| Prices | launcher and its missiles free | launcher 10M a salvo, railgun 6M a shot |

## What it kept from the rest of the pack

- Its patches switched off blackouts and G damage for the pilot. They are removed.
- Its own HUD pieces and start-up film are hidden, also from the game, which switches displays back on when the HUD starts; the game's own gauges stay. `Own Displays` brings the pieces back.
- The computer doesn't launch it, because it can't fly the hover.
- With the skids in it flies like a jet. The author's extra lift ignored the airspeed, so it could rise from standing still.
  Now it grows with the airflow, and the slowest level flight is at about 220 km/h.
- The nose stops turning at about 24 degrees from the way it flies. Before, a full pull at 500 km/h ended in a tumble.
- With the skids out it holds its height when the climb key is let go. The author's lever stayed where it was left.
- With the skids out the throttle drives it, up to 320 km/h, and pulling back above 160 km/h climbs. So it takes off like any jet: full throttle,
  pull back, gear up. The author's hover cancels the engines' push, so the throttle did nothing there. Without throttle the pitch keys drive it as before.
- The camera for its cockpit map only runs while the map shows.

## The BML-U as a shield

`Defence.cs` lets the launcher fire by itself at missiles that home in on the aircraft: four small missiles at each one that would arrive
within 7 seconds, from the bank that faces it. The first ones open one of the pilot's salvos of 32, and the next salvo waits for the usual 20 seconds.
Small missiles that are after a missile, also those the pilot fired at a selected one, get a steering of their own, as the game's turns them
by about 6 degrees a second. They go off within 12 m of it. There is no key and no message for it.

## Cordium engines and lift jets

`Jets.cs` gives each engine a flame with shock diamonds and an afterburner, with the sound of the game's own fighters. `Flame.cs` draws the flames the way
the [FR-88](../peregrine)'s is drawn, from a picture that `model/flame.py` works out.

The author's hover lifted the aircraft with nothing to see. Now four lift jets sit in the belly, two behind the nose wheels and two in front
of the nozzles. Their doors open when the gear is out and the engines run, and the lift comes and goes with them. The jets burn harder as it climbs and blow up
dust. With the gear in, the doors lie flush in the hull.

## Its new model

The aircraft gets a model and paint of our own: a hull with flat sides and clean edges, a slim pointed nose, round nozzles, real wheels
with bays and doors, and five liveries in place of the author's five. `Model.cs` puts them on the mod's own parts, so flight,
damage, weapons and the folding of the legs stay as they are. `Undercarriage.cs` opens the doors and turns the wheels.

The scripts in `model/` make all of it from numbers: `hull.py`, `wings.py` and `mechanics.py` the shapes, `assemble.py` one model of
about 90,000 triangles, `shade.py`, `paint.py` and `railgun.py` the paint, `flame.py` the flames, `export.py` the files for the plugin. The files hold a few faces of the author's
cockpit, so they aren't in this repository. Without them, or with another version of the mod, the aircraft keeps the author's look as below.

`Joints.cs` keeps the hull in one piece. Near the camera the game takes every part out of its parent and gives it a body of its own. On its
own planes the middle part is the aircraft itself. On the Mk.1 it is a part below, which got no body, so it hung in the air where
the aircraft had appeared while the nose, wings and tail dropped 10 cm onto the wheels. That was the cut behind the cockpit. The middle
now stays with the aircraft. The heavy front's joints are also worked out more exactly, and a dark collar inside the seam hides what
is left. How it breaks apart doesn't change. The log says how well the first Mk.1's hull fits, five seconds after it appears.

The author's picture for the railgun is almost black, on a surface as smooth as a mirror, so only the blue of the sky showed on it.
`model/railgun.py` paints it in the grey of the hull with bare metal and a thin orange line, and leaves out the lettering. The outer
stores hung in the air 70 cm below the wing; now they hang from it, clear of the wheel doors. Modpack Balance offers the AAM-45 Sabre there.

The pilot's visor threw the sun back as a white star; it is dull now.

## The author's look

`Looks.cs` mends what stood out at first sight. Behind parked engines the mod threw hundreds of glowing balls a second, twice over,
and 0.35 wrote an error for each engine in every picture because of the way they swirl. Only a restrained glow in the nozzles is left.
The paint mirrored the sun and gets an even satin finish, and the canopy, which let 93 % through and looked open, a smoke tint.
The feet became solid before the animation had moved them down, so the aircraft dropped onto its belly when it appeared; now the
legs are out at once.

The three landing legs were four plain light grey tubes each, and the hind ones
ended 20 cm above the covers they stand on. `Skids.cs` builds struts with braces and hydraulic lines, polished pistons,
bolted axles and feet that reach the covers, and gives the covers a dark inner side. The animation, the painted covers and what touches the
ground are the author's.

## Setting

`BepInEx/config/tanged123.mk1fixes.cfg`: `Own Displays`, off by default, and `BML-U Defends By Itself`, on.

## Build

```
dotnet build -c Release "-p:GameDir=<game folder>/"
dotnet build patcher -c Release "-p:GameDir=<game folder>/"
```

`Mk1Fixes.dll` and the `.bin` files of `model/export.py` go to `BepInEx/plugins/Mk1Fixes`, `Mk1Patcher.dll` to `BepInEx/patchers/Mk1Fixes`. Both DLLs are needed.
The log then has `Gave the Mk.1's engines the method that game version 0.35 asks for` and `... of the Mk.1's numbers set, 18 of 18 parts of its legs dressed`,
and a moment later `The Mk.1 wears its new model and paint`.

## Checks

`check/run.sh <game folder> <PWMk1.dll> [<folder of the .bin files>]` runs both on the game's real code: every field that is set exists with the right
type, every class of the mod loads, and the hover lever, shots, salvos, prices and the shapes of the legs do what the table says.
With the `.bin` files it also reads the model as the plugin does and checks every part of it.
