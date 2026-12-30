# Design rulebook

What makes about a hundred mods feel like one game. Read it before adding or changing anything, and name the rule in the pull
request when you depart from one.

- Each rule has a fixed number that checks, skills and pull requests refer to. A dropped rule's number isn't used again.
- **[check]** marks a rule that a program can test, at least in part. The others need somebody to look. The
  [pack check](../tools/pack-check/README.md) tests most of them and holds the limits, such as how far a price may be from similar units.
- The linked page has the details. If it disagrees with this one about a number, the linked page is right.

**The measure is the game itself.** When a rule doesn't cover something, do what the game does for its nearest unit.

## Feel

**F1. Nothing the game wouldn't have. [check]** A mod or plugin brings no extra keys, screen messages, menus or special steps.
At most it has a plain setting. The one exception: a key for an aircraft's own system that the game has no key for, such as the
SH-52's sonar.
*Good:* the sharper Chicane is an on/off setting. *Bad:* a key to compare it with the original in flight.

**F2. Ordinary weapons behave like the game's.** They use its aiming, guidance, flares and jamming. Only weapons whose behaviour is the
point stay special: superweapons, lasers, drones, torpedoes.
*Good:* a modded R-77 shows the game's own weapon display. *Bad:* "keep the radar on" in the middle of the screen for one mod's R-77.
[Vanilla Weapons](../src/vanilla-weapons/README.md)

**F3. A new mod fills a gap or replaces something.** Name the unit it stands next to and what it does differently. Nothing already in the
pack is removed without the owner's yes.
*Good:* the F-4E gives the cheap MiG-21K an opponent. *Bad:* a second copy of a missile that the pack already has.

**F4. One way to do one thing.** All transports use the game's cargo rules and NOWT's cargo panel.
*Good:* Rapid Dragon boxes are loaded like any other cargo. *Bad:* a transport with its own loading screen.
[Rapid Dragon](../src/rapid-dragon/README.md)

**F5. Fix from outside.** Another author's files stay as they are. Corrections live in our own plugins, with a switch to turn them off.
*Good:* Modpack Balance sets a price when the game loads. *Bad:* an edited copy of the mod's DLL.

## Screens

**S1. Two fonts. [check]** Michroma in capitals for titles, labels, buttons and key names. Saira Semi Condensed for everything that is read.
*Good:* the flight HUD and the hangar share both. *Bad:* a monospaced font for one table.

**S2. One set of colours, buttons, tabs and key caps. [check]** Gold is what is picked or leads on, red is danger, green is done. The way
forward is bottom right, Back is bottom left. Colours of the sides are the game's own. New screens take these from NOWT's shared kit
(`SortieKit.cs`); the RTS mode copies its values.
*Good:* the RTS windows look like NOWT's hangar. *Bad:* a screen that defines its own gold.

**S3. The scene stays visible.** Menus don't darken or blur the world behind them. Text gets a solid strip or box instead.
*Good:* a header strip over the hangar. *Bad:* a black layer over the whole screen.

**S4. Players never drop into another style.** A game or mod feature that needs a menu gets one in NOWT's look, and a mod's own buttons
and bars don't lie over NOWT's screens.
*Good:* NOWT's cargo panel works the game's hidden cargo editor. *Bad:* a mod's button floating over the hangar.

**S5. Important things stand out, routine ones fold together.** The same event is told once.
*Good:* the kill feed counts missile intercepts in one line and keeps aces on top. *Bad:* one line per intercepted missile.

## Icons

**I1. Small: one solid symbol by type. [check]** Lists, the cargo panel and the RTS mode's panels show a vehicle's, gun's or ship's symbol from
Vanilla Markers, which is the unit's `mapIcon`. Aircraft show their own outline, white and all one size. The maps show the game's own pictures.
*Good:* every modded tank has the tank symbol. *Bad:* a ship picture on a black square, or a list that takes `friendlyIcon`.
[Vanilla Markers](../src/vanilla-markers/README.md)

**I2. Large: the outline from above.** The HUD and the spectator view show the unit's own shape in thin, even lines. Parts turn yellow, red and
then dark red as they are hit.
*Good:* a submarine with its own outline. *Bad:* a submarine with a borrowed aircraft's damage picture.

**I3. Markers in the cockpit are the game's. [check]** No unit brings its own HUD marker.
*Good:* the J-20A has the same marker as every other aircraft. *Bad:* a tiny plane in place of the marker.

## Effects and sound

