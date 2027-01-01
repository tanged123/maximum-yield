# Ace Tiers

NO Aces High gives every squadron a tier from 1 to 3, but uses it only for how well the pilots fly. Jet and weapons
are picked at random. This plugin (`BepInEx/plugins/AceTiers/AceTiers.dll`) makes the tier decide those too. It does
not change NO Aces High's own file.

| Tier | Jets | Weapons |
| --- | --- | --- |
| 1 | Ordinary fighters: F-16M, F-16XL, F-15D, KR-33, Rafale M, Su-33M, FS-12, JF-17, F-99, MiG-29, MiG-29SMT, MiG-21K, F-4E | At most 6 ordinary missiles. The best ones (AAM-36, AIM-120D, PL-15E and so on) are held back. |
| 2 | Advanced and elite jets: FS-20, FS-20C, F-15EX, F-15E, Su-34, Su-35S, MiG-31B, KR-44, FS-3, Su-57, KR-67, KR-67B, KR-67-X2, F-22E, YF-23, F-35A, J-20, FS-41, Shinden II, J-36 | At most 12 of the best missiles below 5 million each |
| 3 | Superplanes: CFA-44, XFA-27, ADF-01, ADFX-02, X-02S, XFA-33B, ADA-01B, ADF-11F, FR-88 | The leader (both in a named pair) has its jet's super weapons (lasers, railguns, ADMM, MSTM, the ADF-11F's Weapon UAVs). Everyone has up to 16 missiles, AAM-I and Darkfire included. |

Nuclear weapons and UAV-45 drones are never picked. The jet tiers follow Modpack Balance (`tier` in `units/aircraft.toml`), and the
weapons are the ones that the hangar would offer, so its limits hold here as well.

## Which tier comes when

| Squadron of the mission | Tier 1 | Tier 2 | Tier 3 |
| --- | --- | --- | --- |
| First | 75% | 25% | never |
| Second | 35% | 50% | 15% |
| Third | 10% | 55% | 35% |
| Later | never | 40% | 60% |

- "Never" for the first holds for hand-made and returning squadrons too. A squadron you call yourself always comes.
- The last four jets are not used again until the others have had their turn.
- The named squadrons below are meant to be rare. How often one comes is NO Aces High's `HandmadeSquadronChance`: 0.13 makes them
  about one in ten in a mission with four squadrons, since none comes first. All others are generated, tier 3 ones included.
- A squadron that returns keeps its jet, unless it has moved up a tier.
- Hand-made squadrons keep their own jets, and are armed by the tier of the jet. Our own (folders ending in `-modded`) choose
  freely among the jets they list and are armed as tier 3 whatever they fly. In a pair both pilots carry super weapons.
- Attack missions keep NO Aces High's choice of bombs and anti-radar missiles.
- An attacker that has used up its ground weapons stays and fights while it has two air-to-air missiles or more
  (`Attackers Fight On`). NO Aces High sends it home at once. Bombers and the aircraft of a convoy still go.
- An ace that reaches the map's edge has left. NO Aces High takes it for shot down, and the radio mourns it.

- The J-36, ADA-01B and ADF-11F are in the lists for their weapons only. They aren't ticked in NO Aces High, so only
  named squadrons fly them.

Lists, limits and switches are in `BepInEx/config/tanged123.acetiers.cfg`. A new jet needs its key there and has to be
ticked in NO Aces High. For each launch, `LogOutput.log` says which tier, jet and weapons were picked.

If a new version of NO Aces High changes the parts that this uses, the log says so and the squadrons are as its author
made them.

## Named squadrons

`squadrons/` holds the hand-made squadrons, one folder each. They go into `BepInEx/config/NOAcesHigh/Squadrons`. All are tier 3,
so none of them comes first in a mission. Their pilots are better than the tier's usual 2.5: leaders have a `skill` of 2.8 to 3.2.
A squadron wins by better jets or by more of them. In flights of six and more the wingmen have 2.0 to 2.3, to make up for the number.

