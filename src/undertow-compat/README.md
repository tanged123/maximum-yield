# Undertow Compat

Joins [Undertow](https://github.com/worldfish5212-design/Undertow) (plugin `com.undertow.core`, checked with 0.11.1, MIT) and
the Submarine Pack (plugin `ddsd.leviathan`, checked with 2.0.0). In this pack players fly aircraft and the computer sails the
submarines, so Undertow brings the hunters and both mods bring boats to hunt. Neither mod's files are changed.

| Part | What it does |
| --- | --- |
| `AirOnly.cs` | Nobody can take the helm of a submarine. Undertow's boat picker, the "Submarine dock" button in the hangar, the loading tips about sailing and its two missions that need the helm are left out. "Silent Hunt" and "Abyssal Lance" stay. |
| `Boats.cs` | Undertow's sonar, sonobuoys and magnetic detector find the Submarine Pack's boats. They are louder when they are large, fast, flooded or launching. A good sonar fix (within 1.2 km) also puts the boat on its hunters' ordinary map. |
| `Weapons.cs` | Undertow's torpedoes home on the Submarine Pack's boats and its depth charges damage them. The Submarine Pack's underwater explosions damage Undertow's submarines. |
| `Ocean.cs` | With [Nuclear Ocean](https://github.com/SonPamungkas/nuclear-ocean) (checked with 1.0.2) installed, Undertow's submarines float as the game has it. Otherwise that mod sinks them as soon as they dive. |
| `Reloads.cs` | With [Ace Combat Reloads](https://github.com/tanged123/Ace-Combat-Style-Reloads-For-Nuclear-Option), a reload in flight puts back only the torpedoes and depth charges that are due. Undertow itself filled every rack at once, and bought new sonobuoys whenever any weapon reloaded. Sonobuoys come back at a base. |

What still differs: the Submarine Pack's own sonobuoys don't hear Undertow's submarines; Undertow's do. The briefing of
"Abyssal Lance" mentions the helm key for the PALA side.

If a later version of one of these mods is built differently, the plugin leaves that part out and says so in
`BepInEx/LogOutput.log`.

## Keys

`com.undertow.core.cfg` goes into `BepInEx/config`. It moves Undertow's sonar keys away from those that the game and other mods
use, and takes the helm keys away.

| Key | Sonar station |
| --- | --- |
| Scroll Lock | Sonar page |
| Keypad * | Range of the plot |
| Keypad Enter | Lower or raise the dipping sonar |
| Keypad / | Next depth for the dipping sonar |
| Keypad . | Mark a suspected submarine |
| J | Next track |
| 7 | Active sonar |
| 8, 9, 0 | Drop a buoy, its kind, its depth |

## Build and check

```
dotnet build -c Release "-p:GameDir=<game folder>/" "-p:Undertow=<Undertow.Core.dll>" "-p:SubmarinePack=<its DLL>"
check/run.sh <game folder> <Undertow.Core.dll> <Submarine Pack DLL> <NuclearOcean.dll>
```

`check/run.sh` runs the plugin on the real mods and the game's own code outside the game. It needs Mono.
