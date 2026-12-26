# Submarine Fixes

Makes the Submarine Pack (plugin `ddsd.leviathan`, checked with version 2.0.0) work in missions and with the other mods of
this pack. The mod's own file stays as its author made it.

| The mod | With this plugin |
| --- | --- |
| Gives a crew only to the submarines it sends out itself. One that a mission places comes up to the surface and lies there. | It gets the same crew. If the mission places it more than 10 m down, it also stays down from the start. |
| A crew only attacks ships that its side already tracks, and a submerged boat has its radar down. | A mission's submarine hears enemy ships within 12 km. |
| Sends out submarines of its own in every mission. | Not in a mission that places some, so the mission decides how many there are. Submarines of the mod Undertow count too. |
| Offers its sonobuoys, torpedoes and depth bombs only to aircraft that were in the game's list when it was loaded, so not to the P-5 Mako or other aircraft that are added later. | Later aircraft get them too. [Modpack Balance](../modpack-balance/README.md) still decides which aircraft show them. |

If a later version of the mod is built differently, the plugin leaves that part alone and says so in
`BepInEx/LogOutput.log`.

## Submarines in a mission

- Place it as an aircraft of type `LVT_Borei`, `LVT_Leviathan`, `LVT_Belgorod`, `LVT_Ohio` or `LVT_Columbia`, with speed 0.
- A height of -57 puts its deck about 50 m down, which is where crews patrol. Open sea without a floor is fine.
- Write a loadout with one weapon per station. The standard one can hold nuclear missiles.
- Stay further than 28 km from bases that should survive, or give it torpedoes only: crews fire missiles at that range.
- The log says `<name> has a crew and starts submerged` for each boat.

[Sub Hunt](../../missions/sub-hunt/README.md) is an example.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <Submarine Pack DLL>
```

`check/run.sh` applies the plugin to the real mod and the game's own code outside the game. It needs Mono.