| Squadron | Leader | Others | How they fight |
| --- | --- | --- | --- |
| Cathedral | ADF-11F Raven with laser and two Weapon UAVs | One more Raven, four FQ-106 Kestrels | Machines that fire in one timed salvo |
| Leviathan | SB-150 Praetor bomber | Two EA-36, four FQ-106 Kestrels | Its two lasers shoot down missiles. The rest is escort: down the Praetor and they are beaten. |
| Black Meridian | FR-80 Huntsman | One more FR-80, two MiG-31B | High and fast, with very long shots fired together |
| Jade Court | J-36 | One more J-36, two J-20 | Stealth jets that share their targets |
| Pale Riders | X-02S | CFA-44, ADFX-02, XFA-27 | Four different superplanes |
| Saint Elmo | ADA-01B with laser | Two Shinden II | The wingmen keep you busy while the laser lines up |
| Umbra Solis | XFA-33B | Three FS-41 | |
| Grey Wolves | One of XFA-33B, XFA-27, CFA-44 | The same jet, two of them | |
| Vermilion Team | One of ADF-01, ADFX-02, XFA-27 | The same jet, three of them | Timed salvos |
| MISTER X | X-02S | Alone | |
| Archer | FR-88 Peregrine with lasers and micromissiles | Four FR-80 Huntsman | The hardest: skilled pilots who fire together. They wear their own paint: the Peregrine's "Archer" and the Livery Pack's `MY_FR80_Archer`. Without the [Peregrine](../peregrine) installed it does not fly. |
| Lamplighters | ADFX-02 Morgan | YF-23, two Su-57 | Old friends in new jets. They stay together. |
| Harbour Watch | CFA-44 Nosferatu | Three F-22E, four Su-33M | A wall of eight, all from carriers |
| Even Odds | ADF-01 Falken | XFA-27 Scarface | Two bosses, both with super weapons |
| Switchboard | EA-36 with its jamming field | Three FS-41 | High and fast, with long shots |
| Rookery | C-31F mothership | One more C-31F, two Bastions | Four motherships with 28 drones. See [Motherships](#motherships). |

Switchboard's leader isn't an E-9, which carries no weapons: NO Aces High sends an ace home that has none left.

Each has its own radio lines, conversations and emblem. In the ten that aren't from NO Aces High (Archer, Black Meridian, Even Odds,
Harbour Watch, Jade Court, Lamplighters, Pale Riders, Rookery, Saint Elmo and Switchboard) every pilot has their own lines, and the mod's general ones are switched off (`radio`). So a line that is added or
changed there stays text only until it is recorded.

Six of them are copies of NO Aces High's own squadrons. The originals stay switched off in its settings
(`ExcludedSquadrons`). After an update of the mod, compare the copies with its new files. Pilots with weapons written
in the file keep those; the others get theirs by the rules above.

### Motherships

An ace's C-31F or Bastion with drones in its bays is flown by the pilot that the C-75 Mothership mod has for computer-flown carriers.
That one works for the front line, so the plugin adds what a squadron needs:

- They circle 32 km short of the squadron's target, inside the map and 400 m above each other, and launch once it is within 65 km.
- At most 24 drones are out at once ("Most Drones At Once" in the settings, 4 to 32), shared between the motherships that are left. Below
  30 frames per second it is 12. The rest of the drones follow as places get free.
- Up to eight drones go for the squadron's target together. The others stay with their mothership or pick their own.
- A mothership fights on when it is damaged. It leaves the map when its drones are used up or its fuel is low.
- When a mothership is shot down, its drones break off and land where they can.

This needs C-75 Mothership and [Drone Orders](../drone-orders) 1.2.1 or newer. Without them a squadron with motherships brings no drones, and the log
says so. In multiplayer only the host decides.

### Intros

A squadron with an `intro.json` beside its `squadron.json` has an intro of its own: shots cut to the beat of its theme, its pilots by
name, a radio line, and a card with its emblem. NO Aces High still decides when it is safe to show it, slows the game down, ends it when
a missile comes and lets the player skip it. Everything in it is the real flight, seen by another camera.

