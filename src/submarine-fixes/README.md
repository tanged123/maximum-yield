# Submarine Fixes

Makes the Submarine Pack (plugin `ddsd.leviathan`, checked with version 2.0.0) work in missions and with the other mods of
this pack. The mod's own file stays as its author made it.

**Submarines and their crews**

| The mod | With this plugin |
| --- | --- |
| Gives a crew only to the submarines it sends out itself. One that a mission places comes up to the surface and lies there. | It gets the same crew. If the mission places it more than 10 m down, it also stays down from the start. |
| A crew only attacks ships that its side already tracks, and a submerged boat has its radar down. | Every crew hears enemy ships within 12 km. |
| A crew surfaces to fire missiles at anything, even a truck, and with aircraft overhead. | On land it only fires at things worth 15 million or more. Ships come first, unless nobody has seen them for a minute. It stays down while an enemy attack aircraft is seen within 9 km. |
| With a leak, a crew only runs away, and it stays deep, where any leak sinks the boat. | It runs for 22 seconds, then goes back to work. If the pumps can win on the surface but not below, it comes up. |
| Crews only look out for torpedoes. | For depth bombs too. |
| Sends two submarines a side into every mission with deep water near an airbase, also in the RTS mode. | It sends none: only missions that place submarines have them. `Submarines In Every Mission` in `BepInEx/config/tanged123.submarinefixes.cfg` brings them back, except in a mission that places some of its own (Undertow's count too). |
| Makes its missiles, torpedoes and depth bombs from copies of the first fitting weapon it finds, with that weapon's explosion, flame, smoke and sound. With other mods installed that is one of theirs: Kalibr, Tomahawk and Burevestnik hits looked like the CFA-44's 5 kg micro-missile, a big orange dome, and did no blast damage. | It copies the game's own weapons, the same ones it finds without other mods. |

**Those who hunt them**

| The mod | With this plugin |
| --- | --- |
| Offers its sonobuoys, torpedoes and depth bombs only to aircraft that were in the game's list when it was loaded, and its anti-submarine rockets only to ships that were. | Later aircraft and warships (from 100 million) get them too. [Modpack Balance](../modpack-balance/README.md) still decides which aircraft show them. |
| The AI takes these weapons for ordinary bombs and drops them on tanks, sonobuoys included. | It keeps them for submarines. |
| AI aircraft forget a submarine as soon as it has moved 1 km from where it was heard. | They fly to that place for ten minutes and drop sonobuoys there until one hears it. |
| AI helicopters fly too low for the game's bombing run, so they never release a torpedo. | AI aircraft release one when it would enter the water within 2 km of a submarine they can hear. A HAAWC glides up to 9 km. One torpedo per submarine every 25 seconds. |
| Ships' anti-submarine rockets blow up half a second after launch, just above the ship that fired them. | They fly to the submarine and drop their torpedo beside it. |
| Ships fire them at any submarine or torpedo that was ever seen within reach, even when a mission has taken their ammunition away. | A ship needs ammunition in at least one weapon, a submarine that is heard right now, and 500 m of distance. One rocket per submarine every 25 seconds, from all ships together. Against torpedoes they don't wait. |

Not covered: ordinary ships and aircraft still can't fight Undertow's submarines, which only Undertow's own hunters find.

If a later version of the mod is built differently, the plugin leaves that part alone and says so in
`BepInEx/LogOutput.log`.

The log says `The Submarine Pack's own boats stay out of this mission` for each side that would have got some.

The mod's own log line says what it copied: `Game flight profiles: ballisticMissile1_info, AShM2_info, info_AShM1,
nuke=info_nuclearBomb1_strategic`.

## Submarines in a mission

- Place it as an aircraft of type `LVT_Borei`, `LVT_Leviathan`, `LVT_Belgorod`, `LVT_Ohio` or `LVT_Columbia`, with speed 0.
- A height of -57 puts its deck about 50 m down, which is where crews patrol. Open sea without a floor is fine.
- Write a loadout with one weapon per station. The standard one can hold nuclear missiles.
- Stay further than 28 km from bases that should survive, or give it torpedoes only: crews fire missiles at that range.
- The log says `<name> has a crew and starts submerged` for each boat. It also names every shot of a crew, every rocket of a
  ship and every buoy or torpedo that a hunting aircraft drops, and every five minutes what each crew is doing and how far the nearest enemy
  ship is.

[Sub Hunt](../../missions/sub-hunt/README.md) is an example.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <Submarine Pack DLL>
```

`check/run.sh` applies the plugin to the real mod and the game's own code outside the game. It needs Mono.
