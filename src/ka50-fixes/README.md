# Ka-50 Fixes

Makes the Ka-50 (`Ka50.dll`, plugin `local.blackshark.ka50`, checked with version 0.9.2) follow the same rules as the
pack's other helicopters. The mod's own file stays as its author made it.

| The mod | With this plugin |
| --- | --- |
| Puts 12 Ka-50s into a side's stock as soon as one of its airbases is looked at, whatever the mission says. | The stock comes from the mission and [Equalizer](https://github.com/tanged123/equalizer-mod), as for every other aircraft, so a mission's ban and money rules hold. |
| Offers it at every airbase from which any aircraft can take off vertically, jets included. | It stands in the hangars that take the game's own attack helicopter, the SAH-46 Chicane, on land and on ships. |
| Has no autopilot, because it flies on its own physics. If the computer launched one, its pilot would fail on every frame. | The computer can't launch it. The game then goes on to the next aircraft in stock. |
| Runs the springs of its landing gear only in flight. The hangar view puts aircraft on a layer that collides with nothing, so it falls through the floor there. | The same springs also hold it up in the hangar view. |
| Makes its rotor and turbine sounds from two short, dull loops that fade from 15 m on, so it is hardly heard from outside. | It plays the sounds of the UH-90 Ibis, the game's own helicopter with two rotors on one mast: rotors, turbines, another rotor sound in the cockpit and one for far away. They follow the Ka-50's rotor speed, turbine speed and power. Its warnings, voices, wind and gear sounds stay. |
| Has most of its textures at 4096 x 4096 pixels: about 600 MB while the game starts, and up to 155 MB more for each further livery that is worn. | They are 2048 x 2048, and 1024 x 1024 on its weapons and pilot: about 150 MB, and 20 MB for each further livery. The dials and labels of the cockpit stay at full size, so they can be read. |
| Gives every model tangents, which only relief maps use and it has none, and 4-byte triangle corners. | The models leave both out where they can: about 40 MB less, and they look the same. |

The mod's pictures already hold their own half-size copies. The plugin leaves out the largest one while the mod reads a file, and
drops the alpha channel where everything is opaque, which changes no colour. So nothing is compressed again or kept on disk.

Nothing else in the mod is changed. If a later version of it is built differently, the plugin leaves it alone and says so in
`BepInEx/LogOutput.log`.

## Settings

In `BepInEx/config/tanged123.ka50fixes.cfg`, `Smaller Textures` switches the smaller textures off,
`Smaller Models` the smaller models, and `Borrowed Rotor Sounds` the borrowed sounds. All take effect after a restart.

## Where the numbers are

Price, rank, radar cross section and the weapons it may select are set by [Modpack Balance](../modpack-balance/README.md),
as for every other aircraft.

## A smaller copy of the mod

The mod's DLL is 617 MB, and Blueprinter keeps an unpacked copy of its contents of the same size. Most of that is the full-size
pictures that this plugin leaves out anyway. `slim/slim.sh` makes a copy of the DLL without them:

```
slim/slim.sh <game folder> <Ka50.dll> <new DLL>
```

- The pictures are the ones the plugin makes, so the helicopter looks the same with either DLL. The full size is gone, so
  `Smaller Textures` no longer changes anything.
- The windows' picture becomes a compressed one of the same size, which takes 3 MB of memory instead of 22 MB.
- Pictures that the mod carries twice and never reads are emptied. On a graphics card older than DirectX 11, the cockpit would need them.
- The code, models, sounds and names stay as they are. At the end the script compares both DLLs and says what differs.

This is an agreed exception to the pack's rule that another author's files stay as they are, because no plugin can make a file smaller
on disk. The copy is the author's work, so it is not published here. When the mod is updated, run the script on the new version.
It needs Mono, and Python with UnityPy, etcpak and Pillow.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <Ka50.dll>
```

`check/run.sh` applies the real mod's patches to the game's own code outside the game, then this plugin, and checks what is
left. It also checks the smaller pictures and what the hangar view and the sounds need from the mod and the game. It needs Mono.
