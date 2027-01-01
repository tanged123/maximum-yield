# Angel Flares

Every big transport and bomber pours out the angel flare salvo of [Better Flares](https://github.com/WaifuLiller/BetterFlares), flown by
the player or by the computer. Better Flares does this only for the C-75 that the player flies. Its files stay as they are, and it has to be
installed too: without it this plugin does nothing.

## Rules

- **Who:** planes with a span of 35 m or more, except superplanes. Each has `angel_flares = true` in
  [`units/aircraft.toml`](../../units/aircraft.toml), and `tools/units/build.py` writes them into `UnitTables.cs`.
- **What it costs:** what it costs in Better Flares. A salvo uses 24 of the aircraft's own flares in 1.2 seconds. The other 48 are for show and
  decoy nothing.
- **The computer** fires a salvo only with a missile behind it, and then waits 3 seconds. The single flares it drops while it attacks stay single.
  Without the pause it would be out of flares within seconds, because it holds the button for as long as a missile follows it.
- **Several launchers:** the game fires all launchers of an aircraft together. Here one at a time pours out a salvo, the one with the most
  flares left. If its flares all leave on one side, the other wing comes from the launchers over there.
- **Single player only**, as in Better Flares: in multiplayer every PC launches its own copy of the flares.

`BepInEx/config/tanged123.angelflares.cfg` has one setting, `Every Big Plane`. `Used by = Off` in Better Flares switches the salvo off for
everybody. Its other settings, such as the length of a salvo, count for every plane.

## Log

`On: the angel flare salvo for 17 big planes.` means that it works. `Off, because ...` means that Better Flares or the game has changed.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` builds the plugin and tries its rules on the installed Better Flares and the game's code, outside the game. It needs
`mono`, `mcs` and `dotnet`. It doesn't show how a salvo looks or what it costs in frame rate.
