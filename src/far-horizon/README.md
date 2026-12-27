# Far Horizon

Two things about the view into the distance, each with its own setting in `BepInEx/config/tanged123.farhorizon.cfg`. Both apply at once.

## Far forests

The game draws trees up to about 4 km away, so from the air forests end in a circle around you. This draws them three times as far,
20 km at most. Near trees stay the game's own models. Farther ones are small pictures of those same models, which the plugin makes when a map
opens. Blasts and fire clear distant trees as they do near ones. It follows the game's own tree range setting and works on every map.

It costs about 11 MB of graphics memory for each kind of forest, plus a list of the trees. If anything goes wrong, the game draws that forest as
before and `BepInEx/LogOutput.log` says why.

This part is from [Boscali Summer](https://github.com/GrabowMar/Boscali-Summer) by GrabowMar, under the MIT licence in
[`forests/LICENSE`](forests/LICENSE). `forests/trees.bundle` holds its shaders, unchanged, as built by its author.

## The edge of the sea

The game's camera draws nothing beyond 80 km. From very high up, for example when following a ballistic missile, the sea is cut
off there in a straight line, far below the curved horizon that the sky draws. In the plain game the haze hides this: only about
9 % of the sea's colour is left at that distance.

Client Effects & Weather (`UnifiedEffects.dll`) thins the haze above 12 km, for a picture of the Earth that this version of the mod
doesn't draw. From 60 km up about 80 % of the sea's colour is left at the edge, so the edge shows.

This plugin keeps the game's own haze above 12 km. Nothing is drawn in addition, and nothing changes below 12 km. From above, the
ground looks paler again, as in the plain game.

If a later version of the mod is built differently, the plugin leaves the haze alone and says so in `BepInEx/LogOutput.log`.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/bands
check/run.sh <game folder>
```

`check/bands` checks how far each kind of tree reaches. `check/run.sh` runs the plugin on the real game and mod outside the game. It needs Mono.
How the forests look, and what they cost, can only be seen in the game.
