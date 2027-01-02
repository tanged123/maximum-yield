# Missions

Each folder holds one mission: `build.py` writes it, `README.md` describes it. `parts.py` has what they share, and
`tests/check_mission.py` checks them all.

## What each mission starts you with

The [Test Range](test-range/README.md) and its twin [on Kaizen](test-range-kaizen/README.md) unlock everything. The others start you with a short list, and you earn the rest.

| Mission | Rank | Money | Free at the start | Free later |
| --- | --- | --- | --- | --- |
| [Bomber Intercept](bomber-intercept/README.md) | 4 | 40M | Ten fighters, from the FS-12 to the ASF-X Shinden II | F-22E and FS-41 Eclipse at rank 5 |
| [Fleet Duel](fleet-duel/README.md) | 4 | 80M | Eight strike jets and fighters, the PB-22 Trident, the B-1B, the EW-25 | F-22E at rank 5, one X-02S and one FR-88 at rank 7 |
| [Fleet Strike](fleet-strike/README.md) | 4 | 80M | Seven strike jets, the PB-22 Trident, the B-1B, the P-5 Mako, the EW-25 | AB-4 at rank 5, B-75 at rank 6, one ADFX-02 at rank 7 |
| [Iron Curtain](iron-curtain/README.md) | 5 | 80M | EA-36, EW-25, A-55B, F-35A, F-22E, four fighters, A-19, VT-7, RH-68 | Nothing |
| [Low and Slow](low-and-slow/README.md) | 1 | 25M | Seven helicopters, the A-10E, the CI-41, the VT-7, the CI-22 and the OA-27 | Wild Vepr, RH-68 and A-19 at rank 2, VL-49 at rank 3 |
| [Sub Hunt](sub-hunt/README.md) | 3 | 60M | P-5 Mako, five helicopters, the VL-49, two strike jets | MC-260 and PB-22 Trident at rank 4 |
| [Superweapon](superweapon/README.md) | 5 | 80M | F-22E, F-35A, EA-36 and five more jets | One X-02S and one ADFX-02 at rank 7 |
| [Sky Carrier](sky-carrier/README.md) | 5 | 80M | Thirteen fighters, from the Gripen to the F-22E | One ADF-01 at rank 7 |
| [Airlift](airlift/README.md) | 6 | 100M | Courier, C-75, MC-260, VL-49 and Behemoth for cargo; A-10E, A-19, FS-12 and F-15EX | Nothing |
| [Ignus War](ignus-war/README.md) | 3 | 60M | Thirteen types, from helicopters to the Rafale M | Thirteen more at ranks 4 and 5, four superplanes at rank 7 |
| [Countdown](countdown/README.md) | 0 | 20M | Nothing. You lead an army and can buy a seat in any aircraft | Everything, by rank |
| [The Strait](the-strait/README.md) | 0 | 20M | As in Countdown | Everything, by rank |
| [Before the Storm](before-the-storm/README.md) | 0 | 20M | As in Countdown | Everything, by rank |
| [Counterweight](counterweight/README.md) | 0 | 20M | As in Countdown | Everything, by rank |
| [Feldspar Holds](feldspar-holds/README.md) | 0 | 20M | As in Countdown | Everything, by rank |
| [The Long Haul](the-long-haul/README.md) | 0 | 20M | As in Countdown | Everything, by rank |
| [Head Start 1](head-start-1/README.md) | 4 | 60M | Eleven fighters, from the FS-12 to the ASF-X Shinden II | F-22E, YF-23 and FS-41 at rank 5 |
| [Head Start 2](head-start-2/README.md) | 5 | 80M | Thirteen fighters, the F-22E, YF-23 and FS-41 among them | Nothing |
| [Head Start 3](head-start-3/README.md) | 5 | 90M | Twelve jets, the F-35A, EA-36 and A-55B among them | Nothing |
| [Head Start 4](head-start-4/README.md) | 5 | 100M | Nine fighters, the F-22E, YF-23 and FS-41 among them | One ADF-01 at rank 7 |
| [Fjord Run](fjord-run/README.md) | 5 | 80M | Thirteen carrier jets, from the FS-12 to the F-22E | Nothing |
| [Landfall](landfall/README.md) | 4 | 70M | Eighteen types: carrier jets, two light attackers, a gunship, the VL-49 and four land-based strike jets | EA-36 and FS-41 Eclipse at rank 5 |
| [Last Flight Out](last-flight-out/README.md) | 5 | 80M | Fifteen fighters, the F-22E, YF-23 and Su-57 among them | Nothing |
| [Street by Street](street-by-street/README.md) | 4 | 80M | Sixteen types: five helicopters, light attackers, strike jets and a few fighters | EA-36 and F-22E at rank 5 |

- There are four of each aircraft for everyone together, six in Ignus War, and one of each superplane.
- An aircraft is free once you have its rank. You can also buy one earlier, at its full price.
- Money pays for weapons. You earn more with every kill, and a little every half minute.
- No nuclear weapons, and no "???".

