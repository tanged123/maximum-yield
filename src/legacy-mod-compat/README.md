# Legacy Mod Compat

Makes Blueprinter mods built for Nuclear Option 0.34 work on 0.35. The authors' files stay unmodified.

| Mod | Version | What breaks on 0.35 without this plugin |
|---|---|---|
| NO_1509 ShipPack | 0.2.1 | ships cannot rearm, missing hit effects, **a blast beside a battleship hits two of its turrets again in every frame and misses other things nearby** |
| KR-33 Agni | 1.0.2 | engine sounds, warnings, default loadout |
| FQ-106 Kestrel | 2.4.0 | engine sounds, warnings, default loadout |
| A-10E Thunderbolt II | 1.0.0 | engine sounds, warnings, default loadout, AI flies it unarmed, **radar warnings break detection for the whole battle** |
| AH-31 Kukri | 1.1.1 | **no engine power**, tail rotor, bays and shoulders on soft hinges, sounds, warnings, canopy glass, no AI loadout |
| MiG-21K Koshchei | 1.0.1 | **rear fuselage and fin bend and shake in flight**, engine sounds, warnings, default loadout, AI flies it unarmed, missing hit effects |
| Su-25 Frogfoot | 0.1.4 (its file says 0.1.0) | engine sounds, warnings, default loadout, AI flies it unarmed, missing hit effects |
| Project Wingman Mk.1 | 0.0.4 | **the camera stays behind when a player spawns in it**, rudders on soft hinges, flight sounds, warnings, default loadout, missing hit effects. Its engines need [Mk.1 Fixes](../mk1-fixes) |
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
6. `MissingWarningLights` switches the terrain warning on the cockpit glass off in an aircraft that has no cockpit warning
   lights, such as the Mk.1. Without it, the game gives up half way through handing the aircraft to the player, and the
   camera stays behind. The log says `<aircraft> has no cockpit warning lights`.
7. `HiddenGunPod` keeps the 30 mm pod that the XFA-33B Fenrir's built-in cannons are made of out of sight. Without it, the
   pod hung below the hull once the loadout had been changed and the view had left the cockpit.
8. `OrlanHull` keeps the Cold War Naval Pack's ships on the game's destroyer. The pack takes the hull whose length fits best,
   which for the Orlan became the Atlas Class Arsenal Ship of Baanish Industries 0.2.0, magazines that blow up included.
   The log says `A Cold War Naval Pack ship keeps the game's hull instead of ...`.
9. `CanopyGlass` makes fogged canopies see-through again from the pilot's seat, in aircraft of every mod. It
   also takes the dark disc out of cockpits whose glass was drawn twice.
10. `MetalSkin` makes modded aircraft look and sound like metal when hit, and lets four of them be damaged by scraping.
11. `WingVapour` and `DragonVapour` make the vapour over the wings of the JF-17 (0.35 Compat 1.21.6) and the J-20A (0.1.3) show speed: thin
   streaks that hug the wing, rush backwards and vanish within about a tenth of a second (`VapourStreaks`). The JF-17's mod draws two domed
   sheets above each wing, which look like stacked plates from the side. They are no longer drawn, and `WingCloud` fills the same space. The
   J-20A's mod fills it with round puffs that hardly move, and its particles are only reshaped. How strong the vapour is stays up to each mod
   (G load or angle of attack, speed, damage). The JF-17's is dim at night, the J-20A's takes the scene's light. The JF-17's root streaks and all wingtip trails
   stay the mods'. The log says `The JF-17's wing vapour streams backwards` and `The J-20A's wing vapour streams backwards`.

## What other mods still ask for

Blueprinter's log lists parts that a mod names and 0.35 lacks (`Patch ... unresolved`). These do no harm and are left alone:

| Mod | Missing | Why nothing is missed |
| --- | --- | --- |
| A-55B Evictor 1.0.6, SB-3 Super Buccaneer 1.4.1 | hit, afterburner and gun impact effects, canopy dirt | their own plugins fill them with the game's |
| the same two | `Metal`, on their weapon racks and a seat or the root | their airframes have no such surface at all (see below). With `Metal` on one side only, a rack that touches the airframe would damage it |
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

