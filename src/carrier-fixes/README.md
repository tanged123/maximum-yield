# Carrier Fixes

Carrier handling fixes for modded ships and jets. The other mods' files are not touched.

| Fix | Cause |
| --- | --- |
| Landing gear no longer collapses at the catapults of the Type 004 and Charles de Gaulle | Both ships switch on an invisible trigger box around each catapult's start. Landing gear counts triggers as ground, so a wheel rolling in is pushed up by about half a metre, more than most gear can take. The FS-41 mod's own carriers keep that box off, and its catapults work without it. |
| AI pilots on the FS-41 mod's catapults no longer eject on deck over a scratch | Those pilots leave at the first damage of any kind to the cockpit and at the first lost part, however small. On the Type 004 that cost every XFA-27 and most KR-67s seen in the logs. Now a bump that leaves half of the cockpit's hit points doesn't count, nor do lost parts with less than 3% of the weight and wing area. Broken landing gear, hits by weapons and a jet that can't get going still do. |
| A tail hook that is up no longer throws sparks while its aircraft taxis | Ground that a raised hook touches pushes it up further, past the position in which the game lets it rest. It then never rested, and sparked for good. This concerns the game's own hook, so any aircraft that has one. |
| An F-35A nobody has sat in shows its nose gear and canopy glass | The mod thinks it is seen from the cockpit while any of the FS-12's interior parts is on, and leaves those pieces to the cockpit camera. One such part is on from the start, so they were missing in the encyclopedia and on AI aircraft. |
| The J-36's landing gear breaks as late as the game's own | Its struts may compress only 0.2 m. That holds its weight, but the main gear breaks at a touchdown of about 4 m/s. The limit is now 0.4 m, which gives 8 to 9 m/s, like the FS-12. |
| The MiG-29, MiG-29SMT and A-10E have stronger landing gear | AI pilots kept wrecking them on take-off: the nose or tail came down hard and a leg snapped off. Their springs and dampers are 1.5 times as stiff, and a strut breaks only near the end of its travel. The MiG-29's main gear now survives a drop at about 17 m/s instead of 10. |
| Aircraft no longer lose undamaged parts during and after the Aces High intro | The game centres the world on the camera. An aircraft of separate parts on breakable joints shakes itself apart 60 km from it. The game makes other aircraft one body at 22 km, but not at once, and never the player's. Beyond 22 km, joints now cannot break unless something hits the aircraft. |
| A J-20 keeps its flight controls while its joints cannot break | The J-20 checks its own joints and switches its controls off for good when one is stronger than its author made it. Up to 1.3.0 the fix above set that off, and AI J-20s dived into the sea with the stick pulled. The check now waits until the joints are back to normal. |
| The Charles de Gaulle's red and green lights sit on its bow and island | The ship is built from the Penumbra, with a new hull. The lights only move in with the ship's length, so two of them hung in the air where the Penumbra's island would be. The deck's landing lights are the mod's own and stay as they are. |
| The MiG-21K no longer sits back on its tail in the encyclopedia, or when the AI taxis it far from the camera | Far from the camera the game puts each part's weight at the part's origin. Nearly all of this mod's origins are at the middle of the aircraft, so with empty tanks its weight was 13 cm behind the main wheels. The parts now weigh where their shapes are, as they always did near the camera: 22 cm ahead. Weight, fuel and your own flying stay the same. |
| The MiG-21K no longer falls back onto its tail with missiles or bombs, in the hangar or on the ground | The game pushes an aircraft up at the top of each strut, not where the wheel touches the ground. This mod's main legs lean, so that point is 25 cm ahead of the wheels' own place, just where the weight is with missiles under the wings. The main legs now hold it up 0.5 m further back, which leaves about a tenth of the weight on the nose wheel, as on the real one. The wheels stay where they are drawn, and nothing changes in the air. |
| AI MiG-29s, MiG-29SMTs, Su-34s and F-4Es no longer flip onto their backs just after take-off. The Su-35S, F-22E, KRB-67A, F-16XL, ADFX-02, J-16 and KF-21 are as steady far from the camera as nearby | Far from the camera the game lets each part's lift act at a point its author placed. On these jets the points of the inner wings are 1.4 m too far forward and those of the tail 0.7 m too close, so the nose rises on its own and full nose-down controls can't stop it. The others have the same in a milder form. The lift now acts where the parts are, as it always did near the camera. See below. |
| A log line at the menu with the aircraft that have the least weight on the nose wheel | Adds up each aircraft's parts, fuel and ready-made loadouts the way the game does far from the camera, and warns about any that would sit on its tail. |
| A log line when a wheel breaks on your own aircraft, on any MiG-29 or A-10E, or on an AI jet on its way to a catapult | Says what the wheel stood on and how far it was compressed. The game itself logs nothing. |
| A log line when an AI pilot gives up a jet before a catapult launch | Names the damage, the lost parts and how long the jet stood. What damaged the jets on the Type 004 is not known yet. If it is their landing gear, they are still lost, and this line and the one above say so. |

