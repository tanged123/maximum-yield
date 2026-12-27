# Ace Tiers

NO Aces High gives every squadron a tier from 1 to 3, but uses it only for how well the pilots fly. Jet and weapons
are picked at random. This plugin (`BepInEx/plugins/AceTiers/AceTiers.dll`) makes the tier decide those too. It does
not change NO Aces High's own file.

| Tier | Jets | Weapons |
| --- | --- | --- |
| 1 | Ordinary fighters: F-16M, F-16XL, F-15D, KR-33, Rafale M, Su-33M, FS-12, JF-17, F-99, MiG-29, MiG-29SMT, MiG-21K, F-4E | At most 6 ordinary missiles. The best ones (AAM-36, AIM-120D, PL-15E and so on) are held back. |
| 2 | Advanced and elite jets: FS-20, FS-20C, F-15EX, F-15E, Su-34, Su-35S, MiG-31B, KR-44, FS-3, Su-57, KR-67, KR-67B, KR-67-X2, F-22E, YF-23, F-35A, J-20, FS-41, Shinden II, J-36 | At most 12 of the best missiles below 5 million each |
| 3 | Superplanes: CFA-44, XFA-27, ADF-01, ADFX-02, X-02S, XFA-33B, ADA-01B, ADF-11F, FR-88 | The leader has its jet's super weapons (lasers, railguns, ADMM, MSTM, the ADF-11F's Weapon UAVs). Everyone has up to 16 missiles, AAM-I and Darkfire included. |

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
- A squadron that returns keeps its jet, unless it has moved up a tier.
- Hand-made squadrons keep their own jets and weapons. Only our copies (folders ending in `-modded`) choose freely
  among the jets they list. If such a jet is in a tier above, it gets that tier's weapons.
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

`squadrons/` holds the hand-made squadrons, one folder each. They go into `BepInEx/config/NOAcesHigh/Squadrons`. The
bosses are tier 3, so none of them comes first in a mission. The others can.

Tier 3:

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
| Archer | FR-88 Peregrine with lasers and micromissiles | Four FR-80 Huntsman | The hardest: skilled pilots who fire together. Without the [Peregrine](../peregrine) installed it does not fly. |

Tiers 1 and 2:

| Squadron | Tier | Leader | Others | How they fight |
| --- | --- | --- | --- | --- |
| Lamplighters | 1 | F-4E | One more F-4E, two MiG-21K | Old friends in old jets. They stay together. |
| Harbour Watch | 1 | Rafale M | Three Rafale M, four Su-33M | A wall of eight. All but the leader fly below the tier's usual skill (`skill` 1.0), to make up for the number. |
| Even Odds | 2 | Su-35S | YF-23 | One is easy to see on radar, the other isn't |
| Switchboard | 2 | EA-36 with its jamming field | Three MiG-31B | High and fast, with long shots |

Switchboard's leader isn't an E-9, which carries no weapons: NO Aces High sends an ace home that has none left.

Each has its own radio lines, conversations and emblem. In the nine that aren't from NO Aces High (the four of tiers 1 and 2,
Archer, Black Meridian, Jade Court, Pale Riders and Saint Elmo) every pilot has their own lines, and the mod's general ones are switched off (`radio`). So a line that is added or
changed there stays text only until it is recorded.

Six of them are copies of NO Aces High's own squadrons. The originals stay switched off in its settings
(`ExcludedSquadrons`). After an update of the mod, compare the copies with its new files. Pilots with weapons written
in the file keep those; the others get theirs by the rules above.

### Intros

A squadron with an `intro.json` beside its `squadron.json` has an intro of its own: shots cut to the beat of its theme, its pilots by
name, a radio line, and a card with its emblem. NO Aces High still decides when it is safe to show it, slows the game down, ends it when
a missile comes and lets the player skip it. Everything in it is the real flight, seen by another camera.

Without that file, in multiplayer, when a pilot it names is missing, or with "Own Intros" off, the squadron gets one of the mod's intros.

| Entry | Meaning |
| --- | --- |
| `beat`, `firstBeat` | Seconds between the beats the shots are cut to, and where in `theme.ogg` the first one is |
| `shots` | One after the other, at most 16 seconds together |
| `card` | When the squadron's card comes. It needs three seconds. |
| `radio` | `at`, `pilot`, `text`: lines of the squadron's script, so that they have a recording. They are left out when the squadron comes back or helps a friend. |
| `entrance` | `kind` (`bombburst`, `peeloff` or `vertical`) and `at`: a manoeuvre of NO Aces High that the jets fly |

