# Modpack Balance

Corrects numbers that modded aircraft, weapons and ships copied from the vanilla unit they were made from.
For example, the E-9 radar plane had a stealth bomber's radar cross section, and the J-20 needed no rank.
Prices are set so that a plane costs about what a player has earned by its rank in a default match, as in vanilla.
The reasons and the full list are in the balance audit of 25 December 2026. The numbers of
aircraft, ships and vehicles are in [`units/`](../../units/README.md), those of weapons in [`BalanceTable.cs`](BalanceTable.cs).

It also limits which modded weapons each aircraft can select, because weapon mods add their whole catalogue to
nearly every aircraft (see [Loadouts](#loadouts)).

The other mods' files are not touched, and only three vanilla aircraft change: the Alkyon AB-4 (price and rank), the UFO and the VL-49 Tarantula (rank only).

| Changed | Units |
| --- | --- |
| Radar cross section | 13 aircraft |
| Price and rank | 32 and 33 aircraft, among them the vanilla Alkyon AB-4, which moves from rank 6 to 5, and the UFO, from 6 to 7 |
| Rank 7 | A new rank above the game's six, for the nine superplanes, the C-31F and the UFO (see [Rank 7](#rank-7)) |
| Drones | More of them on the C-31F, MC-260, MRB-100 Centurion and SB-150 Praetor |
| Submarines | The five boats of the Submarine Pack are for the computer only (see [Submarines](#submarines)) |
| Price per round | 74 weapons, 20 of them from Eroge Weapon Pack 0.3.14 (see [Eroge Weapon Pack 0.3.14](#eroge-weapon-pack-0314)). Nine of the Su-35S's own had kept the price of the small weapon they were built from, and 34 are now priced like the same weapon from another mod (see [One price for one weapon](#one-price-for-one-weapon)) |
| AGM-111 Nemesis | Also smaller on radar, stronger against armour, and more of them in bombers (see [Nemesis](#nemesis)) |
| PL-15E, PL-16E, PL-17E | Their radar seekers are as easy to jam and notch as the AIM-174B's from the same pack. The author's held a lock through both. Range, speed and warhead stay |
| Hypersonic missiles on ships | A third as many YJ-17, YJ-20 and Dark Eagle, 30 seconds between launches, and a Dark Eagle that hurts ships (see [Hypersonic missiles on ships](#hypersonic-missiles-on-ships)) |
| Hull armour | 10 ships of the Eroge naval collection and 4 of the Cold War Naval Pack |
| Ship price | Nuclear Destrier battleship, and the Sarych, Kidd and Orlan of the Cold War Naval Pack |
| Ground unit price | 27 guns and buildings of Gunmageddon, which shipped with placeholders, and 12 vehicles of Jp.T's pack, which shipped with the price of the vehicle they are built on (as cargo too), and 7 launchers of the Cold War SAM Pack, now priced by range |
| F-4E Phantom II | Its radar reaches 40 km, not 135, and the changes that its mod makes to other aircraft's guns and bomb racks are undone (see [F-4E](#f-4e)) |
| J-16, KF-21 and Koshchei II radar | 50 km, like the FS-20's, KR-67's and Su-35S's, not 120, 90 and 85 (`RadarRange.cs`) |
| J-16 and Su-30VXN | The J-16's mod no longer relights burnt-out flares. The Su-30VXN shows the 10.5 G it really pulls, not 12 (`Flankers.cs`) |
| KF-21 Boramae | Its mod writes its own radar signature back whenever one appears, so ours is set again after it. It no longer relights burnt-out flares (`Boramae.cs`). The Meteor fits its belly and wings and the Taurus K-2 its inner pylons, which its mod forgot (`WeaponGaps.cs`) |
| J-35 Lansha | Its mod no longer puts the wing fold on F9, the radar reflector on F10, which opens Overwatch's radio menu, and the refuelling probe on F11 and in the radial menu. The wings still fold and unfold by themselves (`Lansha.cs`) |
| J-16 pylons | Can be armed again. The Centurion's mod blocks every station that offers its jamming pods, and the J-16's mod put those on all five pylons. The rule now only holds for the station made for the pods (`OtherMods.cs`) |
| Su-47, JAS 39E, Mirage 4000, J-16, Su-30VXN, Varun, FS-42, KR-41A | Their engines fade out near 1450 km/h at sea level and 1800 to 2300 high up. By their mods' numbers they flew 1650 to 2900 just above the sea (see [Top speed](#top-speed)) |
| Overspeed warning | Modded aircraft are warned 10% above their own top speed, or above the speed at which their engines lose thrust if that is higher, because some mods list the wrong top speed. The FR-88 and the Mk.1 have their real one in their record. They had the gauge, and so the limit, of the aircraft they were made from |
| Mirage 4000 armour | On average 20 against piercing and 60 against blast hits, not 45 and 90, which was more than the A-10E has. Its hit points stay (`PlaneArmour.cs`) |
| F-35A | Its outside weapons count against its stealth without the mod's cap, and its inside ones stay behind the closed doors |

## Settings

`BepInEx/config/tanged123.modpackbalance.cfg` has one line per number, with the author's value beside it.
Set a number to `-1`, or empty a ship's armour, to keep the author's value. `Enabled` turns everything off.
Changes take effect after restarting the game.

`Warn At Any Distance` is off by default. On, the PL-15E, PL-16E and PL-17E warn their target like the game's
own missiles, instead of only from 8 to 10 km.

In multiplayer, everyone should use the same settings.

## Rank 7

The game ends at rank 6, at a rank score of 240. `Ranks.cs` adds rank 7 at 360, in every mission and for every player.
Rank only unlocks the free requisition: anyone with the money can buy an aircraft at any rank. That is why the superplanes
also cost more. `Add Rank 7` turns it off, and those aircraft then need rank 6. The mission editor's slider still ends at 6.

Equalizer gives modded aircraft the stock of the game's own aircraft at the same rank. There is none at ranks 6 and 7 now, so
this version needs an Equalizer that takes the AB-4's stock for them.

## Hypersonic missiles on ships

The YJ-17, YJ-20 and Dark Eagle fly at close to or over 2,000 m/s and home on moving ships. The author's launchers fire every 0.5 seconds, so a
defending fleet has no time to answer. `ShipMissiles.cs` keeps a third of them per launcher, rounded up, with 30 seconds
between two launches. A launcher still reloads from a supply ship, up to the new number.

| Ship | YJ-20 | YJ-17 | Dark Eagle |
| --- | --- | --- | --- |
| Type 055 | 16 to 6 | 8 to 3 | none |
| Type 052D | 12 to 4 | none | none |
| Liren | 44 to 16 | 44 to 16 | none |
| Defiant | none | none | 10 to 4 |
| Battlecruiser 2000 | none | none | 12 to 4 |

The YJ-17 and YJ-20 keep their speed and damage, and the ships' other missiles stay. The Dark Eagle had almost no blast (20),
so a frigate survived 24 hits or more. `DarkEagle.cs` gives it the YJ-17's warhead: blast 500, pierce 3000. Both limits are settings under `Ship Missiles`.

## Loadouts

Each aircraft has a tier and a list of nations in its [record](../../units/README.md), for example `Workhorse; US, NATO` for the
F-16M. A station then leaves out:

- **Duplicates**: the same weapon in the same quantity on another aircraft's rack.
- **Other racks for an aircraft's own weapons**: the Su-35S brings its own R-77-1, R-27ER and others, so the Eroge Weapon Pack's
  racks for the same ones are left out there (`own_racks`).
- **Weapons of other nations**: a real-world weapon needs its nation in the list. Fictional ones fit everyone.
- **Super weapons**: modded nuclear weapons, also cheap ones that do not say so, and modded ones of 5M or more per round, are for `Bomber` and `Ace` only. The
  strongest three are for `Ace` only. `Fodder` stops at 1M per round and `Workhorse` at 3M. A pallet of cruise
  missiles counts by its single missile. The cargo planes load those pallets ("Rapid Dragon" and "Rapid Loong") through the cargo
  hold, where the same rules on nations and strength apply. The YJ-17 and YJ-20 ones are for the C-31F only.
- **Weapons made for another aircraft**: Ace Combat weapons such as the Darkfire are for superplanes, and the Huntsman's
  and the Eclipse's own missiles stay on those two (`MadeFor` in `Arsenal.cs`). Superplanes may use all of them.
  The FS-42 Opala's SRKIM-12, which shoots down missiles, stays its own. Its AAM-42 and AAM-62 count as the game's own
  missiles (`LikeVanilla` in `Arsenal.cs`): no limit by side or nation, and the top fighters of both sides can take them where they fit.
- **Outdated weapons**: real ones that a newer one replaces, such as the AIM-9M, from `Workhorse` up.
- **Copies from a second mod**: a weapon that another installed mod already has under a slightly different name (`SameAs`).
  So are the KR-33's 3S-RMM and the Ka-50's FAB-250 N1, which have the numbers of the MMR-S3 and the FAB-250 M62.
- **Anti-submarine weapons**: torpedoes, depth bombs and sonobuoys are for the P-5, MC-260, VL-49 and helicopters (`OnlyOn`).
  Undertow's light torpedoes stay with its own two aircraft, its heavy depth charges with patrol planes and bombers.
- **Large torpedoes**: the Mako, Lemon and Hammerhead are for the P-5, MC-260, VL-49 and bombers, not fighters (`OnlyOn`).
  The nuclear Megalodon follows the rule for super weapons.
- **Mjolnir**: StarFront's anti-satellite missile is one to an aircraft, so only the aircraft with a single mount for it offer
  it: the KR-67, the FS-41, the F-22E and seven superplanes (`OnlyOn`).
- **Spare quantities**: a weapon keeps its smallest and largest quantity, or one from the middle if the list would still
  be longer than 40. In such a long list a full rack comes before its part-filled copies, which the Huntsman's mod adds for
  its bays. The game's own aircraft keep every quantity of the game's own weapons.

Real aircraft such as the Rafale, the F-35A, the Su-34, the Su-35S and the B-52J have a list of the modded weapons they really carry instead
(`carries` in their records). So do the Courier and Bastion, whose mod adds single real missiles below the wings.

The game's own weapons always stay, though modded jets below `Bomber` get nuclear ones in the smallest quantity only. The
exceptions are the F-35A, whose mod also copied ballistic missiles and whole drones into its bays, the F-4E and MiG-21K, which get
no Scimitar and no heavy missiles (`never_carries`), and the Courier and AC-75,
which get no nuclear weapons at all (`no_nuclear`). Guns, pods, fuel tanks
and cargo stay too, and so do the weapons in an aircraft's own standard loadouts unless they are nuclear or for aces only.
An aircraft without a rule only loses duplicates and spare quantities.

StarFront's Mjolnir and Bifrost missiles are the only answer to its satellites and rockets. They cost more than the limit, but
aircraft from `Elite` up may carry them. `Counters.cs` adds the Bifrost to those with a pylon for one AShM-300,
except the FS-41 and F-22E, where StarFront places its own. The Mjolnir is
too long for that pylon, so it stays on the aircraft that StarFront and the Star Front Carriers plugin give it to.

The F-35A's bays also leave out racks that are too big to close the doors on, such as four AGM-68.

The stations themselves are not changed, only what the hangar and the AI's own choice are offered. Loadouts from
missions, ace squadrons and other mods keep working, and the mission editor shows everything.

About 80 weapons are then offered on no aircraft at all. `UnusedWeapons.cs` leaves those missiles and bombs out of the encyclopedia,
unless a ship, vehicle or building has them built in. StarFront's rocket and satellites are left out too: they are missiles only for the game's code. All stay loaded, so nothing that uses them breaks. The log names them.

Settings: `Hide Duplicate Weapons`, `Hide Unused Weapons`, `Limit Weapons By Tier`, `Limit Weapons By Nation`, `Limit Quantities`,
`Real Jets Use Chosen Weapons`, `Always Allow` for single weapons, and one line per aircraft under `Weapon Rules` and
`Chosen Weapons`. `BepInEx/ModpackBalance-loadouts.txt` lists what every station offers and what it leaves out and why.
Stations that a mod fills later, such as the F-35A's bays when the hangar opens, are added at the end. So is every list
the hangar really shows, under "Shown in the hangar". The log has a "Hangar list" line with the count for each.

Other mods can ask `ModpackBalance.HangarInfo.Of(key)` for an aircraft's tier, the tier's label and its home nation (below), and
`FactsOf(key)` for what the pack guide says about it: mod, author, AI use, reasons, and the numbers before our changes.
`UnitFactsOf(key)` and `WeaponFactsOf(name)` do the same for ships, vehicles and weapons. `GroupOf(key)` gives an aircraft's heading in the hangar.
`FamilyOf(key)` names the family that a version of a unit belongs to, what it is called there and its place. NOWT's
hangar page and encyclopedia do. `GuideFacts.cs` holds those facts; `tools/pack-guide/build.py` writes it together with the guide.

An existing settings file keeps its rules and numbers. When a default changes, `Settings Version` lets the new version
replace the old default once, and only if it was not changed by hand.

### Western, Russian or Chinese

Fictional aircraft go by the design they resemble, not by the faction that flies them:

| Aircraft | Weapons | Why |
| --- | --- | --- |
| PB-22 Trident | Russian | Swing-wing naval strike bomber with heavy anti-ship missiles, like the Tu-22M |
| KR-33, KR-44, KR-67 and its variants | Russian | The PALA fighter family |
| SAH-24 Wild Vepr | Russian | A rebuilt Mi-24 |
| CFA-44 Nosferatu | Russian | Ace Combat's Estovakia, which otherwise flies mostly Russian types |
| ASF-X Shinden II | Japanese, Western | Japanese in Ace Combat |
| SB-3 Super Buccaneer | European | The British Buccaneer |
| Other Ace Combat superplanes | Western, European | Belkan, Erusean and Osean designs |
| PW-Mk.I | Western, European | Project Wingman's Federation, though it carries only its own weapons |
| A-55B, FS-41, OA-27, F-99, FS-3, FR-80, MC-260, MRB-100, RAH-72, FQ-102, FQ-106 | Western | Western names, roles and shapes |
| The game's own CI-22, T/A-30, VT-7, UH-90, A-19, FS-12, FS-20 and its variants, SAH-46, VL-49, EW-25, SFB-81, Q-4D | Western | Western names and shapes |
| AB-4 Alkyon, C-75 and its variants, C-31F, JFD-28 Courier, BG-280 Bastion, SB-150 Praetor | All | Could be either side's |

No fictional aircraft looks Chinese. Real ones use their own country's weapons.

### The nation players see

NOWT and the pack guide show a nation next to an aircraft. That is who made or flies it, and it does not affect weapons.
Real aircraft have their real country. Fictional ones have the nation that their own story names: Boscali or Primeva from
the game's and the mods' texts, or Belka, Osea and others for the aircraft from Ace Combat. If nothing names one, it is
our best guess, which the pack guide marks. It is `nation` in the aircraft's record, with the source
as a comment.

## Drones

The C-31F, MC-260, Centurion and Praetor launch the Q-4D. Their Q-4D stations also get the FQ-102 Hydra, and those of the
C-31F and MC-260 every Q-4D type that another mod adds. The Hydra was made to hang below a wing, so `DroneBays.cs` puts
it where the Q-4D hangs and drops it the same way. The C-31F has its own feed for four drones per bay, which is patched
to accept them. Fighters get no drones. `More Drones On Carriers` turns this off.

With [C-75 Mothership](https://github.com/0reo1/Project-C-75-Mothership) installed, the C-75 takes its drones back aboard, but only
the Q-4D with the game's two loads and that mod's eleven. The other mods' Q-4D types are then left out on the C-75. So are Baanish
Armory's Beacon and Volley, which are aircraft types of their own and take no orders.

Drone Orders 1.3.0 and later also take the Hydra back. Then the C-75, C-31F, Praetor, Bastion and B-75 offer it, one where a
Q-4D hangs, and `DroneBays.HydraSeat` puts it where the arm can reach it. Without that version those carriers offer no Hydra. The
MQ-53L Mantis of our [Mantis](../mantis) plugin hangs on the same stations, one per Q-4D, and needs Drone Orders 1.3.7. The
Hydra mod's own racks for the C-75, two drones one above the other, stay hidden: an arm reaches only one of them.

Its ready-made "Drones" loadout may cost half the aircraft's price instead of a quarter, because the drones are used again. The
radar stays behind.

The C-31F, Praetor, Bastion and B-75 take drones back aboard as well, with [Drone Orders](../drone-orders/README.md). Their "Drones" loadouts:

| Aircraft | Drones | Reloads for each |
| --- | --- | --- |
| C-31F | 8 | 2 |
| Praetor | 8 | 1 |
| Bastion | 6 | 1 |
| B-75 | 4 | 1 |

The Courier gets none: its belly bay is 1.2 m high, and a Q-4D needs 2.2 m.

## Ready-made loadouts

Every armed aircraft has one to six ready-made loadouts, named by their job: Air to air, Long range, Multirole, Close
support, Strike, Bombing, Anti-ship, SEAD, Stealth, Submarine hunt, AWACS, Troops, Supplies, Vehicles and so on. The first shows what the aircraft is best at, and is what a
player finds loaded the first time: a transport starts with containers, a radar plane as AWACS, a submarine hunter with
torpedoes and sonobuoys. Only true multirole aircraft get a mixed first one. A loadout the player set or saved
before stays as it is.

- `loadouts` in an aircraft's [record](../../units/README.md) says which jobs it gets, and which weapons it is known for:
  `Close support: AGM-68 | @Rocket` prefers those, and `Strike` alone leaves the choice to the planner. **A new aircraft
  needs a record.** Without one it gets general loadouts, the log names it, and the check on GitHub fails.
- [`LoadoutPlanner.cs`](LoadoutPlanner.cs) picks the racks from what the station offers after the rules above, so nation,
  tier and nuclear rules hold. The weapons cost at most a quarter of the aircraft's price (3M to 75M, up to 100M for
  bombers and other big aircraft). Left and right match. No loadout has a nuclear weapon.
- **Names keep their word**: the weapons that a name promises (`LoadoutPlanner.Promised`) make up at least half of the
  missiles and bombs, by weight or by number. Others that are too many stay at home, even if that leaves a station empty:
  "Cruise missiles" never fills up with glide bombs. `read_units.py` checks this in the loadouts that the game reports.
- **Own weapons first**: where an aircraft's mod brings special weapons along, such as the Huntsman's or the Ace Combat
  superplanes', its loadouts take those, and standard ones only where a station has none for the job (`own_weapons`).
  Loadouts with missiles of 5M and more, such as Darkfire, are for players only, so each superplane also has a cheaper one
  that aces can fly. Weapon packs that serve many aircraft don't count as an aircraft's own.
- **Stealth** uses the weapon bays only. Pylons, wingtips and pods stay empty. It is the first loadout of stealth aircraft.
- **Weight**: aircraft, weapons and fuel stay below the maximum takeoff weight. A heavy load starts with less fuel, but at
  least half a tank. The empty weight is added up from the aircraft's parts, as the hangar does, because the figure in its
  data is often another aircraft's. The log names an aircraft that is too heavy even without weapons.
- [`ReadyCargo.cs`](ReadyCargo.cs) fills the cargo bay by the game's own rules for floor, height and weight. Containers need
  nothing. Vehicles come out of the base's supply, so a base without a depot loads none. For an aircraft the player has
  not set up yet, the game would leave the default's bay empty, so it is filled there too.
- [`ReadyLoadouts.cs`](ReadyLoadouts.cs) hands them to the hangar and to other mods. Loadouts with super weapons, and the
  Gunship, Drones, refuelling, troop and cargo ones, are marked `disabled`, which means for players only.
- "Troops" fills a Custom Cargo bay with up to five of NO Infantry's squads, fewer if the aircraft can't lift them. Without that mod it uses the
  game's own squads.

Other mods can ask `ModpackBalance.ReadyLoadouts.For(definition)` for them. NOWT lists them in the hangar, and Equalizer
arms its AI aircraft with them. `BepInEx/ModpackBalance-ready.tsv` lists them all.
`Loadouts` / `Ready-Made Loadouts` turns them off.

## Weapon gaps

`WeaponGaps.cs` looks at the opposite problem: aircraft with too little to choose, or a list that is hard to read.

| Aircraft | Before | Now |
| --- | --- | --- |
| F-16XL | only fictional weapons, though the F-16M has real ones | AIM-9X, AIM-120D, AGM-88G, GBU-12 and GBU-54B where it had a store of that size |
| ASF-X Shinden II, wing pylons | only fictional weapons | AAM-3, AAM-4, ASM-2 and GBU-54B |
| Rafale M, centreline | two fuel tanks and two ballistic missiles | also AShM-300, AGM-99, AGM-68, GPO-500 and GBM-500LR |
| MRB-100 Centurion | five racks in each bay named "LEGACY: ...", some with 50 or 60 nuclear bombs | plain names, and the old nuclear racks hidden, because newer ones hold 12 and 16 |
| YF-23, FS-20 variants, EF-20 | the weapon pack didn't know these jets, so their bays had almost nothing real | AIM-120, AIM-9X, GBU-12, GBU-39, GBU-53 and GBU-54, as in the F-22E's and FS-20's bays |
| KR-67B, KR-67-X2, KR-44, KR-33, KR-37 | the same for Russian weapons | R-77-1, Kh-31P and Kh-58UShK on pylons that hold the game's rack of that size; the KR-67s also get what the plain KR-67 has in its bays |
| A-10E, UC-48, MS-17, RAH-72, VL-85 | no real short-range missile | AIM-9X on rails that hold the IRM-S2 |
| FQ-106 Kestrel, bay | no real air-to-air missile | AIM-120C-5, AIM-120D and AIM-9X |
| Rafale M | no Meteor, no real short-range missile | Meteor and IRIS-T |
| F-35C, MiG-31B, Mirage 4000 | the weapon pack brings no rack of its new missiles for them | AIM-260A, R-37M and Matra Magic 2 |
| SB-3 Super Buccaneer | only fictional weapons | GBU-12 and GBU-54B on the outer pylons |
| JF-17 | no real missile beyond short range | PL-15E |
| FS-3, FS-20 and its variants, EF-20, FS-41, F-22E, YF-23, F-35A, F-35C, FR-80, FR-88, XF-72, ASF-X, KR-67 and its fighter variants, KR-44, KR-41A, Su-57, J-20A, J-35, J-36 | the IRM-S2 as the game's best short missile | also the FS-42 Opala's AAM-42, 22 km, with radar and heat seeker, one for each IRM-S2 in a bay |
| The same without the F-35C | the AAM-36 as the game's longest reach, 100 km | also the Opala's AAM-62, 170 km. Each main bay holds two; the FS-20's, F-35A's, Su-57's and ASF-X's one; the FR-80's, FR-88's and J-36's three. Most also take one on pylons that hold two AAM-36. The KR-41A and J-35 have it only there, because one's bay is too low and the other's too narrow |
| XFA-33B Fenrir, side stations | no short or medium missile of its own | two of the Opala's AAM-42 on each |
| PW-Mk.I, outer pylons | the RAM-45D, a 15 km missile | the AAM-45 Sabre of the FS-41 and XF-72, 150 km, in its place |
| J-36 | first loadout empty | PL-15E in the main bays and PL-10 in the side bays |
| Superplanes, Huntsman, YAL-1 | a nuclear depth bomb, even on wingtips | only on patrol planes and bombers |

In a bay the real missile goes by its shape instead. Its top is where the top of the jet's own one was, or, if it is thicker, its lower
edge, so that it stays above the closed doors. The Su-47's front bay gets shallower towards the back, where the R-73 has its widest
fins, so there the missile lies along the door, three degrees nose down.

The F-16XL and ASF-X hang their stores straight on the wing. Their mods cut the pylon off the game's racks and moved the
missile up. The new stores move a real missile from the Eroge Weapon Pack by the same distance, so it sits as close to the wing.
A new jet of our own needs a line in `Twins` or `Fits`: the Eroge Weapon Pack only arms the aircraft it was surveyed for.

A second mod's AIM-9M, AIM-9X or IRIS-T was hidden everywhere as a copy. It now stays on a station where the original has no rack.

The Type 956E and 956EM destroyers had each other's name, and the Ka-50 was called Ka50III.

`Fill Weapon Gaps` and `Clear Names` turn this off. `ModpackBalance-loadouts.txt` now also lists each aircraft's first loadout
and how many of its AI loadouts hold a weapon, which shows the next aircraft that arrives unarmed.

A mount without any description gets one from `Descriptions.cs`: the tail hooks of modded jets and the KR-33's gun. A text
by the author stays, with one exception: the Su-35S's R-27ER promised Home-On-Jam, which Vanilla Weapons takes away. `Clear Names` turns this off too. The log names mounts that still have none ("Without a description").

## Nuclear weapons

`NuclearNames.cs` puts the yield of every nuclear weapon into its name, in the encyclopedia, the hangar and everywhere else:
"B61 (340kt)", "B83 (1.2Mt)", "SLB-36 (3x 150kt)". It reads what the game uses for the blast (`Missile.blastYield`, or the explosion's
own yield where that is 200 kg or less), so a new weapon gets it without a change here. A weapon counts as nuclear if its mod says so
or if it is stronger than 100 tons of TNT. Missiles with several warheads are listed in `Several`.

A mod's text can differ. The Submarine Pack promises 380 to 600 kt for its ballistic missiles, but takes tons for kilograms: they
burst with a thousandth of that, or split into three to six warheads of 0.12 kt.

The weapon tables, `Always Allow` and the lists of chosen weapons go on using the names that the mods gave (`Loadouts.BaseName`). Short
names stay, because mods look up their weapons by them; NOWT adds the yield on its HUD. The two MPBMs of the superplanes are one entry
in the encyclopedia. `Clear Names` turns the names off.

## Nemesis

The AGM-111 Nemesis cost as much as four AShM-300 for about twice the damage of one, and was easier to shoot down.

| | Before | Now |
| --- | --- | --- |
| Price | 8M | 5M |
| Radar cross section | 0.08 | 0.02 |
| Damage against armour | 600 | 1000 |
| Praetor, each of 4 bays | 8 | 16 |
| Centurion, each of 2 bays | 8 | 10 |
| Darkreach, combined inner bays, each side | 2 | 4 |
| Alkyon AB-4 and PB-22, combined bay | none | 4 |

`NemesisRacks.cs` builds the racks from the weapon's own and places them in room that other racks of the same bay already
use. The smaller racks stay selectable. Fighters keep theirs, because more would stick out. The price stays at 5M because
ordinary AI and aircraft below `Bomber` may not carry anything from there up. `More Nemesis Missiles` turns the racks off.

## Sabres for the XF-72

The FS-41's AAM-45 Sabre is 4.3 m long and the XF-72's two large bays are 4.0 and 4.1 m. `SabreRacks.cs` hangs two in each, 7 percent
smaller than they are; what flies off is the full missile. This goes with `Fill Weapon Gaps`. The missile and its price stay as they are.

## One price for one weapon

Several mods bring the same real weapon, each with the price of whatever vanilla weapon it was copied from. A 2000 lb JDAM
cost 2.5M on the B-52J and 0.01M on other jets. They now cost the same everywhere, going by the Eroge Weapon Pack, whose
weapons most aircraft carry.

| Weapon | Was | Now |
| --- | --- | --- |
| 2000 lb JDAM: B-52J, others | 2.5M, 0.01M | 0.2M |
| 1000 lb JDAM | 0.0075M | 0.15M |
| 500 lb JDAM: B-52J, others | 0.105M, 0.009M | 0.1M |
| KAB-500L of the MiG-29SMT | 2.5M | 0.095M |
| R-27R and R-27T of the MiG-29s | 0.89M | 0.335M and 0.295M |
| R-60M and R-73 of the MiG-29s | 0.36M | 0.09M and 0.195M |
| Kh-31P of the MiG-29SMT, Kh-31PD of the Su-35S | 0.68M | 1.095M |
| AIM-9M, AIM-9X, AIM-120D of the Multi Missile pack | 0.42M, 0.55M, 0.9M | 0.15M, 0.25M, 1.16M |

`BalanceTable.cs` has the full list. The JDAMs also have one warhead now: 755 kg for the 2000 lb bomb, which had 400 on the
B-52J and 925 on other jets, 385 for the 1000 lb and 200 for the 500 lb one. The B-52J's own JSOW stays cheaper than the
shared one, 0.3M against 0.5M, because it is dropped from 10 km instead of 105.

The names stay as their authors wrote them: loadouts, pictures and new models of other mods look weapons up by name. The
B-52J's JSOW is the exception. It is a different weapon from the shared one, so it is now the AGM-154A JSOW.

Copies of one weapon also have one range (`WeaponRange`, in km). The AI and the hangar go by it:

| Weapon | Was | Now |
| --- | --- | --- |
| YJ-17, YJ-20A TNBM | 230 or 600, depending on the rack and the start | 230, which their pack sets itself |
| AAM-I, ADMM Pod | none until a player looked at them in the hangar | 18.3 and 66.4, which their mod works out then |
| Lasers of the CFA-44, ADF-01, ADF-11F and ADFX-02 | 15 or less until one was mounted, then 150 | 150, like the Mercator's laser that they copy |
| R-27ER, R-27ET, R-27R, R-73, R-77-1 | two or three each, such as 26, 90 and 100 for the R-27ER | 90, 65, 50, 18 and 80 |
| Kh-31P, Kh-38MT, Kh-58UShK, Kh-59MK2, YJ-91 | 100 or 120, 40 or 50, 140 or 190, 100 or 135, 105 or none | 100, 40, 140, 100 and 100 |
| GBU-12, KAB-500L, Grom-2, UPAB-1500B | 7 or 10, 7 or 15, 55 or 65, 45 or 48 | 7, 7, 55 and 45 |

Where mods disagree, the shortest range wins, so that nobody fires a weapon that can't get there. The Multi Missile pack's R-27ER
is the exception: its motor is as strong as the others', so it reaches as far.

After a change, look for `One name, different numbers` in the log. It lists the weapons that still have copies with other numbers.

## Eroge Weapon Pack 0.3.14

It adds 27 weapons. Each is priced next to the nearest one the pack had, for what it does in the game and not for what the real one
costs. The reasons stand beside the numbers in `BalanceTable.cs`. Weapons that aren't listed there keep the author's price.

| Weapon | By the author | Now |
| --- | --- | --- |
| AIM-260A JATM, MBDA Meteor | 1.65M, 2.35M | 2.6M, 2.5M, like the PL-15E |
| R-37M, AIM-424 Malice | 2.95M, 2.45M | 4.5M, 4.7M, like the PL-16E |
| YJ-21, MPHM-60 | 8.5M, 3.6M | 12M, 5M, like the YJ-17 and YJ-19 |
| SCALP-EG, both Taurus, AKF-98A, JSM | 1.95M to 2.7M | 1.5M to 2M |
| LD-8A, AGM Armiger | 1.75M, 2.05M | 1.35M, 1.5M |
| AIM-9X, IRIS-T, ASRAAM, Python-5 | 0.365M to 0.395M, before 0.245M to 0.29M | 0.245M to 0.29M, as before |
| PL-10, R-74M2, GBU-8 | 0.45M, 0.31M, 0.32M | 0.25M, 0.36M, 0.205M |

The older Meteor of the Multi Missile pack is hidden where the new one fits, as a copy. Real jets get the new weapons by nation. The
R-37M goes on the MiG-31B, the AIM-260A and JSM on the F-35A and F-35C, the Matra Magic 2 on the Rafale M and Mirage 4000, the
MPS-90 on the J-16 and J-20A, the YJ-9E on the JF-17. No
jet's first ready-made loadout changes.

When an update of ours only adds weapons to an aircraft's line under `Chosen Weapons`, a saved line that was never changed by hand
follows it.

## Nuclear drone

The Vortex mod's FQ-20AN is an uncrewed Vortex that is itself the bomb: firing starts a five-second countdown for 10 or 500 kt, a
drone that is shot down goes off too, and the camera and map take over. `NuclearDrone.cs` makes it an ordinary aircraft instead:

- One of the four weapon bays stays, with its doors, for one GPO-N (1.5kt) of the game, dropped with the normal button. Price, rank,
  airbase stock and the mission's nuclear rules are the bomb's own. A drone that is shot down doesn't explode as a nuclear bomb.
- Nothing else nuclear fits on it. Gun, wing and wingtip stations stay as on the crewed Vortex.
- No countdown, camera, map or sign beside its name. Leaving it in the air loses it. Its mod would give it to the AI, bomb and all.
- Radar size 0.12, as large as the Compass, for 60M at rank 3. The crewed Vortex has 0.001. A radar with 50 km range sees the drone at
  about 59 km instead of 18 km. At full speed that gives the defenders about two minutes before it can drop, instead of half a minute.

The mod's own link to the pilot stays: jamming cuts it, and the autopilot flies until it is back. The AI doesn't fly the drone from an
airbase, because nobody has seen how well it does. `FQ-20AN As An Ordinary Bomber` turns all of this off, apart from the numbers.

## Bastion

The BG-280 Bastion's mod only gives its three bays the GBM-500LR, twice, and guns. `BastionRacks.cs` adds what the other bombers
carry, one full load per weapon and bay, and shorter names for the bays. The mod's own GBM-500LR and guns stay.

| Weapon | Forward and aft bay, each | Centre bay | All three | Full load |
| --- | --- | --- | --- | --- |
| PAB-125 | 120 | 180 | 420 | 52 t, 4.2M |
| PAB-250 | 120 | 200 | 440 | 110 t, 6.6M |
| GPO-500 | 96 | 128 | 320 | 160 t, 6.4M |
| Demolition Bomb | 2 | 3 | 7 | 70 t, 1.1M |
| PAB-250LR | 120 | 200 | 440 | 119 t, 46.2M |
| GBM-500LR | 120 | 180 | 420 | 210 t, 1050M |
| PAB-3000LR | 8 | 16 | 32 | 96 t, 22.4M |
| GPO-2P Auger | 36 | 48 | 120 | 120 t, 18M |
| AGM-68 | 72 | 96 | 240 | 60 t, 28.8M |
| ARAD-116 | 36 | 36 | 108 | 43 t, 73.4M |
| AGM-99 | 64 | 96 | 224 | 101 t, 280M |
| AShM-300 | 40 | 50 | 130 | 78 t, 260M |
| Tusko-B | 36 | 56 | 128 | 83 t, 211.2M |
| AGM-111 Nemesis | 12 | 20 | 44 | 106 t, 220M |
| ALM-C450 | 30 | 30 | 90 | 81 t, 135M |
| Piledriver TBM | 8 | 8 | 24 | 60 t, 200.4M |
| GPO-N (1.5kt and 250kt) | 24 | 36 | 84 | 34 t, 2352M |
| ALND-4 (20kt) | 6 | 6 | 18 | 23 t, 576M |
| Piledriver TBM (20kt) | 8 | 8 | 24 | 60 t, 872.4M |

The places come from the weapons' measured size and the bay's free room, and the total stays near that of the Praetor's four
bays. The GBM-500LR is the mod's own rack. Its smaller racks of 32 are left out, and so is the howitzer's 0.5 kt shell.

A bay empties from the bottom layer up, straight down past the open doors. `BastionRacks` opens the doors in 3.5 seconds instead
of 8.3 and holds each weapon until they are open, one after the other. Below the wings, the lone RBS-15 and Kh-38MT are gone.

The aircraft also gets five ready-made loadouts: carpet bombing, tank hunting, cruise missile strike, anti-ship, and gunship.
Without them the AI took off with empty bays. It uses the first four. `More Weapons In The Bastion` turns all of this off.

## Top speed

The game lets an engine's dry thrust fade above the speed in its settings, but not its afterburner's. Jets whose mods raise the
thrust with speed and give the body little drag therefore never stop: the Su-47 was seen at 3111 km/h, 900 m above the sea.

`SpeedLimits.cs` fades out dry thrust and afterburner together, for the jets with an `engine_limit` in their record. They push fully up
to 87% of the limit and not at all from 102% on, and the limit rises from sea level to 11 km. Up to about 1290 km/h at sea level
nothing changes, so they take off, climb and turn as before. In a dive they can still go faster. The hangar shows the speed they reach
high up (`top_speed`).

| Level flight, full afterburner, no weapons outside | Sea level, before | Sea level, now | 12 km, now |
| --- | --- | --- | --- |
| Su-47 Berkut | 2830 | 1470 | 2190 |
| JAS 39E Gripen | 2550 | 1460 | 2100 |
| Mirage 4000 | 2360 | 1430 | 2290 |
| J-16 Strike Flanker | 1870 | 1430 | 2310 |
| Su-30VXN Gandiva | 1790 | 1420 | 2100 |
| HF-30 Varun | 1660 | 1420 | 1790 |
| FS-42 Opala | 2050 | 1460 | 2220 |
| KR-41A Koshchei II | 1730 | 1430 | 1920 |

The same sum gives the game's own FS-12 1447 km/h and FS-20 1505 near the sea, where the hangar shows 1445 and 1495. The limits of the
last five start a little higher, because they meet more drag. The Opala's wings are only estimated.

These are km/h, worked out from the numbers in the mods and the game's own formulas, not measured. `Top Speed` / `Engines Fade Out` turns it off.

## F-4E

The F-4E and the MiG-21K are the oldest jets in the pack, but they are fast and carry real weapons. Ranks are whole numbers, so both
are at rank 1 with a price between the aircraft of rank 0 (9M to 15M) and the better ones of rank 1 (up to 29M).

`Phantom.cs` handles what the F-4E's mod does while it loads:

- It borrows the game's 20 mm gun and marks it as a tail hook, which the FS-12 and X-02S would then have too. It also raises the price of
  other aircraft's racks of six bombs to 3.5M to 5M. Both are put back.
- Its radar saw 135 km and could hardly be jammed. It now has the Ifrit's radar with 40 km, like the MiG-21K, FS-12 and F-15D.
- The author's 55 loadouts hold cruise missiles, nuclear bombs and Scimitars. AI pilots get the ready-made ones instead, and they
  don't widen what the aircraft may select (`OwnLoadoutsIgnored`).
- It carries no nuclear bombs, and its own Pave Spike pod instead of the A-55B's.
- Radar missiles go below the fuselage and Sidewinders on their rails, four each, as in reality (`Overloaded`).

`Keep To Its Own Aircraft` turns the first three off. Its keys and screen texts are in the mod's own settings file, which the pack ships.

## Submarines

The Submarine Pack builds its five boats as aircraft and offers them in every hangar near deep water. `AiOnly.cs` keeps
players out of them: they are not in a hangar's list, not in the list to buy or requisition, and the host refuses all three.
The pack's own boats, NOWT's submarine hunts and boats placed in a mission do not come out of a hangar, so they still
appear. `Computer Controlled Only` turns this off. Their prices, 740M to
836M, set what sinking one pays. They were low for boats of this size with nuclear missiles, so they are 2500M to 3000M now,
like Undertow's nuclear submarines.

## Numbers for the pack guide

Once per start, the plugin lists every aircraft, ship, vehicle and weapon with its main numbers in
`BepInEx\ModpackBalance-units.tsv`. For missiles and bombs it also has their ratings against surface units, aircraft, missiles
and radars (`roles=0/0/0/1`), which shows weapons that a mod left unrated. `tools/pack-guide/read_units.py` puts them into the pack guide.

## How it works

The numbers are written into the game's unit list when it loads, whenever a mod sorts that list, and when a
scene loads. Nothing runs during flight. The log says how many numbers were set and how long it took, and
names units that were not found. Some values live in other mods' code, so `OtherMods.cs` patches those. If such
a mod changes, that part is skipped with a line in the log.

The F-35A mod places its internal weapons itself. It lets them reach through the doors by up to 20 cm, and a reload
puts the lower row of a rack back outside. `F35Bays.cs` moves each rack into the space behind the doors, measured from
the mod's model, and tells the game that this is where its weapons belong. `Keep Weapons Inside Bays` turns it off.

A unit's numbers and an aircraft's loadout rules are in its [record](../../units/README.md), from which `tools/units/build.py` writes `UnitTables.cs`.
To add a number for a weapon, add a line to `BalanceTable.cs`. To add a real-world weapon, add it to `Arsenal.cs`. A weapon goes by its
name in the hangar there.

## Check

`check/run.sh <game folder>` builds the plugin and runs it against the game's own code outside the game, with
the F-35A mod, the C-31F and the Eroge Weapon Pack if they are installed. It needs `mono`, `mcs` and `dotnet`. It does not
cover graphics, how a drone or a new rack looks in its bay, or a real mission.