Every other squadron gets one of the intros in the folder `intros`, which are built into the plugin: two for a single jet, two for a pair
and four for three jets or more, never the same one twice in a row. So does a squadron that comes without a pilot its file names. They have
the same cards, camera and flying, and the mod's own opening line comes after them. In multiplayer, for helicopters, and with "Own Intros"
off, it is one of the mod's intros.

| Entry | Meaning |
| --- | --- |
| `beat`, `firstBeat` | Seconds between the beats the shots are cut to, and where in `theme.ogg` the first one is |
| `shots` | One after the other, at most 16 seconds together |
| `card` | When the squadron's card comes. It needs three seconds. |
| `radio` | `at`, `pilot`, `text`: lines of the squadron's script, so that they have a recording. They are left out when the squadron comes back or helps a friend. |
| `moves` | What the jets fly meanwhile, see below |
| `spacing` | How close the flight draws up, as a part of the formation's own distances: 0.3 to 1, 1 without it. Never closer than 1.7 times the size of the jets. |
| `scramjets` | `pilot`, `at`: when an FR-88 Peregrine has its scramjets lit |
| `flight` | Only in the folder `intros`: the fewest and the most jets it is for. Its pilots are `#1` for the leader, `#2` and so on. |
| `entrance` | `kind` (`bombburst`, `peeloff` or `vertical`) and `at`: a manoeuvre of NO Aces High that the jets fly, in place of `moves` |

All times are in beats. A shot has these entries:

| Entry | Meaning |
| --- | --- |
| `beats` | How long it is |
| `pilot` | Whom it follows. Without it: the whole flight. |
| `name` | `true` shows the pilot's card |
| `from`, `to` | Where the camera is at the start and at the end: right, up and ahead of the jet. 1 is the jet's length, or the radius of the flight. |
| `look`, `lookTo` | What it looks at, counted the same way. Look below the jet to keep it above the card. |
| `view`, `tilt` | Angle of view, and roll in degrees (to the right when positive), at the start and at the end |
| `pace` | How fast the game runs, as a multiple of the player's slow motion, 0.5 to 2. Turns need about 1.6 to be seen; a face-on shot likes less. |
| `stays` | `true`: the camera stands in the air and the jet flies past, closest halfway through. Keep it well to the side, or let the shot end before the jet is overhead: a camera under the jet has to spin round. |

A move has these entries. The flight flies it as one: the first pilot of the move steers, and the others copy the turn and keep their places
beside that jet. They use the controls that the mod has for its own manoeuvres, and a small push holds the places, because different jets don't
accelerate alike. Give each shot one thing that happens: hold the formation long enough to be seen, turn together, then break apart. A jet
that comes too close to another one, or below 500 m, goes back to the mod's own flying.

| Entry | Meaning |
| --- | --- |
| `at`, `until` | When it begins and ends. Of two at the same time, the one that began last counts. |
| `pilots` | Who flies it. Without it: everyone. |
| `turn`, `climb` | The course to take, in degrees to the right of where the flight was heading at first, and up |
| `outward` | `true`: `turn` counts away from the leader, to the right for a jet on the right and to the left for one on the left. If the leader breaks as well, away from their middle. |
| `delay` | Beats between one jet and the next, for a wave: it starts on the side the flight turns to, or in the order of `pilots`. Those who break `outward` go two by two, the outermost first. |
| `scissors` | Two pilots roll round each other this many times, always on opposite sides, in place of a course |
| `g` | How hard they pull at most, 1 to 9. The more, the further they bank. |
| `rolls` | Rolls all the way round, to the right when positive, in place of a course. One needs about two seconds of the game's time. |

The camera keeps itself level. Seen from almost straight above or below there is no horizon, so the jet's nose is at the top there. When the jets
turn or close up, the camera follows with a delay instead of swinging with them.

