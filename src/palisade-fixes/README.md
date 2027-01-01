# Palisade Fixes

Fits the [AC-91 Palisade](https://github.com/Leopodeo/NOAirborneCarrier), a flying carrier by Leopodeo, into the pack. Written for its version
1.3.0. The author's files stay as they are, and none of them are here. Without the AC-91 this plugin does nothing.

## What it changes

| Part | Setting |
| --- | --- |
| **No own screens.** The mod's panel on the End key, its button in the hangar, its map box that calls a computer-flown AC-91 and its two exercises are off. The switches in its cockpit stay, and so do the map's buttons to take off from a carrier in the air. | `Own Panels` |
| **Hangars as stations.** What flies in the port and starboard hangars is chosen in the hangar like a weapon. | `Choose As Loadout` |
| **The drone orders.** Its Q-4D follow the same wheel as the drones of the other carriers ([Drone Orders](../drone-orders/README.md) 1.2.5 or newer) and wear the paint of their side. | `Same Orders` |
| **At most 24 out.** That many aircraft without a player may be in the air from one AC-91, of 48 aboard. | `Most Out At Once` |
| **Air start.** On the test range the AC-91 can be flown with NOWT's "Air start". That map has no runway wide enough for it. | none |

The settings are in `BepInEx/config/tanged123.palisadefixes.cfg`. Each part is on its own: if one doesn't fit the installed version of the mod,
it stays off and the log says so.

## The hangars

Each takes one of these: five CI-22, four T/A-30, eight or 24 Q-4D for aircraft or for ground targets, four or eight FS-20. A new pilot
finds eight Q-4D (A2A) to port and five CI-22 to starboard.

- **Price:** what the aircraft cost alone, paid with the plane. Without this, sixteen FS-20s came for free.
- **Worth in flight:** what is still aboard. So rearming doesn't charge for the hangars again, and whoever lands the carrier gets back what is
  left. Aircraft that were lost are gone, and aircraft of others that land aboard pay nothing.
- **Not refilled:** rearming at a base loads weapons, not aircraft.
- **A player who takes a seat** in one of the aircraft pays for it, as at any airbase.
- **Missions:** an aircraft that the mission forbids isn't offered. Old loadouts and missions without these stations get empty hangars.

## Who flies what

| Aircraft | Flown by |
| --- | --- |
| Q-4D of a carrier with a player | The mod for the first 12 seconds and 300 m, then Drone Orders, then the mod again on the way in |
| Aircraft with pilots | The mod's escort: beside the carrier, and at enemies within 18 km of it |
| Everything of a computer-flown AC-91 | The mod's escort |

If an approach is broken off, the drone waits beside the carrier and tries again.

## In the log

| Line | Meaning |
| --- | --- |
| `On: ...` / `Off: ...` | A part works, or doesn't fit this version of the mod |
| `AC-91 Palisade: two hangars to fill, 8 choices each.` | The stations are there |
| `AC-91 Palisade has aboard: ...` | What this carrier took along |
| `AC-91 Palisade has the drone orders.` | Its pilot can use the wheel |
| `Drone 1 of the AC-91 follows its orders.` | A launched drone is clear of the carrier |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
src/palisade-fixes/check/run.sh <game folder> <NOAirborneCarrier.dll> <DroneOrders.dll> <NOWT.Core.dll> <NOWT.UI.dll>
```

The check runs every patch on the real code of the game and the mods, outside the game. It needs `mono` and `mcs`. It can't fly.
