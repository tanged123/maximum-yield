# Stonehenge Duel

Gunmageddon's Stonehenge fires nuclear airbursts at every aircraft in sight, from up to 75 km and more, about every 25
seconds. This plugin turns it into a gun that pilots can beat, in missions that ask for it. Checked with Gunmageddon 0.0.44
and its Railgun Compatibility 1.39.0.

| The mod | With this plugin |
| --- | --- |
| Aims at every enemy aircraft and ship | Only at players |
| Sees everything in a clear line of sight | Not below 600 m above the sea, and not within 12 km of an airbase of the player's side |
| Fixes its aim 3 seconds before the shot | 5 seconds before |
| Warns with tones and a marker | Also with two radio messages: when it starts to aim, about 10 seconds before the shot, and when its aim is fixed |
| Fires about every 25 seconds | About every 50, or every 95 once its fire-control bunker is gone |

Diving below 600 m stops it until its aim is fixed. After that the shell goes to that fixed point whatever you do, so leave
it: the burst reaches about 1.5 km. It doesn't aim at the computer's pilots, but a burst next to them still kills them.

The numbers are in [`Rules.cs`](Rules.cs). In multiplayer only the host's copy decides.

## Using it in a mission

End the gun's unique name with `(duel)`, such as `Stonehenge (duel)`. A Stonehenge with another name stays as the mod made
it. The log says `<name> plays by the duel's rules`. [Superweapon](../../missions/superweapon/README.md) is an example.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder> <Gunmageddon folder>
```

`check/run.sh` applies the plugin to the real mod outside the game and tries the rules. It needs Mono.