The card's letters are [Archivo Black](https://github.com/Omnibus-Type/ArchivoBlack), under the SIL Open Font License (`fonts/OFL-ArchivoBlack.txt`). They are drawn with TextMeshPro on a canvas
of the plugin's own, because Unity's older `GUI` text can't use a font that comes with a plugin. A soft dark edge keeps them readable over clouds.

### Emblems

Every named squadron has an `emblem.png`, a sewn patch. How they are made: [emblems](emblems).

Squadrons without a file, which NO Aces High makes up, get a badge from the mod: one of 56 figures, picked by the squadron's name, on a flat
ground. Ace Tiers sews that figure, in the squadron's colours, into a patch like the others, with stitched cloth, a thick border and the name.
The same name gives the same patch. It takes the place of the badge inside the mod, so its cards, the paint of the jets and other mods show
it too. It is drawn beside the game, once for each squadron. `Sewn Emblems` in the settings turns it off.

The jets of these squadrons are painted to match. NO Aces High still picks the pattern, the trims and the places. The plugin
swaps a camouflage whose colours clash with the patch for another of the mod's own, takes the colours of fins and bands from the
patch, and paints the squadron's figure on the tail in place of the whole patch, a little faded and chipped. Jets whose own mod
fixes their paint only get the figure. Named squadrons keep the paint that their file asks for.

The patch's shape follows the ground the mod had picked: disc, scalloped disc, shield, arch, octagon or square. Its lettering is one of eight
fonts, picked by the name too. Names in letters that the fonts lack are left out.

NO Aces High paints the one livery sheet that the game's own aircraft have. Some mods build their jets in other ways, and the plugin finds
those by itself, when the first ace of a flight appears in one:

| What the mod does | Jets known for it | Without the plugin |
| --- | --- | --- |
| Hides the aircraft it was made from once it flies | KR-44, F-35A | The hidden one is painted, and the emblems hang in the air |
| Has a skin without the game's liveries | X-02S, CFA-44, Su-35S, JF-17 | Emblems only |
| Has a second sheet, for the wings | KR-67-X2 | The wings keep the mod's paint |
| Lays its own paint over each surface | Su-34 | Emblems only |

For the first three the plugin shows NO Aces High the parts that can be seen, with all their sheets on one, and puts the paint it makes on
them. Of the mod's own paint only the panel lines stay. Bays, rails, nozzles, the cockpit and small parts keep theirs. For the last it lays the
squadron's paint over the mod's, again after each hit. The log names every such jet and the number of surfaces.

Aces arrive farther away than 15 km, where NO_Optimisation switches off every part of an aircraft. The plugin has it switch the jet on for
the moment in which it looks at the skin.

Some jets, our own among them, show a simpler shape from afar. NO Aces High looks for the parts of an emblem by the name of the close-up
shape, and paints by those names too. So a jet that arrives far away would get no emblems, and on the F-15s, where every shape changes, no
paint either. The plugin tells it each part's shape of the moment, for each jet of a flight by itself.

An intro waits until the jets are painted, but by itself no longer than five seconds. Painting can take seven in a large battle, and the jets
then changed colour in front of the camera. The plugin lets it wait for 15.

NO Aces High measures a kind of jet the first time an ace flies it, which can take half a minute, and the ace flies without paint and emblem
until then. While a mission runs, the plugin has it measure the jets of the tiers that it doesn't know yet, one after the other. That is needed once.
The first three kinds above are measured again when their first ace flies, because only a flying one shows what can be seen. Painting takes about three seconds each time.

### Music

NO Aces High plays three files from a squadron's `music` folder: `intro.ogg` when it is called in, `theme.ogg` in a loop during the fight
and `outro.ogg` when it is beaten. Only the hunted side hears them. The files are too big for this repository and come with the pack.
All are cut from tracks by Scott Buckley (www.scottbuckley.com.au), released under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changes: a ten second lead-in, a loop (for Archer from three parts) and an ending were cut out, with fades
and even loudness.

