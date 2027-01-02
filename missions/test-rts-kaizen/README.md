# Modpack Test RTS Kaizen

A test match for [Theater Command](https://github.com/tanged123/theater-command), the RTS mode, on Kaizen, the floating city: an AI commander
on each side, with more money than it can spend and at the highest difficulty. Spectate to watch, or join either side and lead it.

It needs Theater Command and [New Maps](../../src/new-maps/README.md). To install it by hand, copy the folder `Modpack Test RTS Kaizen` into
`%USERPROFILE%\AppData\LocalLow\Shockfront\NuclearOption\Missions`. The game lists it under **User** missions.

## What it is for

The rules and the money are those of Theater Command's own "Modpack Test RTS", so the two can be compared. This one shows what the other
can't: a war without roads between the bases, where everything goes by air or sea, and how the largest city of the pack runs with two
armies in it. Each match is written to `BepInEx/theater-command-matches`.

## The start

| | Boscali | Primeva |
| --- | --- | --- |
| Home | Republic Field, in the west | PALA Field, in the east |
| Fleet | A carrier, a destroyer, two corvettes | The same |
| On the field | A 3,600 m runway, three hangars, a vehicle depot, a naval dock, an infrared SAM and two flak vehicles | The same |
| Beside it | Republic Float, for helicopters and jump jets | PALA Float |

Kaizen International belongs to nobody. Kaizen Tower can't be taken, because nobody can drive to its top. A side wins
when it takes the other's field. The sides mirror each other, so there is no second mission with the sides exchanged.

Nobody has played it yet. Not known is whether the AI commanders get vehicles to the airport, and how long a match takes.

## How it works

- The fields and their land are added by New Maps 1.0.9 (`src/new-maps/NewLand.cs`): about 8 km² of level ground for each side, which touches
  the southern end of its float, so vehicles can drive between the two. With an older version the sides have no home.
- The dock is a vehicle depot named "GC Naval Dock ...", by which Theater Command knows it. Until Jan 2 it was a harbour crane, which the game
  counts as scenery: it stopped both sides' whole starting force.
