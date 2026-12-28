# Drone Orders

Fits the drones of [C-75 Mothership](https://github.com/0reo1/Project-C-75-Mothership) into the pack. That mod lets the
C-75 Mercator launch Q-4D Hammerheads, give them orders, and take them back aboard to be rearmed. Its file stays as its
author made it, and without it this plugin does nothing.

## Giving orders

Hold **O** in a C-75, point with the mouse and let go: attack the selected target, escort me, hold here, hunt freely,
come home, launch all, or choose which drones the next order is for. On a gamepad the same wheel is in the game's own
radial menu. The orders and the wheel are the mod's.

## What the plugin changes

- **Key.** The mod's own key, C, is Free Look in the pack, so its default becomes O. A key you chose yourself stays:
  `WheelKey` in `BepInEx/config/c75.mothership.cfg`.
- **List.** The drones that are out are listed in the pack's HUD, in the bottom left corner, one line each: number,
  class, what it does, rounds left and fuel. A drone that is lost, empty or low on fuel stands out. Nothing shows without
  drones. NOWT draws the list. Without NOWT, and beside the open map, the mod's own list shows instead.
- **Messages.** The mod reports every step of every drone. What the list shows is left out. A loss, a drone without
  weapons or fuel, an order that can't be carried out, and the last reload are still reported.
- **Aircraft limit.** The mod takes the drones of a side's first two computer-flown carriers out of the count that
  decides whether that side may send out another aircraft. The plugin makes sure this happens before Equalizer and NOWT
  read the count.

## For other plugins

- `DroneOrders.DroneList.Draw`: set it to receive the lines of the list and which of them are warnings, five times a
  second while the player flies a carrier. The lines are old once they stop coming.
- `DroneOrders.Carried.Is(aircraft)`: true for a drone that a carrier launched, on the host. Theater Command uses it so
  that such drones take no supply of their own.

- `DroneOrders.Calls.Heard`: set it to hear what a drone would say on the radio, such as `attack`, with the drone's
  number, or 0 for several at once. Only the pilot of the carrier gets these. Radio Director speaks them.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder> <MercatorStealthPods.dll>` runs the plugin against the code of the installed game and of the
mod, outside the game. It needs `mono`, `mcs` and `dotnet`. It checks the key, the texts, and that every part of the mod
that the plugin needs is there. It does not cover how anything looks or flies.