Squadrons that the mod makes up have no folder. They fight to one of the themes in `themes/themes.json`, four for each tier. A tier plays
all of its themes before one comes again, and the squadron's intro keeps to the beat. The files are looked for in the folder `themes` beside the plugin, in a folder
of the theme's name; a theme without files is left out. Music in the mod's own `Music` folder goes first.

| Theme | Tier | Track |
| --- | --- | --- |
| Pariah | 1 | [Pariah](https://www.scottbuckley.com.au/library/pariah/) |
| Simulacra | 1 | [Simulacra](https://www.scottbuckley.com.au/library/simulacra/) |
| Honour Among Thieves | 1 | [Honour Among Thieves](https://www.scottbuckley.com.au/library/honour-among-thieves/) |
| Electric Dreams | 1 | [Electric Dreams](https://www.scottbuckley.com.au/library/electric-dreams/) |
| Vanguard | 2 | [Vanguard](https://www.scottbuckley.com.au/library/vanguard/) |
| Nightfall | 2 | [Nightfall](https://www.scottbuckley.com.au/library/nightfall/) |
| Neon | 2 | [Neon](https://www.scottbuckley.com.au/library/neon/) |
| Soldier of Fortune | 2 | [Soldier of Fortune](https://www.scottbuckley.com.au/library/soldier-of-fortune/) |
| Ambush | 3 | [Ambush](https://www.scottbuckley.com.au/library/ambush/) |
| Vengeance | 3 | [Vengeance](https://www.scottbuckley.com.au/library/vengeance/) |
| Supernova | 3 | [Supernova](https://www.scottbuckley.com.au/library/supernova/) |
| Parasite | 3 | [Parasite](https://www.scottbuckley.com.au/library/parasite/) |

| Squadron | Track |
| --- | --- |
| Archer | [Pursuit](https://www.scottbuckley.com.au/library/pursuit/) |
| Black Meridian | [Escape Velocity](https://www.scottbuckley.com.au/library/escape-velocity/) |
| Cathedral | [Machina](https://www.scottbuckley.com.au/library/machina/) |
| Even Odds | [Race the Sun](https://www.scottbuckley.com.au/library/race-the-sun/) |
| Grey Wolves | [Titan](https://www.scottbuckley.com.au/library/titan/) |
| Harbour Watch | [Three Sheets to the Wind](https://www.scottbuckley.com.au/library/three-sheets-to-the-wind/) |
| Jade Court | [Red](https://www.scottbuckley.com.au/library/red/) |
| Lamplighters | [Last and First Light](https://www.scottbuckley.com.au/library/last-and-first-light/) |
| Leviathan | [Juggernaut](https://www.scottbuckley.com.au/library/juggernaut/) |
| MISTER X | [Omega](https://www.scottbuckley.com.au/library/omega/) |
| Pale Riders | [Terminus](https://www.scottbuckley.com.au/library/terminus/) |
| Rookery | [Goliath](https://www.scottbuckley.com.au/library/goliath/) |
| Saint Elmo | [Ignis](https://www.scottbuckley.com.au/library/ignis/) |
| Switchboard | [Hour of the Witch](https://www.scottbuckley.com.au/library/hour-of-the-witch/) |
| Umbra Solis | [Signal to Noise](https://www.scottbuckley.com.au/library/signal-to-noise/) |
| Vermilion Team | [Legionnaire (2022 Remaster)](https://www.scottbuckley.com.au/library/legionnaire-2022/) |

## Where squadrons appear

NO Aces High puts a squadron 60 km from the player it hunts, towards its own nearest airbase. On a map 82 km across that is mostly
outside the map, and for a player who has left the map it is far outside. The plugin leaves a place inside the map alone and moves
any other to the inner edge, 5 km from the border:

- at least 35 km from every player of the hunted side, and out of reach of its ships and air defences, as far as the map has room,
- at about the distance and from the side that the mod had chosen,
- for a player outside the map, at the edge facing them.

This counts for squadrons that come by themselves, that a mission, the test range or a commander calls, and for friendly aces. In
multiplayer only the host needs it. Launches from NO Aces High's own test menu at a fixed distance stay as they are. The log says
"Aces arrive inside the map" with the distance when it moved one.

## When the player leaves the map

NO Aces High chases its target to any distance, so aces could be led away and lost. With the plugin they stay in play:

- The map and 10 km past its border belong to the fight. Within 35 km of an ace, about a missile shot, somebody further out is still
  attacked.
- When the squadron's target is further away than that, it goes for others of that side who are in play, players first.
- With nobody left it circles inside the border nearest to its target, clear of ships and air defences, and attacks when somebody
  comes back. It still leaves when fuel runs low or after the mod's own 15 minutes.
- An ace more than 10 km outside turns back until it is in the map again. With somebody closer than 10 km it fights on up to 20 km.

Convoys and their escorts keep their own course. The log says "turns back at the map's border" once for each squadron, and "its target has
left the map, so it goes for" with the new one. In multiplayer only the host needs it.

## Hard manoeuvres

In NO Aces High's own manoeuvres (pulling up from the ground, breaking from a missile, the hunt) the mod moves the control surfaces
itself. From about 1,030 km/h on it stops easing off with speed. Strong controls then answer more than was asked for and are steered
back too hard. The XFA-33B Fenrir swung to 28 and 40 g that way with 5 g asked for, and lost its wings.

From 720 km/h on, and fully from 860, the plugin steers instead. It asks for the same turn with the same g limit:

- Macmillan jets have a flight computer that knows their controls. It gets the turn and flies it.
- All others are steered directly, but easing off at every speed, with a trim that holds the pull.

Formations, intros, the game's own AI and the player's aircraft are not touched. The log names each type once: "its own flight
computer flies an ace's hard manoeuvres" or "an ace's hard manoeuvres are steered gently at speed".

## For missions

A mission can call a named squadron when its story needs it. It asks through the unique names of its objectives:

| Name | What happens | The objective is done |
| --- | --- | --- |
| `Aces: Archer` | Archer comes for the objective's side, with intro and music, once a player of that side is in the air | when the fight is over: all shot down, or the rest left |
| `Allied aces: Lamplighters` | The Lamplighters help against the squadron that is up | as soon as they are on their way, or at once when nobody is up |
| `Ace down: Archer 1` | nothing | when the pilot with that callsign is shot down |
| `Aces left: Archer 2` | nothing | when at most two of Archer are left; pilots that flew home still count |

Squadrons are named as in the field `squadron` of their file. Use hidden objectives of the type "Wait Seconds" for this, with a time
long enough for the whole fight (1800 is good): the time still moves the mission on when this plugin is missing. A squadron that isn't
there, or can't be launched after three tries, is given up and its objective is done, so a mission never gets stuck.

A mission with an `Aces: ` objective gets no other squadrons, neither by threat nor by chance. In multiplayer only the host calls them. Aces leave
when fuel or missiles run out, 15 minutes at the latest, so a mission shouldn't count on every one being shot down.

## For other mods

`Encounters.DebugSpawnNow` with a new `SquadronDef` that has only `Tier` set calls a random squadron of that tier.
With `Aircraft` set as well, that jet is used and only the weapons follow the tier. NOWT's test range does this.

## Check

`check/rules` tests the rules, the places where squadrons appear, the sewing of emblems and the pull of a model jet without the game and runs in CI:

```
dotnet run --project src/ace-tiers/check/rules
```

`check/squadrons.py` checks the squadron files, also in CI. Give it `BepInEx/ModpackBalance-loadouts.txt` to check their
aircraft, stations and weapons too.

`check/game/run.sh <game folder>` runs the built plugin against the installed NO Aces High, with Unity replaced by
stand-ins, lets the mod itself decide whether an attacker leaves, has it read our squadron files and all intros, and has it make emblems for squadrons without one (left in the work folder's `emblems`). With C-75 Mothership and Drone Orders in the game folder it also flies a squadron of
four motherships through launch, swarm and withdrawal. Run it after every update of that mod. It cannot show how well the AI flies a jet or uses a super weapon.
