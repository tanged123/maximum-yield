# Drone Orders

One set of orders for every drone that belongs to an aircraft. The orders, the wheel and the arms that catch a drone in
flight come from [C-75 Mothership](https://github.com/0reo1/Project-C-75-Mothership), which has them for the C-75 Mercator. This
plugin brings them to the pack's other carriers, to drones that take off with a fighter, to the computer's aircraft and to the
RTS mode. The mod's file stays as its author made it, and without it this plugin does nothing.

| Aircraft | Its drones |
| --- | --- |
| C-75, C-31F, Praetor, Bastion, B-75 | Launched, taken back aboard and rearmed in flight |
| MC-260, Centurion and others with drones on a rack | Launched, then land at a base when called home, and are paid back |
| F-35A | Two Q-4D or FQ-102, or one FQ-20A or FQ-106. Picked at the "Wingmen" station, they take off from the same airbase and join |
| ADF-11F Raven | Its weapon drones follow orders for the few minutes they fly. They can't land, so "come home" brings them back beside it |

## Giving orders

Hold **O**, point with the mouse and let go: attack the selected target, escort me, hold here, hunt freely,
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

## Wingmen

The price is that of the drones and is paid when the fighter leaves the hangar. A drone that finds no free hangar within 150
seconds is paid back, and so is one that lands. One computer-flown F-35A in three brings two light drones, from its side's own
stock. A jammed FQ-20A keeps its last order until the link is back. `Wingmen.Leaders` lists the fighters that can bring drones.

## The computer's aircraft

A carrier with three drones or more out keeps one that fights aircraft beside it. The drones of a fighter or an ace attack its
target, and hunt when it has none.

In the RTS mode the drones work for the task of their carrier: they hunt in its patrol area, fight aircraft, go for ground
targets or stay aboard, while the carrier stays 15 to 26 km short of the area. The commander can also send them somewhere,
keep them close or recall them.

## In the log

Every launch, order, return, reload and loss is one line, such as `C-75 Mercator (player): Drone 2 recovered, rearming`.
Carriers that the computer flies say `(computer)`.

## For other plugins

- `DroneOrders.Command`: the RTS mode's side. `Running` and `TaskOf` are set by the command view, and `Send`, `Keep`, `Recall`
  and `Release` give a carrier's drones an order or end it. Only on the host. Theater Command uses it.
- `DroneOrders.Calls.HeardFrom`: like `Heard` below, for a carrier that no player flies, on either side. Only on the host.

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

What only the game can show: how the drones look in the arms of the larger bays, how the computer flies an FQ-20A or the
Raven's drones in formation, and how wingmen taxi behind their leader.
