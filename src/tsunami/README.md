# Tsunami

A nuclear blast in or just above the sea raises a wave that runs outwards.

- **Raised by** blasts from 0.5 kt over open water, up to 25 m above it at 1 kt and 100 m at 64 kt or more. At most two at a time.
- **Size** 6 m high for 0.5 kt, 22 m for 20 kt, 38 m for 250 kt. It gets lower on its way, runs 1.5 to 6 km at 75 m/s and weakens by
  itself in each direction where it meets land: about 300 m of flat ground take most of it, a cliff stops it.
- **Breaks** vehicles, buildings and low aircraft of both sides that stand lower than its crest. Aircraft parked on a ship count too.
  Ships, submarines, missiles and pilots on foot are spared, and ships don't rise with it.
- **Multiplayer**: the host decides about the damage. A player without the plugin doesn't see the wave.

It is one drawn object with about 2,500 points, and has no shadow. Each frame it checks the ground in 24 of its 192 directions and
breaks at most three units. When a wave is over, the log says what it cost: `Tsunami over: 14 units hit, 0.31 ms a frame ...`
(an example; the drawing itself isn't in that number).

Settings are in `tanged123.tsunami.cfg`: on or off, the smallest blast and the height.

`check/run.sh <game folder>` runs the numbers outside the game.
