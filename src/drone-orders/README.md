# Drone Orders

One set of orders for every drone that belongs to an aircraft. The orders, the wheel and the arms that catch a drone in
flight come from [C-75 Mothership](https://github.com/0reo1/Project-C-75-Mothership), which has them for the C-75 Mercator. This
plugin brings them to the pack's other carriers, to drones that take off with a fighter, to the computer's aircraft and to the
RTS mode. The mod's file stays as its author made it, and without it this plugin does nothing.

| Aircraft | Its drones |
| --- | --- |
| C-75, C-31F, Praetor, Bastion, B-75 | Launched, taken back aboard and rearmed in flight |
| The same carriers with the FQ-102 Hydra | The same, one Hydra where a Q-4D would hang |
| MC-260, Centurion and others with drones on a rack | Launched, then land at a base when called home, and are paid back |
| Modern fighters | Two Q-4D or FQ-102, or one FQ-20A or FQ-106, and the J-20S twice as many. Picked at the "Wingmen" station, they take off from the same airbase and join |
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

## The Hydra on carriers

The mod's arms know only the Q-4D. `Hydras.cs` shows them where a Hydra hangs, where the bar on its back is, and how its wings and
rudders fold. Folded it is a little smaller than a Q-4D, so it fits wherever one does.

- **A bay keeps its type.** A Hydra only comes back to a bay that held a Hydra, and a Q-4D to one that held a Q-4D. With both types
  aboard, the C-75's hold for spare drones stays empty, and a drone whose bay is taken lands at a base.
- **No change of class.** A Q-4D can go out again as another class. A Hydra goes out as what it was.
- **The MQ-53L Mantis** ([Mantis](../mantis) 1.1.0) follows the same rules: it folds, keeps its bay and isn't re-armed as another class.
- **Speed.** A Hydra or a small Mantis flies about 180 m/s at most. It can't catch a carrier that is faster, so slow down to get it back.
- **Which carriers offer it** is up to Modpack Balance (`DroneBays.cs`), which also has the place where it hangs. To leave the Hydra
  out again, go back to a Drone Orders before 1.3.0: Modpack Balance then hides it on these carriers.

The FQ-106 and FQ-20A don't fold and fit no bay.

## Wingmen

`Wingmen.Leaders` lists the fighters that can bring drones:

- **Two light drones or a heavy one:** the fifth and sixth generation and the superplanes. F-35A, F-35C, F-22E, YF-23, FS-20, FS-20C,
  FS-20E, E/F-20G, KR-67, KR-67B, KRB-67A, KR-67-X2, KR-44, FS-3, Su-57, J-36, FS-41, ASF-X, EA-36, FR-80, CFA-44, X-02S,
  ADA-01B, ADF-01, XFA-27, ADFX-02, XFA-33B, FR-88, Su-57M, F-35B.
- **Twice as many:** the J-20S, whose second pilot looks after them. It can also bring four light drones or two heavy ones.
- **Two light drones:** FS-12, F-15EX, Rafale M, JAS 39E, Su-35S, J-16, KF-21, Su-47.
- **Only as an ace's aircraft:** the J-20A and the J-35. The J-20A's own plugins want exactly its six stations and refuse to start with a
  seventh. The J-35's then stop filling its weapon lists and refuse its tail hook. So neither gets a choice in the hangar (`Wingmen.WithoutStation`).
  The J-20S has the J-20A's plugins but does get one: `HideFromJ20` shows them its stations without ours.
- **None:** the ADF-11F has drones of its own, nothing keeps up with the XF-72, and the PW-Mk.I isn't tested with them.

The choice names the job, as in the bays of the big carriers: a Q-4D (Strike) has the same weapons and costs the same in both
places. The heavy ones take the pack's ready-made loadout for air combat or for strikes.

They are paid for when the fighter starts. Each one rolls out of the free hangar nearest to the fighter's, if the fighter would fit in
there too, takes off and turns to its fighter at 80 m above the ground. From the hangar into the air takes a lone drone about 40 to 145
seconds. The pilot is told when they roll, when one is airborne, and when it has joined.

A drone appears 1.2 km behind the flying fighter instead when there is no other way:

- the fighter started in the air, or the airbase was lost
- a ship can't launch that drone, or the base has no runway for it
- no hangar was free for 60 seconds
- it was lost on the ground, or didn't take off within 180 seconds (260 once it has reached the runway)

If the fighter is lost, the drones that don't fly yet are paid back, and so is a drone that lands. The log has a line every 15 seconds
about each drone on the ground. A jammed FQ-20A keeps its last order until the link is back.

One computer-flown fighter in four brings a light pair, from its side's own stock and at most four such drones for each side.
They count as aircraft of that side.

Many missions leave only a few aircraft on the hangar list. That list decides what a player can fly, so a player's fighter still
brings drones that aren't on it. The computer and aces keep to the list, and where Equalizer gives each side its own arsenal, nobody
gets the other side's drones.

The station is always the last one and nothing hangs there. Some mods count the stations of their own aircraft, so `Wingmen.OtherMods`
hides it from them for a moment, and adds it again if one takes it off. Before a fighter is added to the list,
search its plugins for an exact number of `hardpointSets`, also in DLLs that are packed into another DLL. The Vortex mod refuses an
aircraft that its settings hide, as the pack does with the FQ-20A, so that rule is lifted while a wingman asks for a hangar.

### Paint

A drone wears the standard paint of its leader's side, Boscali (BDF) or Primeva (PALA): wingmen, aces' drones and those from a
carrier's racks (`Paint.cs`). The leader's own livery decides, by its faction or the side named in its title. If it belongs to
neither, the side that the leader fights for does. The C-75 Mothership mod paints the C-75's own drones like the C-75. A drone
without a livery of that side takes one from the livery files, by the side in its title: the game's Q-4D has only a black one.
Without such a file it stays as it is. The log says which livery each drone got and why.

### Aces

The squadrons of NO Aces High appear in the air, so their drones do too: behind the ace, after the squadron's intro. Any ace in a
fighter of the list above may bring them, also in the RTS mode and on the test range.

| Tier of the squadron | Who brings drones | Which |
| --- | --- | --- |
| 1 | One pilot, one time in four | A light pair for air combat |
| 2 | One pilot, every other time | The same, or a Guardian or Jammer pair, or a heavy one |
| 3 | The leader always, a second pilot every other time | As in tier 2 |

There are at most four in a squadron and eight at once, and a squadron of six or more has one pilot with drones. They guard their ace until
it attacks, then go for its target. They count as aircraft of that side. When the ace leaves the map they leave too; when it is shot down
they fight on. Aces in carriers with bays use those instead. Numbers: `Aces.Brings` and `Aces.Suits`.

## The computer's aircraft

A carrier with three drones or more out keeps one that fights aircraft beside it. The drones of a fighter or an ace attack its
target, and hunt when it has none.

In the RTS mode the drones work for the task of their carrier: they hunt in its patrol area, fight aircraft, go for ground
targets or stay aboard, while the carrier stays 15 to 26 km short of the area. The commander can also send them somewhere,
keep them close or recall them.

For other plugins: `DroneOrders.Carried.LeaveOut(carrier)` keeps all drones of one carrier out of its side's aircraft limit. Whoever calls
it has to limit them. `DroneOrders.Carried.Prey` can be set to choose what the hunting drones of a computer-flown carrier attack.

## In the log

Every launch, order, return, reload and loss is one line, such as `C-75 Mercator (player): Drone 2 recovered, rearming`.
Carriers that the computer flies say `(computer)`.

## For other plugins

- `DroneOrders.Hosts`: gives a carrier of another mod the same orders. `Add` names the carrier and how its plugin launches drones and
  takes them back, `Join` puts a drone in the air under its orders, `Leave` ends them, and `Livery`
  is the paint of the carrier's side. Its plugin must not steer a drone in between.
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

`check/run.sh <game folder> <MercatorStealthPods.dll> [other DLLs]` runs the plugin against the code of the installed game and of the
mod, outside the game. It needs `mono`, `mcs` and `dotnet`. It checks the key, the texts, and that every part of the mod
that the plugin needs is there. With `VortexConventional.dll` it also checks the rule about hidden
aircraft. It does not cover how anything looks or flies.

What only the game can show: how the drones look in the arms of the larger bays, how the computer flies an FQ-20A or the
Raven's drones in formation, and how wingmen taxi behind their leader.