Each has a setting in `BepInEx/config/tanged123.carrierfixes.cfg`. A mod that is missing or has changed is skipped
with a line in the log.

## Which jets are affected

A wheel breaks when its strut compresses further than its limit. These are the main wheels at maximum takeoff weight,
standing still, calculated from the mods' own numbers:

| Aircraft | Weight | Compressed | Limit |
| --- | --- | --- | --- |
| F-35A (gear of the FS-12) | 16 t | 0.17 m | 0.60 m |
| Rafale M | 24.5 t | 0.14 m | 0.68 m |
| Su-33M | 33 t | 0.18 m | 0.84 m |
| EA-36 | 37 t | 0.11 m | 0.70 m |
| ASF-X | 26.5 t | 0.17 m | 0.68 m |
| XFA-27 | 33 t | 0.14 m | 0.68 m |
| X-02S | 40 t | 0.18 m | 0.88 m |
| ADFX-02 | 39.5 t | 0.11 m | 0.70 m |
| CFA-44 (gear of the KR-67) | 40 t | 0.35 m | 0.70 m |
| XFA-33 | 45 t | 0.16 m | 0.50 m |
| J-20 | 37 t | 0.13 m | 0.70 m |
| J-36 | 52 t | 0.09 m | 0.19 m (0.40 m with this plugin) |
| FR-80 | 26.5 t | 0.07 m | 0.70 m |
| Kestrel | 8 t | 0.12 m | 0.65 m |
| KR-44 (gear of the KR-67) | 35 t | 0.31 m | 0.70 m |

None is too heavy for its gear. With another 0.5 m from the box, the F-35A, CFA-44, KR-44, XFA-33 and J-36 are over the limit, the
Rafale M, ASF-X, XFA-27, EA-36, ADFX-02, J-20, FR-80 and Kestrel have 1 to 13 cm left, which any bounce uses up, and only the Su-33M
and X-02S have some room. Nose wheels are similar: the F-35A's limit is 0.50 m, so its nose wheel broke first. The game's
own jets have the same limits as the F-35A, CFA-44 and KR-44, so they are affected too.

## Parts lost far from the camera

On Dec 26 an undamaged F-35A lost parts only during Aces High intros, when the camera was about 60 km away. When an intro
ended and the camera returned to the player, four aircraft of the squadron it had shown lost undamaged parts too. So the
distance from the camera breaks them, not the aircraft or its load. The highest load measured on the F-35A was 174 kN, on
a cheek joint that holds 100 kN. Rounded positions are the likely reason, but a model of the FS-12's joints with
positions rounded as at 60 km gives only about 10 kN.

After each such spell the plugin logs the highest joint load of your aircraft, and of any other that was overloaded.

## Lift far from the camera

Near the camera every part is a body of its own, and its lift acts at the middle of its shape. Far from it the game joins
the parts to one body, and the same lift acts at each part's "lift normal" instead. On the MiG-29 0.9.7 and MiG-29SMT 0.3.1 these are
two different places. The high-lift device makes it worse: below 100 m/s it doubles the area of the inner wings, whose points are off the most.

On Dec 27 the log showed two MiG-29SMTs leave the runway at about 90 m/s, go past 80 degrees nose up within two seconds with
the controls fully nose down, tumble, and hit the ground. A calculation with the mod's own parts, wing curves, fuel and engines gives the same:

| MiG-29SMT at 88 m/s, controls fully nose down | 19 degrees to the airflow | 27 degrees | 35 degrees |
| --- | --- | --- | --- |
| Far from the camera, as its author made it | rises, 1.0 rad/s² | rises, 2.1 | rises, 2.1 |
| Far from the camera, with this plugin | drops, 0.7 | drops, 0.1 | drops, 0.1 |
| Near the camera | drops, 0.5 | holds, rises 0.1 | holds, rises 0.1 |

Simulated take-offs of both jets, with full and half tanks, tumbled in six of eight cases before and in none after. In the first match with it, on Dec 29, one of each took off undamaged at 105 m/s.

The same sum was done on Dec 27 for the 29 modded aircraft whose files hold a finished model. What matters is where the lift acts on
average, against the weight: behind it, the nose comes back down by itself. In metres ahead of the weight, slow and with high-lift devices out:

| Aircraft | Near the camera | Far from it |
| --- | --- | --- |
| MiG-29 | 0.19 behind | 0.48 ahead |
| MiG-29SMT | 0.24 behind | 0.41 ahead |
| Su-35S | 0.12 behind | 0.22 ahead |
| F-22E | 0.03 behind | 0.22 ahead |

The Su-35S and F-22E have nozzles that turn, so they take off all right, and no log shows one lost this way. But the Su-35S's nozzles stop
turning above 240 m/s, and there its tail alone can't bring the nose down again. The FS-3, JF-17, FQ-106 and PB-22 have their lift ahead of
their weight near the camera as well, so their controls have to cope with it anyway, and they are left alone. The other 21 stay steady, or change by
less than 0.1 m.

