# Ground Traffic

Ground control for computer-flown aircraft at airfields. They take turns on the runways, give way where taxiways meet, and
are not launched while too many are still on their way. This works in every mission, for every aircraft and at every
airfield, also for the AI commanders of the RTS mode.

## Why airfields jam

With one or two launches at a time the game's own rules are enough. With more, such as with the pack's bigger battles or an
AI commander on each side, four of them get in each other's way:

- All aircraft of the first half minute have to use the same end of the runway, however far round the field that is.
- Nobody may take off while anybody is on the runway's list of landings. An aircraft that breaks off its landing stays on it.
- Only the first in the queue for a runway may leave the queue. If that one can't reach the runway, nobody can.
- Two aircraft can brake for each other for good, because waiting for a runway also stops the clock that would free them.

## What it does

- **One at a time on a runway.** Whoever stands on it goes first, then landed aircraft that want off, then who has waited
  longest. The next one enters when the last one is well down the runway.
- **Landings come first**, until somebody has waited a minute. Then a lander that is still far out has to go round, three
  times at most. A lander also goes round when somebody stands on its runway eight seconds before it touches down.
- **Give way.** An aircraft stops behind another one, and before a point where a nearer one crosses its way.
- **Look out for trucks.** The game's pilots look at other aircraft only. An F-4E lost its wing to a truck, and an
  A-19 to an engineer vehicle. Now aircraft stop for a ground vehicle in their way, or about to cross it. If it doesn't go
  away, they drive on after 20 seconds, so a parked one can't close an airfield. Close to a vehicle a taxiing aircraft
  doesn't collide with it, because a scrape at walking pace along a parked launcher was enough to lose a MiG-21K.
- **Nearest end.** Aircraft use the runway end that is closest to them.
- **Launches wait** while three aircraft stand in line or six are on their way, one more of each for every further runway.
  The AI then uses another airbase, or tries again later.
- **No runway, no jets.** The game's pilots only take off from runways, also in jump jets. At a place with nothing but pads,
  such as the floats of Kaizen, a jet rolled straight ahead into a wall or into the sea. Now the AI launches only
  helicopters and tiltrotors there. A jet that stands there anyway keeps its brakes on until its pilot gives up. Players can
  still lift off from pads.
- **Long runways for the A-10E.** Its mod promises a take-off run of 450 m. Loaded, with the game's pilot, it needs about
  1,450 m, so it ran off the end of short strips and lost its wheels there. The AI launches it only where a runway is that long.
- **New taxiways.** When a mod joins a new hangar to an airfield's taxiways during a match, the game rebuilds all their
  junctions. Aircraft that were taxiing there kept a way along the old ones, on which the game's pathfinder fails, and rolled
  on without steering. An F-4E was lost like that. Now they get a new way at once.
- **A way out.** If aircraft still block each other, one of them pushes through after five seconds. If that doesn't help,
  one leaves the way an aircraft leaves that has reached its stand: the pilot gets out and it goes back into stock. That is
  one that has landed, if there is one, after 12 seconds, and otherwise after 45. Behind a parked aircraft, such as a
  player's, it takes two minutes.
- **Out of the hangar.** Computer-flown aircraft don't collide with the walls and doors of the hangar they start from. The
  B-1B is longer and taller than its hangar, and was thrown out of the wall and broken as soon as it appeared.
- **Scratches don't count.** In the game a pilot leaves a taxiing aircraft at the first damage of any kind, even from a
  shell that fell far away. Now damage that leaves 90 of the hull's 100 hit points is ignored, and so is a slow scrape
  that leaves 50. On the take-off run any damage that leaves 50 is, because one touch of the tail was enough before.
- **Tails off the runway.** The game's pilots pull up at 70% of the take-off speed and keep pulling until they climb. The
  MiG-29 can't fly that slowly, so it tipped back onto its tail, and all of them were lost. A MiG-29 now raises its nose no
  further than its tail allows, which the plugin works out from its shape, and its pilot only pulls from 110% of the
  take-off speed. Any other type does the same after the first one of it has struck the runway with its tail, until the
  game is closed. That takes a raised nose and level wings: a jet that ran off the end or dropped a wing doesn't count,
  since a later pull only makes the run longer. Players and ships' decks are left alone.
