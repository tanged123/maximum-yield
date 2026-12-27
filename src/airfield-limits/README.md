# Airfield Limits

Modded aircraft can only fly from airfields that are big enough for them, and land-based ones can't fly from ships. This
holds for players and for the AI.

The game never compares an aircraft with the runway. Each type of hangar has a fixed list, and mods add themselves to it.
A regional airport has the same medium hangar as a large airbase, so the 640 t C-31F could start from a runway of
1199 x 20 m.

## Airfields

The game's own aircraft are the benchmark. They stay where they are, and no rule is stricter than what the game does with
them.

| Aircraft | Needs |
| --- | --- |
| Any | A take-off runway as long as its own take-off distance, less 1% |
| Wider than 41 m | Also at least 1850 x 30 m. The C-75's shortest runway is 1883 x 30 m. |
| Wider than 60 m, and the B-52J | Also a hangar that takes the C-75 |
| Helicopters | A helipad. The game offers its own nowhere else on land. |

A helicopter pilot of the AI climbs straight up from where the helicopter appears. Undertow also offers its SH-52 Angler in
aircraft shelters, and there the AI's stood under the roof until their pilots gave up. So a modded helicopter now needs a
hangar that offers one of the game's helicopters, which on land are the helipads.

The B-52J is 56 m wide. Its mod lists it only for the medium hangar and makes it appear on the ground outside. The large
hangar's door is 80 x 20 m, so this plugin adds the B-52J there and lets it spawn inside (`LargeHangar.cs`).

Not affected: the game's own aircraft, vertical landers and planes that take off within 100 m. Ships have
[their own rules](#ships).

The rules use the size and runway numbers in the game, so new aircraft, maps and mission airbases need no change here.

### What changes

| Aircraft | Take-off | Span | No longer flies from |
| --- | --- | --- | --- |
| C-31F | 1200 m | 102 m | Maris Airport, Vigil Cay Naval Airbase, South Boscali General Aviation, Kuria Airbase |
| SB-150 Praetor | 1907 m | 77 m | Pathara Airport |
| MRB-100 Centurion | 1907 m | 44 m | South Boscali General Aviation, Pathara Airport |
| B-52J Stratofortress | 2200 m | 56 m | Every airbase without a large hangar, and Cliffline Airbase, Broken Atoll Airbase, Pathara Airport |
| P-220 Primrose | 1800 m | 35 m | South Boscali General Aviation |
| B-1B Lancer | 1200 m | 42 m | South Boscali General Aviation |
| PB-22 Trident | 1800 m | 27 m | South Boscali General Aviation |
| F-35A | 1200 m | 11 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| J-20A Weilong | 1200 m | 13 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| MiG-21K Koshchei | 1200 m | 7 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| JF-17 Thunder | 1200 m | 9 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| FR-80 Huntsman | 1200 m | 19 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| SB-3 Super Buccaneer | 1090 m | 13 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |

Unchanged: YAL-1, E-9 Blackout, P-5 Mako, MiG-29, Su-25, MC-260 Chimera, ADA-01B Adler, A-55B Evictor, J-36 Yulong, FS-3 Ternion, F-16XL, KR-44 Revenant, Su-57 Felon, F-15EX, EA-36, Su-33M, MiG-31B, ADFX-02 Morgan, CFA-44 Nosferatu, XFA-27 Scarface, ADF-11F Raven, F-16M King Viper, F-22E, YF-23, PW-Mk.I, FS-41 Eclipse, F-99 Shrike, OA-27 Cavalier, KR-33 Agni, A-10E, QS-46 Vandal, FQ-106 Kestrel.

- This is the audit of the game's 33 airbases, for aircraft whose hangars and numbers could be read from the mod's files.
  The Rafale M, ADF-01 and XFA-33B could not. The rules still apply to them.
- Blueprinter already kept its own aircraft, such as the PB-22 and the Centurion, out of South Boscali.
- Every aircraft in the audit keeps at least two airbases on each map where it had any.
- The AI couldn't land its 1200 m jets on the short strips either: it looks for a runway longer than the take-off distance.

## Ships

Many mods offer their jet wherever the game offers the KR-67, and the game's carriers have that one. So F-15s could fly from
carriers. Now a modded aircraft needs a tail hook that can be selected in the hangar. Some are decided by name, with
`hook_misleads` in their [record](../../units/README.md).

| No longer on ships | Why |
| --- | --- |
| F-15EX, F-15E, F-15D, F-35A, YF-23, JF-17, J-20A | Land-based in reality, no tail hook to select |
| F-16M | Land-based in reality. Its mod does give it a hook. |
| X-02S Strike Wyvern | Its description says it is land-based, without carrier equipment |
| KR-44 Revenant, KR-33 Agni | No hook, and nothing about ships in their descriptions |
| FS-20E, E/F-20G | Their mod calls the E a runway aircraft, and the G shares its airframe. Only the FS-20C has a hook. |

| Stays on ships | Why |
| --- | --- |
| Rafale M, Su-33M, FS-41, EA-36, XFA-27, CFA-44, FS-20C | Naval aircraft |
| F-22E | Has a hook. Counts as a future naval variant of the F-22. |
| ADFX-02 Morgan | Its mod fits it to carriers. It has no hook, so it has to brake on the deck. The game's own formula gives about 180 m at 24 t and 300 m at full weight, less while the ship moves. |
| SB-3, F-99, FR-80, KR-67B, KR-67-X2, KRB-67A, Kestrel | Have a hook |
| ASF-X, XFA-33B, PW-Mk.I, helicopters | Land vertically |
| Hydra, QS-46, OA-27 | A rocket-launched drone, a tiltrotor, and a light propeller aircraft like the CI-22 |

Not affected: the game's own aircraft, and the Aigaion, which launches its aircraft in the air. In the Modpack Test Range
everything still flies from ships.

## Settings

In `BepInEx/config/tanged123.airfieldlimits.cfg`. They apply at once.

| Section | Setting | What it does |
| --- | --- | --- |
| Airfield Limits | `Enabled` | Switches the airfield rules off |
| Airfield Limits | `Exempt` | Aircraft that may fly from any airfield their mod allows, by key, such as `C31F_Transport` |
| Carriers | `Enabled` | Switches the rules for ships off |
| Carriers | `Also Allow` | More aircraft that may fly from ships |
| Carriers | `Also Keep Off` | More modded aircraft to keep off ships |
| Carriers | `Anything Goes In` | Missions without the rules for ships |

`BepInEx/LogOutput.log` names each aircraft that was kept off an airbase or ship, and why.

## How it works

Many mods put their aircraft back into a hangar's list each time the game asks for it. So the plugin leaves the lists alone
and filters the answers of `Hangar.GetAvailableAircraft` and `Hangar.CanSpawnAircraft`, after all other mods. The rules are
in `AirfieldRules.cs` and `CarrierRules.cs`, and the exceptions by name in the aircraft's [records](../../units/README.md).

Mods that choose an aircraft for a hangar can ask `AirfieldLimits.Plugin.Allows(hangar, aircraft)` first.

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
dotnet run --project check/rules
check/game/run.sh <game folder>
```

`check/rules` tries the rules on every airbase and runs in CI. With `--table` it prints the table above. `check/game` runs
the plugin on the game's own code outside the game and needs Mono.
