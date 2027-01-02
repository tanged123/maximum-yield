# Reactions in every mission

People on both sides react to what happens around them. This is background to a mission's own story, and it stops while a
story asks for quiet. The packs' words are in `packs/general/script.json`, and in `packs/rts/script.json` for the RTS mode.

## Who talks

- **Allied pilots, ground crews and ships.** A line always comes from a living unit, never from another player, an ace or a
  drone. The caption has its callsign from Overwatch, or else its type. Nobody is ever just "a pilot".
- **Enemy pilots**, overheard, by the type they fly. They notice the player after three kills, fear them after six, and lose their
  nerve after ten.
- **Central Command**, about the battle as a whole.

[Overwatch](https://github.com/tommad/OVERWATCH) already has the routine calls, such as launches, damage reports and requests
for support, so none of those are here. Its ships repeat every report of damage, though. Here each kind of report rests for four
minutes (`ShipCalls.cs`). Calls for help, warnings and a sinking ship always get through.

### Who says what

A line needs somebody it fits. If nobody does, it isn't said.

- News of a loss comes from somebody who saw it: another pilot within 6 km, or a crew within 6 km of a base that fell. The table
  `witnesses` in `Tell.cs` has the distances.
- "It's behind me!" comes from a pilot whose tail the player has been on for four seconds, and "all quiet" from one without an
  enemy near.
- Two people who talk are two units with two voices. If one of them is lost, the talk ends there.
- A unit has one voice for as long as it lives. If our packs give its callsign a voice on Overwatch's radio, it is the same one
  here, as soon as the line is recorded in it: see `own` and `voices` in the [format](../README.md#packs).

And it is said seldom. Small talk comes after five minutes without a loss, ten on Low. The same words rest for twenty minutes of
real time, also between missions and sessions, and an event with nothing fresh to say stays silent. Only answers to orders
and warnings of a heavy missile always come.

## Squadron names

Overwatch names aircraft by their role, so that every fighter is "Viper". This plugin gives each aircraft type a name of its own
instead: all F-15s are "Longhorn 1-1", "Longhorn 2-1" and so on. The names are `callsign` in [`units/aircraft.toml`](../../../units/README.md),
and close variants share one.

Pilots can only speak under a name that is recorded. Overwatch has 20. A pack that brings more lists them in a `callsigns.txt`
in its folder, one on each line. Until then a type borrows a recorded name that no other type is using. A name set in
Overwatch's own `TypeOverrides` always wins.

## The ordinary pilots' voices

Overwatch decides which friendly pilot calls and when. With a pack in `packs/pilots`, this plugin decides who that pilot is:
every callsign in the pack belongs to one character with phrases of their own, so "Viper 1-1" and "Viper 2-1" are never the
same person. A callsign or an event that isn't in the pack keeps Overwatch's voice, and so do all of them without a pack.

`pilots.json` in that folder:

| Field | What |
| --- | --- |
| `callsigns` | For each callsign (`"Viper 2-1"`) the `voice`, the `text` as spoken, and its recordings for routine calls (`calm`) and for a fight (`fight`) |
| `voices` | For each voice, for each of Overwatch's events (`air_fox_two`), the phrases: `file` and `text`. A phrase returns once that pilot has said the others |
| `calm` | The events that are routine |

The recordings are mono, 24,000 Hz, `.ogg`, and lie next to that file. They have no radio effect: Overwatch adds its own. They aren't in this repository.

Overwatch wants a checksum of every file it plays. The plugin takes them all at the start, on a thread of its own, so that no call
holds up the picture. Checksums are kept in `BepInEx/cache/RadioDirector` for the next start, which reads only new or changed
files. Log line: "N recordings of the pilots prepared in N ms, beside the game. N were new or changed."

## Drones

A drone has nobody aboard, so no person's voice ever speaks for one, and nobody mourns it or looks for a parachute when it is
lost. That goes for every aircraft in the group `Drones`, for ground drones, and for the drones that only fly as somebody's load
or wingman (`Uncrewed.cs`). Kills of drones still count for the player's streak. When one is hit by its own side, Overwatch's
controller calls it out. The game puts a pilot into drones too, so that says nothing.

The drones of the player's own carrier report in one machine voice, from the pack `packs/drones`. The
[Drone Orders](../../drone-orders/README.md) plugin tells what they report. Drones that do the same thing within 0.7 seconds make one call.
Launches, returns and reloads are only said when the radio is quiet. Without the recordings nothing is said.

In the RTS mode the pilot of a carrier speaks for its drones: launched, coming back aboard, the last reload, one lost. A loss is
also marked on the map. The pilot answers the three orders about drones too. The words are in `packs/rts`.

## Ground crews and towers

Here our characters work beside Overwatch's own. With a pack in `packs/crews`, a crew whose callsign is in it ("Hunter 2") always
speaks with our voice, and every other crew keeps Overwatch's. A tower in the pack has two controllers, one of ours and
Overwatch's, and one of them is on duty for a whole mission.

Overwatch still picks a line of its own first. The plugin then swaps it for ours, so nothing changes in when a crew calls. Lines
that name a place, and a warning of a nuclear missile, stay Overwatch's.

`crews.json` in that folder:

| Field | What |
| --- | --- |
| `callsigns` | As for the pilots |
| `voices` | For each voice, for each of Overwatch's events, the phrases: `file` and `text`. An event can name how it is said (`support_pack_armor/urgent`) or the crew's state (`post_status_report/losses`). The voice picks the phrase it hasn't used for longest |
| `calm` | The events that are routine |
| `towers` | For each tower the `voice`, and in `lines` our `file` and `text` for each of Overwatch's lines |

A tower's lines are for the player's usual callsign, "Falcon one-one". Under another one Overwatch's controllers do all the talking.

## What they react to

| Event | When |
| --- | --- |
| `player.streak3`, `6`, `10` | The player's kills since last taking off. A ship counts double, a vehicle a third, a building nothing |
| `player.ace`, `player.ship` | The player shot down an ace, or sank a ship |
| `player.saved` | The player destroyed something that was aiming at the speaker |
| `player.down`, `player.back`, `player.fuel` | Shot down, flying again, below 15 % fuel |
| `ally.down`, `enemy.down`, `first.kill` | Aircraft lost on either side, and the first enemy loss |
| `aces.arrive`, `aces.kill`, `aces.down`, `aces.defeated`, `aces.left` | A squadron of NO Aces High hunts the player's side |
| `turn.win`, `turn.lose`, `turn.back` | One side lost 2.2 times what the other did in five minutes, and the way back from losing |
| `base.taken`, `base.lost` | An airbase changes hands |
| `super.ours`, `super.theirs`, `super.hit`, `super.down` | A missile of 20 kilotons or more is launched, goes off or is shot down |
| `ship.lost`, `ship.sunk` | Somebody else's ship |
| `quiet`, `quiet.night` | Nothing was lost for five minutes, or ten on Low |
| `win`, `lose` | The end |
| `enemy.chased` | The player has been on that pilot's tail for four seconds |
| `enemy.*` | What the other side makes of it |

An event's `kind` says who has been found to speak: `aircraft`, `vehicle`, `ship`, or `command` for a command post. The table
in `Tell.cs` lists who may speak about what. `check/battle` tests the rules, and that every event has lines.

## Squads of soldiers

With NO Infantry and the pack `packs/squads`, the squads of the player's side speak for themselves, in any mission. `SquadWatch.cs` looks
at each of them once a second, and `SquadTalk.cs` decides what is worth a word.

| Event | When |
| --- | --- |
| `squad.contact` | Somebody starts shooting at them. `when.text` is what it is: `infantry`, `tank`, `truck`, `gun`, `sam`, `heli`, `jet`, `ship` or `sub` |
| `squad.hurt`, `squad.few` | A soldier is down, and once when two in five or fewer are left |
| `squad.clear` | Nobody has shot at them for 20 seconds |
| `squad.landed` | They came by aircraft and have been on their feet for four seconds |
| `squad.taken` | A base within 1.5 km changed to their side. They say it in place of everybody else |
| `squad.lost` | A squad is gone. The operations room says it |
| `squad.move`, `attack`, `capture`, `hold`, `retreat`, `done`, `ready` | The answer to an order in the RTS mode, in place of a vehicle crew's. `when.text` is `mortar`, `aa`, `at` or `recon` for those teams |

Without the pack's folder a squad answers orders like any ground crew and reports nothing else.

## Seeing it as well

`Radio.Reported` tells other plugins about the events that deserve an alert and a mark on the map: `base.taken`, `base.lost`,
`super.ours`, `super.theirs`, `super.down`, `ship.lost`, `aces.arrive` and `aces.defeated`. It comes for every one of them, while
the voices say one line for a burst.

## The RTS mode

With [Theater Command](https://github.com/tanged123/theater-command) 0.12.0 or later, the unit that gets an order answers it, an
operations room reports what is built, lost or can't be paid, a new unit checks in by itself, and the enemy commander has something to say now and then.
`RtsWatch.cs` listens to its `CommandFeed`, and `RtsWords.cs` turns its words into the events of `packs/rts`. A burst of orders
gets one answer, and so does a burst of research, buildings or purchases. Routine reports, such as a finished building, are only
spoken into silence. Every eight minutes the operations room says how the battle goes.

From Theater Command 0.20.0 on a line can name what it is about: `CommandFeed.Subject` is the research or the building, and
`RtsWords.cs` sorts them into kinds. The script's `when.text` is that kind, or the kind of unit that speaks: `tank`, `gun`, `sam`,
`truck`, `jet`, `heli`, `ship` or `sub`. Captions use the unit's name on the RTS mode's own screens, `CommandFeed.NameOf`.