The MiG-21K had another fault: a large dark disc with straight edges in the middle of the view. Two cameras draw the view from
the seat. The cockpit camera draws the layers `Cockpit` and `CockpitAndExternal`, the main camera everything but `Cockpit`, and
nothing nearer than 0.2 m. The game's planes have the inside of their glass on `Cockpit`, the MiG-21K has it on
`CockpitAndExternal`. So its glass was drawn twice, and the main camera's copy was cut off at 0.2 m, which is the disc's edge.
Any canopy like that is moved to `Cockpit`, and the log says `The canopy of ... was drawn twice, now once`.

In `BepInEx/config/tanged123.legacymodcompat.cfg`, `Hide Repaired Glass` draws no glass at all from the pilot's seat in the
aircraft that needed a repair. It is off.

This was a plugin of its own, Cockpit Glass. Its setting carries over at the first start. While it is still installed, this plugin
leaves the canopies to it.

## Metal airframes

The game tells metal from concrete by the physics material of what was hit: `Metal` on its aircraft, none on concrete and
buildings. It also does no damage between two equal materials. The airframes of ten modded aircraft have no material, so bullets
threw concrete dust from them, and scraping along a runway or a building didn't hurt them.

- **Look**: when a bullet asks what it hit, any aircraft part without a material counts as metal. This applies to every mod.
- **Sound**: aircraft parts without a hit sound get the one of the game's FS-12 Revoker. The Little Owl, Courier and Bastion had none
  at all. The game's own Ibis has none either and is left alone.
- **Scraping**: only for aircraft that clear the runway about as well as the game's own, so that computer pilots don't start
  dying on ordinary take-offs and landings. They count as metal only against the ground and buildings, never against their own racks
  and bombs, which have no material either.

The clearances below were measured from the files, for parts that take damage from impacts, with the wheels down and the springs pressed
by 40%: the gap below the aircraft, and how far it can raise its nose or bank before a part touches. An aircraft passes if it is no
worse than the worst of eleven of the game's own in any of the three.

| Aircraft | Gap | Nose up | Bank | Scraping damage |
| --- | --- | --- | --- | --- |
| Worst of the game's own | 0.60 m | 9.6° | 10.4° | |
| A-55B Evictor 1.0.5 | 1.16 m | never | never | yes. Its author made only the middle of the hull sensitive |
| SB-3 Super Buccaneer 1.4.1 | 0.83 m | 22.7° | 19.0° | yes |
| JFD-28 Courier 0.3.0 | 2.46 m | 18.6° | 16.8° | yes |
| BG-280 Bastion 0.3.0 | 2.45 m | 18.6° | 16.8° | yes |
| F-99 Shrike 1.1.8 | 0.50 m | 13.2° | 36.8° | no |
| FR-80 Huntsman 0.5.35 | 0.56 m | 8.6° | 8.6° | no |
| MRB-100 Centurion 0.5.3 | 0.31 m | 5.5° | 7.9° | no |
| SB-150 Praetor | none | none | 11.1° | no, its wheel fairings reach below the wheels |
| P220 Primrose | 0.22 m | 6.8° | 5.9° | no, only some of its parts lack the material |
| AH-16N Little Owl 1.0.6 | 0.05 m | 7.5° | 51.7° | no, it lands on its skids |

To let another aircraft be damaged, add its key to `Scrapes` in `MetalSkin.cs`.

## Covering another mod
- Add its Unity bundle name to `AssetRenames.Bundles`, and any missing asset to `Renamed`.
- Add an `AircraftFix` for each aircraft. `Donor` gives the HUD and warnings, `EngineDonor` the engine sounds if the
  donor has another kind of engine.
- Add the mod's name and version to `CoveredMods` in `src/startup-notices/OutdatedCheck.cs`.

## Build
`dotnet build -c Release "-p:GameDir=<game folder>/"`

`check/run.sh <game folder>` runs the canopy repair, the metal airframes, the missing warning lights and a hit on a battleship's turret on the game's real code outside the game, with stand-ins for
Unity's materials, and checks that the game's shader still has every property it copies. If the game folder lacks the
shaders, it says so and leaves that out. It needs Mono.

After a launch, `BepInEx/LogOutput.log` has one `Checked <key>` line for each repaired aircraft, missile or mount,
and `<key>: the game's hit sound on N parts that had none` when such an aircraft first appears.