Macmillan's jets, the F-35A, F-15 and other aircraft that are built in code can't be read from their files. The menu check covers them: it
logs each aircraft that is steady near the camera and not far from it, and moves nothing. On Dec 29 it checked 115 aircraft and named three,
whose lift is moved as well since then: the KRB-67A (0.32 m ahead of its weight), the F-16XL (0.13 m) and the ADFX-02 (0.12 m).

Up to 1.12.0 that check weighed the aircraft with empty tanks and so missed the Su-34 2.0.0. The mod builds it from the game's KR-67, whose
lift points are off in the same way, but whose turning nozzles hold the nose down. The Su-34's nozzles don't turn. With full tanks its lift
acts 0.10 m behind its weight near the camera and 0.33 m ahead of it far away. On Jan 1 the log showed one 51 degrees nose up at 39 m/s just
after take-off, with the controls fully nose down, and another falling at 37 m/s. The same calculation as for the MiG-29SMT, for full tanks:

| Su-34 at 70 m/s, controls fully nose down | 5 degrees to the airflow | 15 degrees | 30 degrees |
| --- | --- | --- | --- |
| Far from the camera, as its author made it | drops, 0.07 rad/s² | rises, 0.06 | rises, 0.06 |
| Far from the camera, with this plugin | drops, 0.33 | drops, 0.24 | drops, 0.30 |
| Near the camera | drops, 0.34 | drops, 0.28 | drops, 0.33 |

The check now looks at each aircraft with empty and with full tanks. That named six more, all of them the KR-67 or built from it:

- The F-4E (0.19 m ahead of its weight) has nozzles that don't turn. At 90 m/s with its tanks 40% full and its controls fully
  nose down, its nose rises by 0.16 rad/s² at 15 degrees to the airflow; with its lift moved it drops by 0.56. One log has an
  undamaged F-4E falling at 60 m/s from 6 km, though that this was the cause isn't shown. Its lift is moved since 1.12.4.
- The KR-67, KR-67B, KR-44, YF-23 and XF-72 (0.22 to 0.25 m) turn their nozzles, which holds the nose down with plenty to spare
  up to 250 m/s. Above that the nozzles stand still, and with little fuel more than about 15 degrees to the airflow would be too
  much. The game's own KR-67 flies that way too, so they are left alone. The check names such aircraft apart.

The J-16 came into the pack later. The check named it on Jan 1: with its lift 0.23 m ahead of its weight and nozzles that don't turn, it is
the Su-34's case again. Its lift is moved since 1.12.5. No log shows one lost this way.

The KF-21 is built from the KR-67 as well, with the same lift points and nozzles that don't turn. Worked out from its files, its lift is
0.24 m (full tanks) to 0.36 m (empty) ahead of its weight far from the camera, so it is moved from the start. It hasn't flown yet.

In a match that day with 1.12.4 no F-4E was lost at take-off: those the log explains were shot down in the air. The Su-34 and the J-16
haven't been seen in a match with this yet.

## Weight over the wheels

An aircraft tips back when its weight is behind the main wheels, or behind the rear row where there are two. What counts is the top of the
strut, where the game pushes the aircraft up. Up to 1.11.0 the check used the place where the wheel touches the ground, which is the same
only when the leg is upright, so it passed the MiG-21K. The menu check
covers the weights used far from the camera. It puts down gear that is stored folded, and adds up cargo, troops and rocket boosters
itself, because the game lists each of them as 20 t. Up to 1.7.0 it did neither, and wrongly warned about the C-75 family, Q-4D, YAL-1
and SH-52.
Near the camera, the game takes each part's weight from the shapes it collides with, which can only be read from the mod's files. Both were
worked out on Dec 27, still from where the wheels touch the ground, for the 34 modded aircraft whose files hold a finished model, with their ready-made loadouts:

| Aircraft | Least distance ahead of the main wheels |
| --- | --- |
| MiG-21K | From the tops of its struts: 0.03 m behind with empty tanks and about level with six R-73 and 70% fuel. With this plugin 0.5 m ahead in both cases, and 0.2 m with 2 t of bombs and 10% fuel |
| F-16M 1.2.9 | 0.08 m, with anti-radar missiles and 10% fuel |
| A-10E | 0.20 m, with strike weapons and 10% fuel |
| F-22E | 0.25 m, with full tanks |
| MiG-29SMT | 0.57 m |

All others have more than 0.25 m. Mods that build their aircraft in code, such as the F-35A and F-15, are only covered by the menu check.

## Other modded carriers

| Carrier | Catapults |
| --- | --- |
| Penumbra, and the FS-41 mod's light carrier | The same catapults with the box already off. The deck is level with the track to within 4 cm. |
| Aethel (ship pack) | Its own catapults, which need their trigger box. It floats 2 m above the track, out of the wheels' reach. |
| Devotion (Aryx Naval Expansion) | None |

## Build and check

```
dotnet build -c Release "-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option/"
```

`check/run.sh <game folder>` builds the plugin and runs it against the code of the installed FS-41, F-35A and J-20 mods outside
the game. It needs `mono`, `mcs` and `dotnet`. It does not cover the physics of a real deck.
