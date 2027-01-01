# Mission Pictures

Shows a briefing map for every mission in the mission lists, the game's own and NOWT's: the terrain, the bases and units
of both sides, and where they are going. It also [keeps the missions of single mods off the lists](#missions-of-single-mods).
It has no effect on how a mission plays, and changes none of the game's files.

| Mission | Picture |
| --- | --- |
| The game's own: missions, tutorials and free flight | `pictures/missions/<mission>.jpg` beside the plugin |
| In your own missions folder | `preview.jpg` or `preview.png` in the mission's folder, next to its `.json` |
| In your own folder, without a picture | The plain map it is played on, from `pictures/maps` |
| From the Steam Workshop | Its author's picture, as before |

On the maps blue is your side. Where you can choose, Boscali is blue and Primeva red. Units that only appear later in a
mission are left out unless its objectives name them, so a map doesn't give away an ambush.

To see the game's own pictures again, set `Briefing Maps` to `false` in
`BepInEx/config/tanged123.missionpictures.cfg`. A picture is read when you select its mission, so none of this adds to
the start of the game.

[tools/mission-maps](../../tools/mission-maps/README.md) draws the maps. The game's own pictures are 600x335; ours are
1200x670, which stays sharp on a large screen.

## Missions of single mods

Many mods bring practice or demo missions of their own and put them among the game's. With a large pack they bury the
rest, so the lists leave them out: under Free Flight, Tutorials and Missions, and under Recent. What the game itself ships
decides, not a list of names, so this also covers mods added later. Your missions folder and the Workshop stay as they are.

Nothing is deleted or switched off. A mission that is left out still loads when something asks for it by name. To get them
back, set `Leave Out Missions Of Single Mods` to `false` in `BepInEx/config/tanged123.missionpictures.cfg`. The names are in
`BepInEx/LogOutput.log` after a mission list has been open: look for `missions of single mods left out`.

## Photos while you play

A mission folder may also hold a `preview-shots.txt` with the units to photograph:

```
# unit | degrees clockwise from its nose | camera angle above it | distance in unit lengths
PNS Yamato | 330 | 7 | 1.3
```

With the photos turned on, a separate camera photographs each unit while you play that mission, without the HUD and
without changing your view. The photos go to `BepInEx/MissionPictures/<mission>/`, each one up to twice:

- `far`: 20 seconds after the unit appears, wherever you are.
- `near`: when your view is within 6 km of it, where the game draws the sea and the ground in full.

A photo that exists isn't taken again, so delete it to get a new one. The modpack's missions
use drawn maps, so these photos are only for anyone who prefers one: cut it to 1200x670 and save it as the mission's
`preview.jpg`.

The photos are off by default, because each one draws the scene a second time for two frames and may cause a short hitch.
Turn on `Photograph Missions` in `BepInEx/config/tanged123.missionpictures.cfg` for a flight that is meant for them.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

`check/run.sh` runs the plugin with the game's own code outside the game. It needs Mono. Loading and taking pictures only
works in the game: look for `Photo saved` in `BepInEx/LogOutput.log`.
