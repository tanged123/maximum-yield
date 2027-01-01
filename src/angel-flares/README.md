# Angel Flares

Every big transport and bomber pours out the angel flare salvo of [Better Flares](https://github.com/WaifuLiller/BetterFlares), flown by
the player or by the computer. Better Flares does this only for the C-75 that the player flies. Its files stay as they are, and it has to be
installed too: without it this plugin does nothing.

It also keeps the cost of flares down in large battles, where Better Flares simulates the smoke of every flare on the map.

## The salvo

- **Who:** planes with a span of 35 m or more, except superplanes. Each has `angel_flares = true` in
  [`units/aircraft.toml`](../../units/aircraft.toml), and `tools/units/build.py` writes them into `UnitTables.cs`.
- **What it costs:** what it costs in Better Flares. A salvo uses 24 of the aircraft's own flares in 1.2 seconds. The other 48 are for show and
  decoy nothing.
- **The computer** fires a salvo only with a missile behind it, and then waits 8 seconds. The single flares it drops while it attacks stay single.
  Without the pause it would be out of flares within seconds, because it holds the button for as long as a missile follows it.
- **Several launchers:** the game fires all launchers of an aircraft together. Here one at a time pours out a salvo, the one with the most
  flares left. If its flares all leave on one side, the other wing comes from the launchers over there.
- **Single player only**, as in Better Flares: in multiplayer every PC launches its own copy of the flares.

## Which flares are simulated

| Flares | Look |
| --- | --- |
| The player's own, and all within 2 km of the camera | Better Flares, always |
| From 2 to 6 km | Better Flares for at most 100 flares in 20 seconds, the game's own look for the rest |
| Farther away | The game's own look |

Those with the game's own look also burn only as long as in the game, not twice as long, and a salvo among them goes without the 48 flares for
show. Missiles notice none of this: to them a flare always ends at the game's own time. A plane keeps its look for two seconds at a time,
so that one salvo doesn't get two. The numbers come from reading the code of Better Flares, not from a measurement.

## Settings

`BepInEx/config/tanged123.angelflares.cfg` has `Every Big Plane` for the salvo and `Simulate Near Flares Only` for the cost. `Used by = Off` in Better Flares switches the salvo off for
everybody. Its other settings, such as the length of a salvo, count for every plane.

## Log

`On: the angel flare salvo for 17 big planes.` and `On: all flare smoke within 2 km of the camera, ...` mean that
both parts work. `Off: ..., because ...` names a part that is off because Better Flares or the game has changed; the other part still works.

With `Debug log` on in Better Flares, its line about the milliseconds gets company every 10 seconds:
`Flares launched since the last line: 24 simulated, 96 with the game's look, 48 for show left out.`

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` builds the plugin and tries its rules on the installed Better Flares and the game's code, outside the game. It needs
`mono`, `mcs` and `dotnet`. It doesn't show how a salvo looks or what it costs in frame rate.
