# Takeoff Music

Chooses the music that plays when you take off, per aircraft. The aircraft mods' files are not touched.

Most aircraft keep their own track. By default the plugin changes these:

| Aircraft | Track | Why |
| --- | --- | --- |
| B-1B Lancer | Alkyon AB-4 | Its own is a joke song |
| F-15EX/MTD, JF-17 | KR-67 Ifrit, FS-20 Vortex | Both had the same pop song |
| MiG-21K | KR-67 Ifrit | Its own is a hard bass meme song |
| Rafale M | FS-12 Revoker | Its own is a song with vocals |
| Ka-50 | SAH-46 Chicane | It has none |
| MS-17 Poacher | Q-4D Hammerhead | It has none |
| QS-46 Vandal | VL-49 Tarantula | It has none |
| FQ-106 Kestrel | FS-20 Vortex | Its own asks for a song that 0.35 no longer has |
| MRB-100 Centurion | SFB-81 Darkreach | It has none |
| SB-150 Praetor | Alkyon AB-4 | It has none |

Every aircraft has an entry in `BepInEx/config/compat.takeoffmusic.cfg`, named after its unit key: `Original`, `None`
or one of the game's 15 tracks. A change applies at the next takeoff.

## How it works

The game asks for the track in `Aircraft.CheckRadarAlt`, and the plugin swaps it there. It never asks for an aircraft
without a track, so the last six in the table are given one. To cover another silent aircraft, give it
`takeoff_music` and `no_own_music` in its [record](../../units/README.md).

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` runs the choice of tracks outside the game. It needs Mono.
