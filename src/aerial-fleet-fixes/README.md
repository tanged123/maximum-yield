# Aerial Fleet Fixes

For the flying ships of the Macmillan superplanes by yamato2199: the carrier P-1112 Aigaion and its escorts P-1113 Kottos and P-1114 Gyges.
Written for version 2.0.59 of the Aerial Fleet. The author's files stay as they are, and none of them are here. Without that mod this
plugin does nothing.

## Escorts

Kottos and Gyges were about as easy to bring down as the much smaller [AC-91](../palisade-fixes/README.md), or easier. An escort is lost when
its hull or one wing section reaches zero, and two things made that quick:

- A missile with a 20 kg warhead cost such a section 7 to 16 of its 100 hit points.
- Everything that blew up inside took 15 to 45 more, whatever the armour: the bridge, an engine bank, a launcher. Five of the eight launchers
  on the back of Gyges were enough to lose it.

Both now count a quarter. Each of the two engine banks also takes about as much as one of the Aigaion's eight engines, because a single small
missile used to destroy it. Guns, launchers, jammers and radar are as easy to shoot off as before, so a fight still goes step by step.

| Hits by a 20 kg warhead until it is lost, by the game's blast rules and the real hull shapes | Before | Now |
| --- | --- | --- |
| Kottos, hull | 6 to 14 | 24 to 56 |
| Gyges, hull | 8 to 14 | 32 to 56 |
| Aigaion, an outer wing, unchanged | 34 to 80 | 34 to 80 |

These are sums, not test flights. They leave out what blows up inside, which makes the real number smaller.

## Aigaion

Three catapults and three helipads launch aircraft in flight, for players too, and they can land on it again. The mod lists them once, while the
game starts, so aircraft from mods that load later were missing. This plugin completes the list of each catapult and helipad by the
mod's own rules: under 26 m wide from the two side catapults, up to 58 m from the one in the middle, helicopters from the pads. Drones and
submarines are not added.

The lamps in its launch hall glowed but lit nothing, for two reasons. The game draws at most four lights on one object, and the whole 432 m
hull is one, so lights elsewhere on the ship and on the aircraft could take every place. The hall's own eight lights also had the strength
of those in a low hangar, 18 m above the floor. So this plugin cuts the hall out of the hull in five bays, each with its own four places,
hangs the eight lights in pairs along the hall, makes them as strong as the height needs, and gives walls and floor a faint glow for the
light they would throw back. It is still eight lights without shadows. By the same sums as the game's, the floor gets about ten times as much
light as before at best. Nobody has measured the frame time.

## Settings

`BepInEx/config/tanged123.aerialfleetfixes.cfg`: `Toughness` is how many times more damage the escorts' hull and wings take, 4 by default.
1 leaves them as their author made them.

## In the log

| Line | Meaning |
| --- | --- |
| `On: ...` three times: the escorts, the aircraft, the lamps | All is well |
| `The Aigaion's launch hall is lit: 8 lamps, N surfaces.` | Once, while the game starts |
| `The Aigaion's launch hall stays dark: ...` | The mod's own lamps or hull changed, nothing else is affected |
| `P1112_SpawnFixedPort: N aircraft, added ...` | What the catapult offers, once for each, when somebody first asks |
| `Off: ...` | That part doesn't fit the installed version of the mod. The others still work. |

## Check

```
src/aerial-fleet-fixes/check/run.sh <game folder> <P1112-P1114.AerialFleet.dll>
```

It needs the .NET SDK, `mono` and `mcs`, and runs the plugin against the real mod outside the game.
