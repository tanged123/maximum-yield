# Hidden Aircraft

Leaves aircraft variants out of the hangar when their mod has no setting for it. The mods' files are not touched.

Hidden by default:

| Key | Aircraft | Mod | Why |
| --- | --- | --- | --- |
| `JP_C75V` | C-75V, vertical take-off | Mercator Family | Overlaps the C-75 and the Courier |
| `JP_C75S` | C-75S, fast transport | Mercator Family | Overlaps the C-75 and the Courier |
| `JP_KC75T` | KC-75T, propeller tanker | Mercator Family | Slower copy of the KC-75 |

To change the list, edit `Keys` in `BepInEx/config/tanged123.hiddenaircraft.cfg`.

It also leaves the 0.5 kt howitzer shell (`jp_bg280g_155n`) out of the BG-280 Bastion's armament organizer. The setting is
`Hidden Weapons`. Modpack Balance hides nuclear loads in the hangar's lists, but the organizer has a catalog of its own.

It also hides four vehicles from the encyclopedia and the editor's supply lists: the MC-260's own radar container
(`MC260_RadarContainer`), Boltstrike launcher (`MC260_SAMTurret1`), StratoLance launcher (`Aryx_MC260_R9SAMLauncher`) and
munitions truck (`Aryx_MC260_HLT-ML`). They cost and do the same as the game's own, so every list had them twice. The MC-260
still carries them. The setting is `Keys` under `Hidden Vehicles`.

The Vortex and Ifrit families have their own `Variants` settings, which are used instead. They also stop those variants
from being bought.

## Vortex variants that are hidden are not built

The Vortex mod builds all eleven variants at every start, also the ones its settings hide. In a start with this pack the
FS-20T, FS-20NA and FS-20EX took about 3 seconds and up to 0.8 GB. `VortexVariants.cs` skips the hidden variants that no
other one is made from (FS-20T, NA, CHS, AHS, EX, FQ-20A and FQ-20AN). The mod then logs an error that its catalog is incomplete,
which is expected. The mod makes the FQ-20AN only when the FQ-20A is there, so the FQ-20A is only left out when both are
hidden. A mission that places one of these needs `Skip Hidden Variants` off, with a restart.

**Multiplayer.** The Vortex mod starts it only when all its variants are there, and only lets players meet whose fingerprints
of aircraft, weapons and mods match. `VortexMultiplayer.cs` lets it start without the skipped variants and adds their names
to the fingerprint, so the host and every player need the same variants hidden and the same setting. If it is still
refused, the box says what to change.

## Ifrit variants that are hidden are not built

The Ifrit mod does the same. `IfritVariants.cs` leaves out the hidden ones of the KR-67NG, KR-67Z, KR-67U, KR-67EKT and
KRB-67B, which took about 0.7 seconds and 110 MB in a start with this pack. The KR-67B, KRB-67A and KR-67-X2 are always
built. The mod builds the KR-67Z only after the KR-67NG, so the KR-67NG is only left out when both are hidden.

Other mods that list all of the game's aircraft, such as the RTS mode, no longer find the hidden ones either.
In multiplayer every player needs the same ones hidden, because the game numbers its aircraft in
order. A mission that places one needs `Skip Hidden Variants` under `Ifrit Family` off, with a restart.

## How it works

The hangar and the mission editor's supply lists ask the game's `UnitDefinition.NotAllowed` about each aircraft. The
plugin answers "not allowed" for the hidden ones. Placing the aircraft of a mission asks `IsAllowed` instead, which is
left alone, so a mission that uses a hidden aircraft still works.

The Bastion's catalog asks its own `IsItem` about every weapon before it lists, measures or mounts it. The plugin answers
"no" for the hidden ones.

- The Mercator's hidden aircraft are still loaded. They cost little, as they are made from the game's own C-75, and the mod
  allows multiplayer only when all of them are there.
- It does not control the AI. Equalizer keeps the AI away from the variants that are `hidden` in [`units/aircraft.toml`](../../units/aircraft.toml).

## Which versions of the mods it fits

FS-20 Vortex Family 0.8.2.6 and KR-67 Ifrit Family 0.1.16, whose code moved from the namespace `Japensou` to `JpT`. With an
older version the variants are still hidden, but built.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
check/run.sh <game folder>
```

The check runs the plugin on the game's own code outside the game. It needs Mono. Pass a folder with the DLLs of the
Courier, the Vortex and the Ifrit family as a second argument to check those parts too.
