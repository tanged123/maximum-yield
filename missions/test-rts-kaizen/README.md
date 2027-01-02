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
| Home | Republic Float, in the west | PALA Float, in the east |
| Fleet | A carrier, a destroyer, two corvettes | The same |
| On the float | A vehicle depot, a naval dock, an infrared SAM and two flak vehicles | The same |

Kaizen International, with the only runway, belongs to nobody. Kaizen Tower can't be taken, because nobody can drive to its top. A side wins
when it takes the other's float. The sides mirror each other, so there is no second mission with the sides exchanged.

Nobody has played it yet. Not known is whether the AI commanders get vehicles to the airport, and how long a match takes.

## How it works

- A float is 340 by 660 m and mostly helipads. The depot and the dock stand on the free strips at its ends, so there is no room for
  income buildings. `GC AI Income 5000` pays the sides instead.
- The dock is a harbour crane named "GC Naval Dock ...", by which Theater Command knows it.
