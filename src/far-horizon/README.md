# Far Horizon

Three things about the view into the distance, each with its own setting in `BepInEx/config/tanged123.farhorizon.cfg`. The first two apply at once, the third to new trails.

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

## Soft contrails

The game has no condensation trails. Client Effects & Weather draws them between 5 and 12 km up, as ribbons that last three minutes. They
looked like hard white lines, for three reasons:

- After ten seconds a trail stopped spreading, and it kept its full opacity almost to the end. Now it spreads on to three times the mod's
  final width and thins out with age.
- Its picture had no smaller copies for the distance, so far trails had rough, bright edges. Now it has.
- A trail holds at most 1,000 points, 50 m apart. A jet above about 1,000 km/h used them up, and the rest of its way became one straight line with a
  sharp corner at each end: 19 km long at 400 m/s. Now the points of fast aircraft lie farther apart, 76 m at that speed, so they last.

There are no more points than before, so it costs nothing on the processor. The mod's own settings for trails still count. If a later
version of the mod is built differently, its trails stay as they are and `BepInEx/LogOutput.log` says so.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/bands
check/run.sh <game folder>
```

`check/bands` checks how far each kind of tree reaches. `check/run.sh` runs the plugin on the real game and mod outside the game. It needs Mono.
How the forests and trails look, and what they cost, can only be seen in the game.
