# Star Front Carriers

Star Front (baanish, 0.1.6 or newer, checked with 0.1.8) lets each side launch a radar satellite and an orbital strike. Only its ASM-9A
Mjolnir reaches a satellite, and out of the box only the KR-67 Ifrit, from 0.1.8 on with its variants, and FS-12 Revoker carry it, plus Aryx's FS-41 Eclipse
and F-22E Strike Raptor and the FS-3 Ternion. This plugin adds eight superplanes, without changing Star Front's file.

| Aircraft | Station in the hangar | Where the missile sits |
|---|---|---|
| ADA-01B Adler | Inner Wing Pylons | On the back, between the engines |
| X-02S Strike Wyvern | Combined Weapon Bay | On the back, between the engines |
| XFA-27 Scarface | Centerline Belly Station | On the back, between the tails |
| ADF-01 Falken | Inner Wing Pylons | Under the belly, nose 6 degrees down along its slope |
| ADFX-02 Morgan | Centerline Heavy Pylon | Under the belly, on the centre pylon |
| ASF-X Shinden II | Inner Wing Pylons | Under the belly |
| CFA-44 Nosferatu | Ventral Weapon Bay | Under the belly |
| XF-72 Nightjar | Rear Weapon Bay | On the back; it doesn't fit into the bay, which then stays empty |

The missile is 6.5 m long and 0.64 m wide: on a normal wing pylon its middle would sit on the pylon, half inside the wing.
There is room for one, so only one station offers it, wherever it then sits.

This follows Star Front's own aircraft. On the back, as on the KR-67 and F-22E, the missile is thrown up at 8 m/s.
Under the belly, as on the FS-12, it drops at 4 m/s. All eight use the FS-12's adapter model,
upside down on the back. The Falken keeps its missile below because its laser comes out of the back.

One missile per flight: with Ace Combat Reloads it does not reload in the air, only at a base. That is the line
`Overrides = ASM-9A Mjolnir=0,1` in `BepInEx/config/AceCombatReloads.cfg`. Without it that mod treats the missile like the
Piledriver and gives 8 spares.

The launch rules are Star Front's, whose sight says what is missing until it shows OPTIMAL. For a satellite: above 60,000 ft,
nose at least 20 degrees up, target within 15 degrees and 120 km. For a climbing rocket: within 35 degrees and 60 km.

Star Front 0.1.5 and older keep their list of carriers differently. With those, 1.2.0 of this plugin adds nothing and says so
in the log.

## Where the numbers come from

`CentrePlaces.cs` holds the missile's middle for each aircraft. The positions were measured on the aircraft's own model
files, so that the adapter meets the fuselage and the missile, fins included, stays clear of the airframe and of the landing
gear and its open doors. How it looks and launches has not been seen in the game yet.

`LogOutput.log` has a line for each aircraft that got the missile, or for a station that is no longer there.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder> <StarFront.dll>` runs the plugin against the game's code and Star Front's own list of carriers,
outside the game. It needs `mono`, `mcs` and `dotnet`.
