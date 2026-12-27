# Legacy Mod Compat

Makes Blueprinter mods built for Nuclear Option 0.34 work on 0.35. The authors' files stay unmodified.

| Mod | Version | What breaks on 0.35 without this plugin |
|---|---|---|
| NO_1509 ShipPack | 0.2.1 | ships cannot rearm, missing hit effects |
| KR-33 Agni | 1.0.2 | engine sounds, warnings, default loadout |
| FQ-106 Kestrel | 2.4.0 | engine sounds, warnings, default loadout |
| A-10E Thunderbolt II | 1.0.0 | engine sounds, warnings, default loadout, AI flies it unarmed, **radar warnings break detection for the whole battle** |
| AH-31 Kukri | 1.1.1 | **no engine power**, tail rotor, bays and shoulders on soft hinges, sounds, warnings, canopy glass, no AI loadout |
| MiG-21K Koshchei | 1.0.1 | **rear fuselage and fin bend and shake in flight**, engine sounds, warnings, default loadout, AI flies it unarmed, missing hit effects |
| Su-25 Frogfoot | 0.1.4 (its file says 0.1.0) | engine sounds, warnings, default loadout, AI flies it unarmed, missing hit effects |
| Project Wingman Mk.1 | 0.0.4 | rudders on soft hinges, flight sounds, warnings, default loadout, missing hit effects. Its engines need [Mk.1 Fixes](../mk1-fixes) |
| JF-17 Thunder | 1.0.0 with its own Compat 1.21.6 | hits on it make no sound, look like hits on concrete, and scraping along concrete or a building does no damage. Its own 0.35 plugin fixes the rest |
| Multi-Missile | 1.5.0 | heat seekers lose all flare resistance, missing water effects |
| General's GroundEx1 | 1.0.1 | Antlion railgun has no hit effects on ground or concrete, wrong tyre and hull grip, its wreck stops network setup at mission start, floats 0.8 m above the ground while standing still |
| Gunmageddon | 0.0.44, with or without Expansion 1.3.0 | missing hit effects. Its own 0.35 plugin fixes the rest |

## How it works
1. `AssetRenames` redirects renamed game assets while Blueprinter links a mod, for the bundles listed there only.
2. `PrefabRepairs` runs once Blueprinter is done. It fills fields that 0.35 added or renamed, with values borrowed from a
   vanilla aircraft. It only touches empty fields, so an official 0.35 release of a mod is left alone. It also switches
   off the lights that float beside the ADF-11F's Weapon UAV, which are left over from the drone it was copied from.
   Parts whose joint asks for 20 or more solver steps without an anchor get 19: from 20 on, 0.35 makes a sprung hinge and
   reads the number as its stiffness.
3. `WarheadEffects` works for missiles of every mod. When a warhead lacks the explosion for ground, armour or water, the
   game breaks off its detonation and small warheads do no blast damage. It gets another of its own explosions instead,
   and the log names it once (`<missile> lacks explosions for: ...`).
4. `Lifeboats` keeps the lifeboats of Client Effects & Weather to ships that sink. Without it, one also appeared after
   leaving a ship's encyclopedia page.
5. `DestroyedTurrets` stops a turret that was destroyed from choosing a new target when its old one is lost. Without it,
   the Cold War Naval Pack's ships throw errors there, which cut short the loss of that target.
6. `CanopyGlass` makes fogged canopies see-through again from the pilot's seat, in aircraft of every mod.

## What other mods still ask for

Blueprinter's log lists parts that a mod names and 0.35 lacks (`Patch ... unresolved`). These do no harm and are left alone:

| Mod | Missing | Why nothing is missed |
| --- | --- | --- |
| A-55B Evictor 1.0.6, SB-3 Super Buccaneer 1.4.1 | hit, afterburner and gun impact effects, canopy dirt | their own plugins fill them with the game's |
| the same two | `Metal`, on their weapon racks and a seat or the root | their airframes have no such surface at all. With `Metal` on one side only, a rack that touches the airframe would damage it |
| JF-17 | `fighter1_canopy_int` | that pane isn't drawn |
| AH-31 Kukri | canopy dirt and scratches | the canopy repair below adds them |
| Project Wingman Mk.1 | `compass_turbine` | [Mk.1 Fixes](../mk1-fixes) gives its engines a sound |
| ShipPack | the song `Ignus Balls` | a song on the battleships, which a warship can do without |
| FQ-106 Kestrel | the song `BDF Island Theme 3` | [Takeoff Music](../takeoff-music) gives it another |

## Canopies

0.35 changed the shader for the inside of a canopy. The alpha of its colour is now how opaque clear glass is, and the colour
how much it mirrors. The game's own canopies use a dark colour with an alpha of 0.35 or less. Mods made before that left it
at white, so the pilot looks through a bright fog, and the canopy frame shows as a blurry ghost.

| Aircraft | Alpha in the mod's file | From the pilot's seat |
| --- | --- | --- |
| AH-31 Kukri 1.1.1 | 1.00 | fogged |
| J-36 Yulong 0.0.17 | 0.85 | fogged |
| FR-80 Huntsman 0.5.35 | 1.00 | not drawn at all, because this glass faces outwards |

These three are the ones found in the pack. There is no list of names: when the camera enters a cockpit, any canopy with an
alpha above 0.4 gets the colour and haze of the game's SAH-46 Chicane (alpha 0.25), and the game's dirt and crack pictures
where it has none. The mod's own picture stays. Canopies that are already clear aren't touched, so an author's own fix wins.

The log has one line for each canopy it repaired, `Cleared the canopy of ...`, and one for each other aircraft whose cockpit
was entered, `Nothing to clear in ...`.

In `BepInEx/config/tanged123.legacymodcompat.cfg`, `Hide Repaired Glass` draws no glass at all from the pilot's seat in the
aircraft that needed a repair. It is off.

This was a plugin of its own, [Cockpit Glass](../cockpit-glass), which stays in this repository until the pack changes over.
Its setting carries over at the first start. While it is installed, this plugin leaves the canopies to it.

## Covering another mod
- Add its Unity bundle name to `AssetRenames.Bundles`, and any missing asset to `Renamed`.
- Add an `AircraftFix` for each aircraft. `Donor` gives the HUD and warnings, `EngineDonor` the engine sounds if the
  donor has another kind of engine.
- Add the mod's name and version to `CoveredMods` in `src/startup-notices/OutdatedCheck.cs`.

## Build
`dotnet build -c Release "-p:GameDir=<game folder>/"`

`check/run.sh <game folder>` runs the canopy repair on the game's real cockpit code outside the game, with stand-ins for
Unity's materials, and checks that the game's shader still has every property it copies. If the game folder lacks the
shaders, it says so and leaves that out. It needs Mono.

After a launch, `BepInEx/LogOutput.log` has one `Checked <key>` line for each repaired aircraft, missile or mount.