- **Time for heavy rotors.** In the game a helicopter pilot leaves after 30 seconds on the ground. The VL-85's rotors take
  most of that to speed up, so none ever lifted off. Now the 30 seconds start when the rotor has its speed, or after two
  minutes at the latest.
- **Time for the hangar doors.** A rocket sled throws the FQ-102 Hydra into the air, so its pilot starts out in combat. In
  combat the game takes any aircraft that stands on the ground for a wreck. Its pilot left within five seconds, before the
  doors were open and the sled could fire. Now nobody does that in the first 30 seconds.

Players are never held or moved, but computer-flown aircraft see them and wait for them. On ships' decks only `HasRoom`
applies (below); the game directs the traffic there.

## Settings

In `BepInEx/config/tanged123.groundtraffic.cfg`. They apply at once.

| Setting | What it does |
| --- | --- |
| `Enabled` | Switches everything off |
| `Hold Launches` | Lets the AI launch without looking at the queue |

`BepInEx/LogOutput.log` has a line when an aircraft goes round because the runway is in use (`goes around`), when one is
put away (`blocked each other`), when one is damaged on the ground (`damaged while taxiing`, `damaged while taking off`)
and when one doesn't move although it may (`can't get going`). `has a new way` means that the
taxiways changed under it. `may raise its nose by` gives the limit of a type that
has one. The lines about damage name the part that touched and, during take-off, how the aircraft lay. For
the types whose nose is limited, `seconds before` follows with the last four seconds: speed, nose, height, controls and how
far each wheel is pressed in, or `broken`. `is in the air after` says that one made it.

## For other mods

A mod that launches aircraft itself can ask first:

```csharp
bool room = GroundTraffic.Plugin.HasRoom(airbase, aircraftDefinition);
```

It is cheap, and covers ships as well, where two may be on their way at once. It is always true for aircraft that don't taxi, and false for a plane
where there is no runway. With `null` for the aircraft it only tells whether the line has room, whatever the type.

A mod with ground control of its own can ask `Directs(airbase)`, and leave the airfields alone where that is true. And
`WasPutAway(aircraft)` tells whether an aircraft that gives up on the ground was only in the way.

## How it works

| File | What is in it |
| --- | --- |
| `Controller.cs`, `Movers.cs`, `Room.cs` | The rules. They know nothing of the game, so they can be tried without it. |
| `Tower.cs` | One per airfield. Tells the rules what each aircraft does five times a second, and passes on what they decide. |
| `TaxiRoute.cs` | Reads the way ahead from the game's own pathfinder, and renews it when the taxiways were rebuilt |
| `HangarExit.cs` | Keeps aircraft from colliding with the hangar they leave |
| `TakeoffPitch.cs` | Keeps the tail off the runway during take-off |
| `TakeoffRecorder.cs` | Remembers the last seconds of such a take-off for the log |
| `Patches.cs` | Where the game asks: taxi speed, start of the take-off run, choice of runway end, launches |

The aircraft are still driven by the game. The plugin only limits their speed, and tells them when a runway is free.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/sim
check/game/run.sh <game folder>
```

`check/sim` tries each rule, then runs 20 minutes of heavy traffic on two made-up airfields, four times each. It fails if
anybody stands still for four minutes. It runs in CI. With `--game` it also uses a copy of the game's rules, to compare:

| Airfield | Rules | Take-offs in 20 minutes | From hangar to air | Stuck for 4 minutes, in 4 runs |
| --- | --- | --- | --- | --- |
| Hangars on both sides | The game's | 37.5 | 416 s | 116 |
| | Ours | 46.8 | 155 s | 0 |
| Crossing runways | The game's | 45.3 | 491 s | 71 |
| | Ours | 40.8 | 201 s | 0 |

The simulated aircraft drive through each other when they touch, so the game's rules do better there than in the game.
Airfields with one runway and no taxiway beside it stay slow: landed aircraft roll back on the runway itself.

`check/game` runs the plugin on the game's own code outside the game and needs Mono.
