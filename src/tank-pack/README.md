# Tank Pack

Nineteen ground vehicles for depots, missions and the mission editor. Their shapes and paint are our own. When the game starts, the
plugin makes each one from a copy of a vehicle of the game's, so it drives, aims, takes damage and works in multiplayer
like that one. Nothing of the game's or of another mod's is in here.

| Vehicle | Side | Price | What it is for | Made from |
| --- | --- | --- | --- | --- |
| M1A2 Abrams | Boscali | 10.5M | Main battle tank: thick turret, quick crew | Type-12 |
| Leopard 1A5 | Boscali | 7M | Cold War tank: fast, thin armor | Type-12 |
| T-90M | Primeva | 10.2M | Main battle tank that also launches missiles through its gun | Type-12 |
| T-72B3 | Primeva | 8.5M | Cold War tank: slower to load, less accurate | Type-12 |
| TOS-1A | Primeva | 10M | 24 thermobaric rockets, 1.2 to 6 km | MSV rocket launcher |
| Pereh | Boscali | 12M | 12 Spike NLOS missiles that reach behind hills | MSV rocket launcher |
| MSV Shahed Launcher | Primeva | 7M | Five Shahed-136 drones | MSV missile launcher |
| MSV BrahMos Launcher | Primeva | 18M | Two BrahMos missiles, against ships only | MSV missile launcher |
| Vanguard LADS | Boscali | 24M | Laser that shoots down missiles, on a tank hull | MSV laser |
| Vanguard C-UAS | Boscali | 12M | 14 interceptor drones against drones and helicopters | MSV laser |
| Type-17 Railgun TD | Primeva | 14M | Tank destroyer without a turret, reaches 8 km | Type-12 |
| Type-20 Heavy Tank | Primeva | 24M | Two guns, the thickest armor and the lowest speed | Type-12 |
| M15 Gremlin | Both | 1.6M | Small robot with a gun and two missiles, can be dropped by parachute | AFV8 IFV |
| HLT Command Post | Boscali | 14M | Shares what its radar sees from a mast over the trees | HLT radar truck |
| MSV Command Post | Primeva | 14M | The same on the other side's truck | MSV radar truck |
| DLV-2 Drone Launcher | Primeva | 18M | Launches combat drones without a runway, one every two minutes | MSV radar truck |
| Linebreaker SPG | Primeva | 15.5M | 152 mm howitzer that fires over hills, on tracks and behind armor | Linebreaker IFV |
| Linebreaker EW | Primeva | 9.5M | Jams one radar at a time within 25 km, and radar-guided missiles within 10 km | Linebreaker APC |
| Kolos Land Cruiser | Neither | 120M | Land warship with a destroyer's weapons. Only missions, players and RTS commanders field it | Type-12 |

The DLV-2 is an airbase with one hangar, as the game's carriers are. So players choose it on the map and in the hangar menu, and the
computer launches from it too. It has to stand still on level ground. The drone leaves in flight, faster than its take-off speed.

The Kolos takes its small guns, missile cells, laser and radar from the game's ships while the game starts. Its big turrets are two of
the Type-12's with the shells of the destroyer's railgun.

The two Linebreakers keep the game's hull, tracks and armor, and only the turret or the jammer is ours. The howitzer's gun, aim and way of
fighting are those of the game's artillery truck, read from it while the game starts. The game's jamming pod draws its power from an
aircraft, so the jammer has a script of its own that disturbs radars the same way.

Boscali's wear the plain green of the Type-12, Primeva's the sand and dark pixels of the Spearhead, as in the game's own missions.
Those two are more modern and stay ahead of the real ones here.

Six vehicles borrow the weapon of another mod: Spike NLOS, BrahMos, Shahed-136, the interceptor drone, the Centurion's laser and
the FS-41's railgun. The plugin looks for it in the running game. Most mods bring their
weapons late, so it looks again at every scene the game loads. Without that mod, the vehicle is left out and the log says so.

## How it works

- `Vehicle.cs` is the table: names, prices, armor, speed, and the weapons in one line each.
- `Build.cs` puts our parts on the copy; `Build.Weapons.cs` arms it.
- `Build.CommandPost.cs`, `Build.DroneTruck.cs`, `Build.Linebreaker.cs` and `Build.LandCruiser.cs` build the vehicles that are no tanks or launchers.
  `Build.Ships.cs` copies a weapon out of a ship and points its scripts at the vehicle.
- `DroneHangar.cs` holds what the game does only for ships: it registers the truck as an airbase and sends the drone off in flight.
- `TankFile.cs` reads a vehicle's `.tank` file: shapes near and far, closed shapes for hits, and compressed pictures.
- `Plugin.cs` enters the vehicles in the game's list, again whenever the game reloads it.
- `RoofJammer.cs` picks the jammer's target, turns its panels and disturbs it.
- `ShipsOnly.cs` keeps the BrahMos for ships. `SidePaint.cs` gives the Gremlin its side's colors.
- `Hidden.cs` lists every private field of the game this touches.

The keys that missions use start with `TankPack_`. Never change one.

## Making the vehicles

The shapes and the paint are written as Python. With `pip install bpy etcpak pillow numpy scipy`:

```
cd model
python make.py abrams <work folder>
python export.py <work folder> ../data
```

`make.py` stops with an error if a surface that stands in the open came out black. It takes one or two minutes for each vehicle. `tankette:primeva` is the Gremlin in the other side's paint. `command:msv` is the command post for the other truck.
A vehicle with other moving parts than a tank's names them in `TURNS`, its muzzles in `SHOTS`, and its shapes for hits in `SOLID` and `BLOCKS`. The files are 3 to 4 MB each,
so git ignores the `data` folder.

## Checking

`check/run.sh <game folder>` runs the plugin's code outside the game. It checks that the game still has every private field, that the hooks fit, and that
each vehicle has all its parts, stands on its tracks or wheels, can't take its own hull for the ground and has a clear line of fire to all sides.