**E1. Explosions are the game's, by yield. [check]** A warhead gets the effect of the game's warhead of that size. The exceptions are listed by
name.
*Good:* a submarine's Kalibr goes off like the game's anti-ship missile. *Bad:* the same missile with a small orange dome and no blast.
[Table of explosions](../src/vanilla-weapons/README.md#explosions)

**E2. Damage shows where it was done.** Units come apart, burn and smoke at the place of the hit, with the game's effects.
*Good:* the Su-25 loses the wing that was hit. *Bad:* a ship close to sinking that looks new.
[Ship Damage](../src/ship-damage/README.md), [Plane Breakup](../src/plane-breakup/README.md)

**E3. The radio stays in the background.** The player never speaks. Aces and mission stories go first, then chatter; missile warnings
wait for nobody. Captions are top left. Lines don't repeat, and a spoken report also shows as an alert or a mark on the map.
*Good:* "base taken" is heard once and marked on the map. *Bad:* the same research line five times in a row.
[Radio Director](../src/radio-director/General/README.md)

**E4. Takeoff music fits the aircraft.** Ace Combat themes suit superplanes, and joke or pop songs suit nobody.
*Good:* the B-1B takes off to a bomber's theme from the game. *Bad:* a parody song. [Takeoff Music](../src/takeoff-music/README.md)

## Looks

**L1. As good as the game's own models.** Every new or updated mod gets a look at its model and paint, next to the game's, in the liveries that
players wear. Weak ones are reworked in our own plugin.
*Good:* round barrels and real wheels for Gunmageddon's guns. *Bad:* a missile in one flat colour beside a detailed jet.

**L2. Detail follows role and age.** Superplanes, stealth missiles and every aircraft whose first ready-made loadout is Stealth
([`ReadyJobs.cs`](../src/modpack-balance/ReadyJobs.cs)) are smooth: no rivets, few thin and faint seams, nearly
even paint, few small stencils. Not blank either, or they look like plastic: a stealth missile shows clear thin seams, four to six
flush hatches a side with pointed or toothed ends, body sections that differ slightly in tone, dark flat sensors and light wear. Everything else keeps its lines and rivets. Cold War
designs may look worn, modern ones cleaner, futuristic ones cleanest.
*Good:* a smooth YF-23 beside a PB-22 that keeps its panel lines. *Bad:* dark seams and rivets all over a superplane.

**L3. No painted names.** Only text that the real one carries, small and faint, and readable on both sides.
*Good:* a small stencil at a hatch. *Bad:* a missile with its name along the body.

**L4. Pictures before a new look.** The owner sees before and after, close and from a normal distance, and says yes before it is installed.
*Good:* one sheet with old and new in the same light. *Bad:* finding out about a new paint in the game.

**L5. The computer flies military paint.** Its aircraft wear camouflage that suits the map, then grey. Show paint is for players and aces.
*Good:* woodland camouflage over forest. *Bad:* an enemy patrol in air show colours. [Livery Pack](../src/livery-pack/README.md)

## Names and nations

**N1. Names follow the game's. [check]** Aircraft: designation, then name ("MR-7 Skua"). Ships: "Dynamo Class Destroyer", or "USS Missouri
(BB-63)" for a single one. Vehicles: chassis, then job ("HLT Radar Truck"). No maker, "LEGACY" or internal keys, and no brackets
but a ship's number. Aircraft names are unique. The game's own names never change.
*Good:* "Ka-50 Black Shark". *Bad:* "Ka50III". The only place to change one is
[`UnitNames.cs`](../src/modpack-balance/UnitNames.cs).

**N2. Real things have real nations, invented ones their story's. [check]** If no text names one, our guess is marked as a guess. The nation
that players see is separate from the one that decides on weapons.
*Good:* the Su-25 is Russian, an Ace Combat jet Belkan. *Bad:* an invented jet listed as American because it looks it.
[Nations](../src/modpack-balance/README.md#the-nation-players-see)

**N3. A nuclear weapon shows its yield in its name.** Written as the game does: "(20kt)", "(1.2Mt)" from 1,000 kt up, "(3x 150kt)" for
several warheads. It is the yield of the blast in the game, not the one in the mod's text. Modpack Balance adds it by itself; only a
missile with several warheads needs a line. The one name of the game's own that gets it is the AIR-2 Genie's.
*Good:* "B61 (340kt)". *Bad:* "3N22 Zircon 250kt", or "380 kt" in the text of a missile that bursts with 0.38 kt.
[`NuclearNames.cs`](../src/modpack-balance/NuclearNames.cs)

## Balance

**B1. Start from the game's prices, then the nearest unit in the pack. [check]** A price is about what a player has earned by that rank in a
default match. Similar aircraft aren't two ranks apart unless the player notices why. The game's own units keep their
numbers, except those listed in the README.
*Good:* the F-35A at rank 4 near the game's Vortex. *Bad:* a light helicopter of rank 0 with a gunship's load.
[Modpack Balance](../src/modpack-balance/README.md)

**B2. No copied leftovers. [check]** Mods are often built from another unit and keep its radar size, range, price or armour. Check each number.
*Good:* the B-52J is as large on radar as it looks. *Bad:* a radar plane with a stealth bomber's radar size.

**B3. One weapon, one set of numbers. [check]** Copies of the same weapon in several mods have one price, range and warhead.
*Good:* a 2000 lb JDAM costs the same on every jet. *Bad:* 2.5M on one and 0.01M on the next.

**B4. Strong things can be answered.** Rank 7 is for superplanes and the few that match them. Superweapons are rare, announced and beatable.
*Good:* Stonehenge warns twice and can't see low flyers. *Bad:* a ship that fires a hypersonic missile every half second.

**B5. Newer beats older.** The game's own designs are the most futuristic, so real Cold War ones cost less and do less.
*Good:* a Leopard 1A5 is cheaper than the game's tanks. *Bad:* a radar on a 1960s fighter that sees further than a modern jet's.

## Loadouts

**W1. A proper arsenal for every armed unit. [check]** Enough weapons to choose from, and only ones that fit its nation, strength and role. Real
jets carry their real weapons, and the game's own weapons stay available. Only the F-4E and MiG-21K, cheap old jets of rank 1, go without
the Scimitar and the heavy missiles, and nothing is offered that doesn't fit a bay. No empty stations or empty first loadout.
*Good:* the F-16XL has real Sidewinders. *Bad:* 170 choices in one bay. [Loadout rules](../src/modpack-balance/README.md#loadouts)

**W2. Super weapons stay with bombers and superplanes. [check]** Anti-submarine weapons stay with those who hunt submarines.
*Good:* torpedoes on a patrol plane. *Bad:* a nuclear depth bomb on a fighter's wingtip.

**W3. Ready to go. [check]** Each armed aircraft and transport has one to six ready-made loadouts. The first is what it is best at or was made for: a
transport starts with cargo, a radar plane as AWACS. A loadout carries what its name says, below the maximum takeoff weight.
*Good:* "Cruise missiles" with cruise missiles. *Bad:* the same with 440 glide bombs.

**W4. Stealth means bays only, and comes first on stealth aircraft. [check]** An aircraft's own weapons come before shared ones.
*Good:* the YF-23 starts with nothing under its wings. *Bad:* a "Stealth" loadout with a pod outside.

**W5. Every weapon can be judged in the hangar.** It has a picture, a description, its real blast and a type.
*Good:* a tail hook with a sentence on what it is for. *Bad:* an empty box.

**W6. Spare rounds follow the load.** The aim is about two full loads. Listed exceptions, such as the Mjolnir with one and no spares, stay.
*Good:* 2 torpedoes and 4 spares. *Bad:* 2 torpedoes and 32 spares.

## The computer's side

**A1. The computer uses the new content too. [check]** Every aircraft, vehicle and ship has an AI rule: common, rare, aces only or
players only. Ordinary pilots fly a wide mix that grows during a match. Superplanes and superweapons are for aces, and in the RTS mode
for late research.
*Good:* a B-1B late in a long war. *Bad:* a superplane on a routine patrol, or a helicopter that the AI can't fly.

**A2. The same rules for the computer and the player.** It takes its loadouts, airfields and prices from the plugin that owns them, never from
a copied list.
*Good:* the RTS mode asks Equalizer which ships a side may buy. *Bad:* a second list that misses the newest jet.

**A3. Aircraft start where they fit. [check]** The runway and hangar are large enough, only naval aircraft use ships, helicopters use helipads.
*Good:* the B-52J in a large hangar. *Bad:* a 640 t transport from a 1,199 m strip. [Airfield Limits](../src/airfield-limits/README.md)

**A4. Missions choose their aircraft. [check]** A story mission offers a short list that suits it and leaves out the rest. Only the test range has
everything.
*Good:* a new jet's key is on the missions' ban list from the start. *Bad:* an F-16M for sale in a mission that didn't plan for it.
[Missions](../missions/README.md)

## Speed and safety

**P1. A frame costs nothing extra.** No searches through the whole scene (11 to 17 ms each) in flight. Slow first-time work runs while
the mission loads.
*Good:* a bomber's shapes are ready before it appears. *Bad:* a search for a menu twice a second.

**P2. Memory is saved by compressing, not by loading late. [check]** Large pictures are compressed with a small loss. Load time and memory are
measured with every group of mods. A mod that adds more than 2 seconds of loading or 0.3 GB of memory is slimmed down, or the owner sees
the cost first.
*Good:* the F-4E's pictures went from 447 to 32 MB. *Bad:* textures that arrive after the aircraft does.

**P3. A fault stays small.** Start-up code of a plugin catches its own errors, says so in the log and leaves the game's version in place. It
waits until the mod loader is ready before it looks for modded units.
*Good:* "The J-36 keeps its own skin" in the log. *Bad:* one vehicle that stops the start before the menu.

**P4. Install so that it can be undone.** Only with the game closed: back up, copy, compare checksums, keep an undo script. Large or risky mods go in
alone. After the next start, read the log before calling it done.
*Good:* "installed, not seen yet". *Bad:* "fixed" before anybody has started the game.

**P5. Only our own work goes public. [check]** No other author's files, no names of people, no paths on somebody's PC.
*Good:* the script that repaints a model. *Bad:* the repainted model. [Contributing](../CONTRIBUTING.md)