Ranks and prices come from [Modpack Balance](../src/modpack-balance). When a rank changes there, check the lists here.

The bans need Equalizer 2.6.0 or newer. Older versions lift them for modded aircraft when the mission loads.

## Scenarios for the RTS mode

Countdown and the five below it in the table are scenarios for Theater Command, each on a map of its own. There, research decides
what each side can build, so the rules below the table don't apply to them.

[Test RTS Kaizen](test-rts-kaizen/README.md) is a match between two rich AI commanders, for testing. Theater Command brings the one on Heartland itself.

## Head Start

Four missions with one story, against the named squadrons of [Ace Tiers](../src/ace-tiers/README.md): the Lamplighters, Harbour
Watch and Switchboard come for you one after another, and each knows a little more about how you fly. They work for the
fourth, Archer. Each mission has its own win and loss, and nothing is saved between them.

## Stories

Every mission of the set except Ignus War, Street by Street and the test missions has a `story.json`: who talks on the radio, what they say and when.
[Radio Director](../src/radio-director/README.md) speaks it and describes the format. The mission's own messages stay as they
are, for players without that plugin. A story finds a message by its exact text and a unit by its name, so run
`tests/check_story.py` after changing either.

## Flagship wars

The [large wars](flagship/README.md) grow from light aircraft to superweapons. They are made from the game's own missions, so only their
scripts are here.

## Wars on the new maps

[Three wars](new-maps/README.md) on the maps of the New Maps plugin. They are made from Boscali Summer's own missions, so only their script is
here.

Two test missions are on Kaizen: a [test range](test-range-kaizen/README.md) and a [test match for the RTS mode](test-rts-kaizen/README.md).

Three shorter missions are our own and work like the rest of the set, with a story on the radio: [Fjord Run](fjord-run/README.md) on
Hvitsund, [Landfall](landfall/README.md) on the Marisol Islands and [Last Flight Out](last-flight-out/README.md) on Kaizen. Without New
Maps they can't be loaded either.

[Street by Street](street-by-street/README.md) is a long ground battle through Kaizen's city, without a story.

## Pictures

In the modpack, each mission's folder has a `preview.jpg` for the mission lists, shown by the
[Mission Pictures](../src/mission-pictures/README.md) plugin. They are maps with the bases and units of both
sides, drawn over the game's own map, so they aren't in this repository.
To draw one for a new mission, or again after moving units, see [tools/mission-maps](../tools/mission-maps/README.md).

## Packs that aren't installed yet

`PACKS_IN` in `parts.py` lists the packs whose units the missions may use. A mission that names a unit of a missing mod
is broken, so add a pack only once the game has loaded it, then run every `build.py`. `tests/check_mission.py` also
plays every mission with all packs in.

## Weather and time of day

Give a new mission a sky that the set doesn't have yet, one that fits its story, and say it in the briefing.

| Sky | Missions |
| --- | --- |
| Low morning sun | Low and Slow, Landfall, The Strait, Marisol War, Cold Front; Fleet Strike starts before sunrise |
| Low evening sun | Fleet Duel, Bomber Intercept, Head Start 1, Kaizen War |
| Grey, without rain | Iron Curtain, Fjord Run, Head Start 2, The Long Haul at first |
| Rain | Airlift, Sub Hunt, Feldspar Holds at first; showers pass over Ignus War and The Strait |
| Thunderstorm | Superweapon at nightfall, Head Start 3 at night, Last Flight Out after sunset, Before the Storm at the end |
| Clear night | Head Start 4 |
| Grey noon | Street by Street |

- The sun rises at 6 and sets at 18. It is low and golden from about 6.2 to 6.8 and from 17.2 to 17.8.
- `timeFactor` isn't a factor: 0 is real time, 1 is ten times as fast, 2 thirty and 3 sixty times. Wars and scenarios use 1, so that a match
  sees day and night. Short missions use 0.
- `weatherIntensity` from about 0.65 brings rain, from 0.8 thunder. Keep the clouds above or below the height where a
  fight starts, and the wind low where AI transports land.
- `Story.weather` changes the weather during a mission. Don't change the time with it: the sun would jump.

## Adding a new aircraft mod

The missions know every aircraft that has a [record](../units/README.md). While its mod isn't installed yet, the record needs
`in_missions = false`, which keeps it out of every mission but the test ranges: those stock everything with a record. After adding one, run every `build.py`. Until that is done, the new aircraft can show up in every mission, because the Equalizer mod gives out
modded aircraft by itself and a mission can only ban the keys it knows. To offer it in a mission, add it to that
mission's `FREE` or `LATER` list. Check that one of the player's airbases has a hangar the aircraft's mod uses: the B-1B,
for example, needs a medium hangar, and the mountain bases in Iron Curtain have none.
