# Far Horizon

The game's camera draws nothing beyond 80 km. From very high up, for example when following a ballistic missile, the sea is cut
off there in a straight line, far below the curved horizon that the sky draws. In the plain game the haze hides this: only about
9 % of the sea's colour is left at that distance.

Client Effects & Weather (`UnifiedEffects.dll`) thins the haze above 12 km, for a picture of the Earth that this version of the mod
doesn't draw. From 60 km up about 80 % of the sea's colour is left at the edge, so the edge shows.

This plugin keeps the game's own haze above 12 km. Nothing is drawn in addition, and nothing changes below 12 km. From above, the
ground looks paler again, as in the plain game.

The setting is in `BepInEx/config/tanged123.farhorizon.cfg` and applies at once.

If a later version of the mod is built differently, the plugin leaves the haze alone and says so in `BepInEx/LogOutput.log`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin on the real mod outside the game. It needs Mono.