All times are in beats. A shot has these entries:

| Entry | Meaning |
| --- | --- |
| `beats` | How long it is |
| `pilot` | Whom it follows. Without it: the whole flight. |
| `name` | `true` shows the pilot's card |
| `from`, `to` | Where the camera is at the start and at the end: right, up and ahead of the jet. 1 is the jet's length, or the radius of the flight. |
| `look`, `lookTo` | What it looks at, counted the same way. Look below the jet to keep it above the card. |
| `view`, `tilt` | Angle of view and roll in degrees, at the start and at the end |
| `stays` | `true`: the camera stands in the air and the jet flies past, closest halfway through |

The card's letters are [Archivo Black](https://github.com/Omnibus-Type/ArchivoBlack), under the SIL Open Font License (`fonts/OFL-ArchivoBlack.txt`).

### Liveries

NO Aces High paints a livery for every ace whose jet has no fixed paint. It still picks the style and colours, places the emblem and the
numbers and puts it all on the jet. This plugin does the painting itself (`paint/`), because the mod's own lets the old camouflage and
numbers of the jet show through and cuts its shapes into steps:

- Shapes have soft edges and follow the jet: they know how far a point is from the front and rear edge of its wing or fin.
- Of the jet's original paint only thin seams are kept.
- Panels differ slightly in tone, and wear follows the airflow: a lot on old jets, next to none on superplanes.

Named squadrons have a scheme of their own, whatever their file says about style and colours:

| Squadron | Scheme |
| --- | --- |
| Black Meridian | Night blue, a globe's grid on the wings, dawn on the front edges |
| Cathedral | A stained glass window in black lead |
| Even Odds | One side black, one ivory, swapped on the outer wings, gold between |
| Grey Wolves | A dark furred back and claw marks |
| Harbour Watch | Haze grey, a navy deck with a wake, signal flags on the fin |
| Jade Court | Dragon scales with gold edges |
| Lamplighters | Worn camouflage from an older war, ochre fin caps |
| Leviathan | A whale's dark back, pale belly and scars |
| MISTER X | Black, crossed out in rust |
| Pale Riders | Bone with black ribs, torn off into black |
| Saint Elmo | Blue flames from the front edges |
| Switchboard | Cables that end in sockets on the wings |
| Umbra Solis | A black sun with a gold corona |
| Vermilion Team | Rows of red feathers |

A jet with a Workshop livery keeps that one, and Archer gets a hand-painted one. "Own Liveries" in the config switches back to the mod's paint. If an update of
the mod changes its painter, the log says so and the mod paints by itself.

### Music

NO Aces High plays three files from a squadron's `music` folder: `intro.ogg` when it is called in, `theme.ogg` in a loop during the fight
and `outro.ogg` when it is beaten. Only the hunted side hears them. The files are too big for this repository and come with the pack.
All are cut from tracks by Scott Buckley (www.scottbuckley.com.au), released under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changes: a ten second lead-in, a loop and an ending were cut out, with fades
and even loudness.

| Squadron | Track |
| --- | --- |
| Archer | [Ambush](https://www.scottbuckley.com.au/library/ambush/) |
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
| Saint Elmo | [Ignis](https://www.scottbuckley.com.au/library/ignis/) |
| Switchboard | [Hour of the Witch](https://www.scottbuckley.com.au/library/hour-of-the-witch/) |
| Umbra Solis | [Signal to Noise](https://www.scottbuckley.com.au/library/signal-to-noise/) |
| Vermilion Team | [Legionnaire (2022 Remaster)](https://www.scottbuckley.com.au/library/legionnaire-2022/) |

## For other mods

`Encounters.DebugSpawnNow` with a new `SquadronDef` that has only `Tier` set calls a random squadron of that tier.
With `Aircraft` set as well, that jet is used and only the weapons follow the tier. NOWT's test range does this.

## Check

`check/rules` tests the rules without the game and runs in CI:

```
dotnet run --project src/ace-tiers/check/rules
```

`check/squadrons.py` checks the squadron files, also in CI. Give it `BepInEx/ModpackBalance-loadouts.txt` to check their
aircraft, stations and weapons too.

`check/game/run.sh <game folder>` runs the built plugin against the installed NO Aces High, with Unity replaced by
stand-ins, has it paint two liveries, lets the mod itself decide whether an attacker leaves, and has it read our squadron files and intros. Run it after every update of that mod. It cannot show how well the AI flies a jet or uses a super weapon.
