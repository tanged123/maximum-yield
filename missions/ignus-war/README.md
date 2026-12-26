# Modpack Ignus War

A long carrier war over three islands of the Ignus Archipelago, for one player or co-op. Both sides launch aircraft
all the time, a different mix in every war. You can fly again after being shot down.

To install it by hand, copy the folder `Modpack Ignus War` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## How it plays

You win when all three islands are taken and the carrier *Taihang* is sunk, in any order. You lose if your own carrier
*Resolute* sinks.

| Goal | How | What it brings |
| --- | --- | --- |
| Hogshead, Feldspar, Bifurca | Destroy 70% of the garrison. Marines then appear on the island and take the airbase. You can also fly in troops yourself. | You can fly from that airbase. Primeva's pilots try to win it back. |
| *Taihang*, off Harmony Sands | Sink her. Three escorts protect her. | Primeva has one base less |
| The factories at Harmony Sands (optional) | Destroy all three | Primeva gets no new aircraft |

After the second island, two J-36 with anti-ship missiles come for *Resolute*. An island that has been taken once
counts, even if Primeva wins it back.

You start with the carrier group, Cliffline Airbase in the north-east and Opal Airport in the middle.

With the Cold War SAM Pack in (see `PACKS_IN` in `parts.py`), an Osa guards Feldspar and a Buk guards Bifurca.
With the Jp.T Ground Units Pack, Bifurca also has a Linebreaker with missiles and a 35 mm gun, and the marines bring a
similar AFV8 to Feldspar and Bifurca.

## Changing it

Edit the tables at the top of `build.py` and run it, then commit both. `tests/check_mission.py` plays the objectives
through to a win and to a loss. The notes for [Bomber Intercept](../bomber-intercept/README.md#changing-it) hold here
as well, except the last one.

- `STEPS` is how the war grows: aircraft in the air for each side, and what the factories build. The second step comes
  with the first island or after 15 minutes, the third with the second island. NOWT's battle size setting raises the
  number, as in the game's own missions.
- Both sides' own pilots are given the game's own aircraft only. The Equalizer mod swaps most of them for modded ones with the same job.
- `PLAYER_STOCK` of every aircraft on the list stays reserved for players. Only what is above it goes to Boscali's own
  pilots.
- The game launches any type in stock from the first minute on. So `SQUADRONS` holds light aircraft only, and the heavy
  ones come from the factories. Equalizer 2.6.0 or newer keeps its stand-ins light at first as well.
- The garrisons have a capture strength of 0, so a few survivors can't keep the marines from taking an airbase.
