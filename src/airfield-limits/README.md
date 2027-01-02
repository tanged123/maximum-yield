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
| Helicopters, and the RH-68 Sparrowhawk | A helipad. The game offers its own helicopters nowhere else on land. |
| Too long or too wide for a small hangar | A [hangar it fits in](#small-hangars) |

A helicopter pilot of the AI climbs straight up from where the helicopter appears. Undertow also offers its SH-52 Angler in
aircraft shelters, and there the AI's stood under the roof until their pilots gave up. So a modded helicopter now needs a
hangar that offers one of the game's helicopters, which on land are the helipads.

The RH-68 is a tiltrotor whose mod offers it in the VT-7's hangars. This plugin moves it to the helipads (`Guests.cs`). Its AI
pilot is a plane's, so it still rolls from the pad to the runway.

The B-52J is 56 m wide. Its mod lists it only for the medium hangar and makes it appear on the ground outside. The large
hangar's door is 80 x 20 m, so this plugin adds the B-52J there and lets it spawn inside (`LargeHangar.cs`).

The runway rules don't affect vertical landers and planes that take off within 100 m. No rule affects the game's own aircraft.
Ships have [their own rules](#ships).

The rules use the size and runway numbers in the game, so new aircraft, maps and mission airbases need no change here.

### Small hangars

An aircraft appears in the middle of its hangar while the doors are still shut. The KR-37 is 26.7 m long, so in an aircraft
shelter it stood in both doors at once and broke up. Now a modded aircraft that is longer or wider than the room inside isn't
offered there, whether it needs a runway or not.

| Hangar | Room, length x width | Too big for it |
| --- | --- | --- |
| Hardened Aircraft Shelter | 19.6 x 20.2 m | KR-37, XF-72 Nightjar, KR-44, YF-23, FR-88 Peregrine (22 m wide) |
| Small Underground Hangar | 20 x 20 m | KR-37, FS-3 Ternion, XF-72 Nightjar, KR-44, YF-23 |
| Aircraft Revetment | 24.4 x 21.2 m | FR-88 Peregrine |

The sizes come from the hangars' collision shapes. The game itself puts nothing longer or wider than 19 m in them. The medium and
large hangars have no such limit: the MRB-100 Centurion is 45 m long and the medium one about 44.5 m, and none of the logs checked shows it damaged
there. The B-1B's mod lets it pass through the walls.

### What changes

| Aircraft | Take-off | Span | No longer flies from |
| --- | --- | --- | --- |
| SB-3 Super Buccaneer | 1090 m | 13 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| JF-17 Thunder | 1200 m | 9 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| MiG-21K Koshchei | 1200 m | 7 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| Su-35S Flanker-E | 1200 m | 15 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| KR-44 Revenant | 1200 m | 14 m | Sandrift Airbase, Ashwood Auxiliary Airstrip, Hogshead Airbase, Baftan Airbase |
| P-220 Primrose | 1800 m | 35 m | South Boscali General Aviation |
| KR-37 Rosomakha | 180 m | 19 m | Sandrift Airbase, Ashwood Auxiliary Airstrip, Hogshead Airbase, Baftan Airbase |
| YF-23 Black Widow II | 600 m | 13 m | Sandrift Airbase, Ashwood Auxiliary Airstrip, Hogshead Airbase, Baftan Airbase |
| F-35A Lightning II | 1200 m | 11 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| J-20A Weilong | 1200 m | 13 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| PB-22 Trident | 1800 m | 27 m | South Boscali General Aviation |
| B-1B Lancer | 1200 m | 42 m | South Boscali General Aviation |
| B-52J Stratofortress | 2200 m | 56 m | Maris Airport, Vigil Cay Naval Airbase, South Boscali General Aviation, Cliffline Airbase, Broken Atoll Airbase, Kuria Airbase, Pathara Airport |
| FR-80 Huntsman | 1200 m | 19 m | Dustbowl Highway Strip, K92 Highway Strip, Opal Airport, Bifurca Airport, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| MRB-100 Centurion | 1907 m | 44 m | South Boscali General Aviation, Pathara Airport |
| SB-150 Praetor | 1907 m | 77 m | Pathara Airport |
| C-31F Heavy Transport | 1200 m | 102 m | Maris Airport, Vigil Cay Naval Airbase, South Boscali General Aviation, Kuria Airbase |
| FR-88 Peregrine | 1200 m | 22 m | Sandrift Airbase, Dustbowl Highway Strip, K92 Highway Strip, Ashwood Auxiliary Airstrip, Hogshead Airbase, Opal Airport, Bifurca Airport, Karst Airbase, Baftan Airbase, Murani Airbase, Bayer Airbase, Badlands Airbase, Tyrzo Airbase, Olis Airbase, Red Belt Airstrip |
| XF-72 Nightjar | 1200 m | 12 m | Sandrift Airbase, Ashwood Auxiliary Airstrip, Hogshead Airbase, Baftan Airbase |

Unchanged: OA-27 Cavalier, F-99 Shrike, QS-46 Vandal, RH-68 Sparrowhawk, A-10E Thunderbolt II, Su-25 Frogfoot, FS-9B Lawin, F-4E Phantom II, MiG-29 Fulcrum, F-16M King Viper, F-16XL Strike Viper, F-15EX Eagle II, KR-33 Agni, Su-33M Flanker-D, MiG-31B Foxhound, FS-3 Ternion, FQ-106 Kestrel, Su-57 Felon, F-22E Strike Raptor, J-36 Yulong, FS-41 Eclipse, A-55B Evictor, P-5 Mako, EA-36, E-9 Blackout, YAL-1 Airborne Laser, UC-48 Bustard, MC-260 Chimera, B-75 Mercator, CFA-44 Nosferatu, ADA-01B Adler, XFA-27 Scarface, ADFX-02 Morgan, ADF-11F Raven, PW-Mk.I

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

Not affected: the game's own aircraft, and the Aigaion, which launches its aircraft in the air. In the test ranges
(Modpack Test Range, and the one on Kaizen) everything still flies from ships.

## Settings

In `BepInEx/config/tanged123.airfieldlimits.cfg`. They apply at once.

| Section | Setting | What it does |
| --- | --- | --- |
| Airfield Limits | `Enabled` | Switches the airfield rules off |
| Airfield Limits | `Exempt` | Aircraft that may fly from any airfield their mod allows, by key, such as `C31F_Transport` |
| Carriers | `Enabled` | Switches the rules for ships off |
| Carriers | `Also Allow` | More aircraft that may fly from ships |
| Carriers | `Also Keep Off` | More modded aircraft to keep off ships |
| Carriers | `Anything Goes In` | Missions without the rules for ships. A name also counts for missions whose names start with it. |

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
