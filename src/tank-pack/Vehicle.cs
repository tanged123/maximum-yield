using System;
using UnityEngine;

namespace TankPack;

/// <summary>What sets one of our vehicles apart. Lengths are in metres, masses in tonnes, prices in millions, speeds in km/h.</summary>
internal sealed class Vehicle
{
    /// <summary>The name in mission files. Never change one.</summary>
    internal string Key;
    internal string File, Name, Code, About;
    /// <summary>The game's vehicle it is made from.</summary>
    internal string Base;
    internal float Price;
    /// <summary>Of the hull and of what turns on it. 0 keeps the game's, as on the trucks.</summary>
    internal float HullMass, TurretMass;
    /// <summary>From the ground to the vehicle's own zero.</summary>
    internal float Ride = 1.36f;
    internal float Road, OffRoad;
    /// <summary>The gun sits in the hull. What stands on the roof then doesn't turn with it.</summary>
    internal bool NoTurret;
    /// <summary>What a shell has to pierce. The game's Type-12 has 600 and 700, its Spearhead 950 and 1450.</summary>
    internal float HullArmour, TurretArmour;
    /// <summary>The class weapons compare themselves with, 6 for the game's tanks, and how many hits the computer reckons with.</summary>
    internal float ArmourClass, Toughness;
    internal VehicleType Type;
    /// <summary>What the computer uses it against. Null keeps that of the game's vehicle.</summary>
    internal RoleIdentity? Role;
    /// <summary>The weapon it borrows from another mod, by the missile's key or the name of its data. Without it there is no such vehicle.</summary>
    internal string Borrows;
    /// <summary>How many times harder than on a tank a shell has to hit for the same damage, once it is through the armor. For giants.</summary>
    internal float Bulk = 1;
    /// <summary>Rebuilds the game's vehicle into ours. Null for those whose Base already says how.</summary>
    internal Action<Build> Body;
    /// <summary>Gives it its weapons. Null for those that have none, or get them with their Body.</summary>
    internal Action<Build> Arm;

    /// <summary>Its shapes and paint. One that both sides use has a second paint.</summary>
    internal string[] Files => Base == "AFV8_IFV" ? new[] { File, File + "_primeva" } : new[] { File };

    /// <summary>Tells the vehicles apart in multiplayer, so it only depends on the key.</summary>
    internal int NetworkId
    {
        get
        {
            uint hash = 2166136261;
            foreach (char c in Key) hash = (hash ^ c) * 16777619;
            return (int)hash;
        }
    }

    private static readonly RoleIdentity Tank = new RoleIdentity { antiSurface = .7f, antiAir = .2f };

    internal static readonly Vehicle[] All =
    {
        new Vehicle
        {
            Key = "TankPack_M1A2", File = "abrams", Name = "M1A2 Abrams", Code = "MBT", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Main battle tank with a 120 mm smoothbore gun. Thick turret armor and a quick crew make up for its age beside today's Spearhead.",
            Price = 10.5f, HullMass = 53, TurretMass = 9, Road = 67, OffRoad = 50, HullArmour = 560, TurretArmour = 680, ArmourClass = 6, Toughness = 3,
            Arm = b => b.Cannon("120mm Cannon", pierce: 2300, range: 4500, reload: 4.5f, spread: 1.7f, rounds: 42),
        },
        new Vehicle
        {
            Key = "TankPack_Leopard1A5", File = "leopard", Name = "Leopard 1A5", Code = "MBT", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Cold War tank built for speed. Its 105 mm gun still kills lighter vehicles and older tanks, but its armor stops little more than autocannons.",
            Price = 7, HullMass = 34, TurretMass = 7, Road = 80, OffRoad = 66, HullArmour = 220, TurretArmour = 260, ArmourClass = 4, Toughness = 2,
            Arm = b => b.Cannon("105mm Cannon", pierce: 1300, range: 4000, reload: 5, spread: 2, rounds: 55),
        },
        new Vehicle
        {
            Key = "TankPack_T90M", File = "t90m", Name = "T-90M", Code = "MBT", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Main battle tank with a 125 mm gun that can also launch guided missiles, for targets beyond the reach of its shells.",
            Price = 10.2f, HullMass = 41, TurretMass = 6, Road = 65, OffRoad = 50, HullArmour = 520, TurretArmour = 640, ArmourClass = 6, Toughness = 3,
            Arm = b =>
            {
                b.Cannon("125mm Cannon", pierce: 2100, range: 4000, reload: 5.5f, spread: 1.8f, rounds: 43);
                b.GunMissiles(count: 4, range: 5000);
                b.Sees(6000);
            },
        },
        new Vehicle
        {
            Key = "TankPack_T72B3", File = "t72b3", Name = "T-72B3", Code = "MBT", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Cold War tank with explosive armor and newer sights. Slower to load and less accurate than modern tanks, but cheap enough to come in numbers.",
            Price = 8.5f, HullMass = 38, TurretMass = 6, Road = 60, OffRoad = 45, HullArmour = 380, TurretArmour = 450, ArmourClass = 5, Toughness = 2.5f,
            Arm = b => b.Cannon("125mm Cannon", pierce: 1800, range: 4000, reload: 6.5f, spread: 2.6f, rounds: 39),
        },
        new Vehicle
        {
            Key = "TankPack_TOS1A", File = "tos1a", Name = "TOS-1A", Code = "ART", Base = "Truck2-MLRS", Type = VehicleType.ART, Role = new RoleIdentity { antiSurface = 1 },
            About = "Twenty-four thermobaric rockets on a tank hull. It has to come within 6 km, then levels whatever stands there. The launcher itself has hardly any armor.",
            Price = 10, HullMass = 36, TurretMass = 9, Road = 60, OffRoad = 45, HullArmour = 380, TurretArmour = 60, ArmourClass = 5, Toughness = 2,
            Arm = b => b.Rockets("TOS Rocket", from: 1200, to: 6000, interval: .5f, reload: 120),
        },
        new Vehicle
        {
            Key = "TankPack_Pereh", File = "pereh", Name = "Pereh", Code = "ATGM", Base = "Truck2-MLRS", Type = VehicleType.ART, Role = new RoleIdentity { antiSurface = 1 },
            About = "Looks like an old gun tank, but the gun is a dummy. Twelve Spike NLOS missiles rise from the turret and strike targets behind hills, far outside any tank's reach.",
            Price = 12, HullMass = 43, TurretMass = 8, Road = 55, OffRoad = 42, HullArmour = 300, TurretArmour = 300, ArmourClass = 5, Toughness = 2,
            Borrows = "EWP_SPIKENLOS_Missile",
            Arm = b => b.Missiles(b.Vehicle.Borrows, push: 20, interval: 6, reload: 90, lowest: 12, highest: 28),
        },
        new Vehicle
        {
            Key = "TankPack_Shahed", File = "shahed", Name = "MSV Shahed Launcher", Code = "UAV", Base = "Truck2-TBM", Type = VehicleType.ART, Role = new RoleIdentity { antiSurface = 1 },
            About = "Truck with five Shahed-136 one-way attack drones. They are slow and easy to shoot down one by one, so they are best sent together. Unarmored.",
            Price = 7, Ride = 1.21f, ArmourClass = 1, Toughness = .5f,
            Borrows = "Shahed136_Missile",
            Arm = b => b.Missiles(b.Vehicle.Borrows, push: 45, interval: 4, reload: 240, lowest: 20, highest: 20),
        },
        new Vehicle
        {
            Key = "TankPack_BrahMos", File = "brahmos", Name = "MSV BrahMos Launcher", Code = "ASM", Base = "Truck2-TBM", Type = VehicleType.ART, Role = new RoleIdentity { antiSurface = 1 },
            About = "Coastal defense truck with two supersonic BrahMos missiles. It only fires at ships and needs someone else to find them. Unarmored.",
            Price = 18, Ride = 1.21f, ArmourClass = 1, Toughness = .5f,
            Borrows = "BRAHMOS_Missile",
            Arm = b =>
            {
                b.Missiles(b.Vehicle.Borrows, push: 30, interval: 8, reload: 300, lowest: 40, highest: 40);
                b.OnlyShips();
            },
        },
        new Vehicle
        {
            Key = "TankPack_VanguardLaser", File = "escort", Name = "Vanguard LADS", Code = "LADS", Base = "Truck2-LADS", Type = VehicleType.AAA, Role = new RoleIdentity { antiAir = 1, antiMissile = 1 },
            About = "Air defense laser on a tank hull. It drives with the tanks it guards and burns down missiles, bombs and drones on their way in.",
            Price = 24, HullMass = 42, TurretMass = 6, Road = 70, OffRoad = 58, HullArmour = 420, TurretArmour = 200, ArmourClass = 5, Toughness = 2,
            Borrows = "Centurion_Cram_Info",
            Arm = b => b.Beam(b.Vehicle.Borrows, power: 400, burn: 20, sees: 8000),
        },
        new Vehicle
        {
            Key = "TankPack_VanguardDrones", File = "hive", Name = "Vanguard C-UAS", Code = "C-UAS", Base = "Truck2-LADS", Type = VehicleType.AAA, Role = new RoleIdentity { antiAir = 1, antiMissile = .6f },
            About = "Fourteen interceptor drones on a tank hull. They ram other drones, helicopters and slow missiles within 5 km. Fast jets outrun them.",
            Price = 12, HullMass = 37, TurretMass = 3, Road = 72, OffRoad = 60, HullArmour = 420, TurretArmour = 120, ArmourClass = 5, Toughness = 2,
            Borrows = "qs46_quad",
            Arm = b => b.Drones(b.Vehicle.Borrows, interval: 2, reload: 90, tilt: 24),
        },
        new Vehicle
        {
            Key = "TankPack_Railgun", File = "railgun", Name = "Type-17 Railgun TD", Code = "TD", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Tank destroyer without a turret. Its railgun reaches 8 km and goes through any armor, but only swings a little to each side, and its own armor is thin.",
            Price = 14, HullMass = 40, TurretMass = 4, Road = 65, OffRoad = 50, HullArmour = 260, TurretArmour = 200, NoTurret = true, ArmourClass = 4, Toughness = 2,
            Borrows = "Aryx_Interceptor1_PulseRailgun_Info",
            Arm = b =>
            {
                b.Railgun(b.Vehicle.Borrows, range: 8000, reload: 9, rounds: 30);
                b.Swings(turn: 25, rate: 12, lowest: -4, highest: 12);
                b.Sees(8500);
            },
        },
        new Vehicle
        {
            Key = "TankPack_Behemoth", File = "behemoth", Name = "Type-20 Heavy Tank", Code = "HT", Base = "MBT", Type = VehicleType.MBT, Role = Tank,
            About = "Breakthrough tank with two 130 mm guns that fire together, on four tracks. Nothing on the ground is tougher and nothing is slower, which makes it a job for bombers.",
            Price = 24, HullMass = 80, TurretMass = 18, Road = 42, OffRoad = 34, HullArmour = 1100, TurretArmour = 1500, ArmourClass = 6, Toughness = 5,
            Arm = b =>
            {
                b.Cannon(null, pierce: 2500, range: 4500, reload: 8, spread: 2.5f, rounds: 40);
                b.Swings(turn: 10000, rate: 18, lowest: -6, highest: 15);
            },
        },
        new Vehicle
        {
            Key = "TankPack_Gremlin", File = "tankette", Name = "M15 Gremlin", Code = "UGV", Base = "AFV8_IFV", Type = VehicleType.UGV, Role = new RoleIdentity { antiSurface = .5f, antiAir = .15f },
            About = "Tracked robot with a 25 mm gun and two anti-tank missiles. Small, cheap and easy to lose. Transport planes can drop it by parachute.",
            Price = 1.6f, HullMass = 4, TurretMass = .5f, Ride = .68f, Road = 70, OffRoad = 50, HullArmour = 60, TurretArmour = 60, ArmourClass = 2, Toughness = .4f,
            Arm = b => b.GremlinWeapons(),
        },
        new Vehicle
        {
            Key = "TankPack_HLT_CP", File = "command", Name = "HLT Command Post", Code = "CP", Base = "HLT-R", Type = VehicleType.RDR,
            About = "Truck with a staff shelter. When it stops, a mast lifts its radar four meters over the roof, so it sees past trees and low hills, and shares what it finds with its whole side. Unarmored.",
            Price = 14, ArmourClass = 1, Toughness = .5f,
            Body = b => b.CommandPost(new Vector3(0f, .31f, -2.3f)),
        },
        new Vehicle
        {
            Key = "TankPack_MSV_CP", File = "command_msv", Name = "MSV Command Post", Code = "CP", Base = "Truck2-R", Type = VehicleType.RDR,
            About = "Truck with a staff shelter. When it stops, a mast lifts its radar four meters over the roof, so it sees past trees and low hills, and shares what it finds with its whole side. Unarmored.",
            Price = 14, ArmourClass = 1, Toughness = .5f,
            Body = b => b.CommandPost(new Vector3(0f, .04f, -1.75f)),
        },
        new Vehicle
        {
            Key = "TankPack_DroneTruck", File = "drone_truck", Name = "DLV-2 Drone Launcher", Code = "UAV", Base = "Truck2-R", Type = VehicleType.TRUCK,
            About = "Twelve-wheeled truck that launches combat drones without a runway. Choose it on the map like a carrier: it has to stand still, then raises its box and sends the drone off in flight, one every two minutes. Drones can't land on it.",
            Price = 18, HullMass = 30, TurretMass = 6, Ride = 1.25f, Road = 80, OffRoad = 40, HullArmour = 60, TurretArmour = 60, ArmourClass = 2, Toughness = 1,
            Body = b => b.DroneTruck(angle: 20, doorAngle: 112, wait: 120),
        },
        new Vehicle
        {
            Key = "TankPack_Linebreaker_SPG", File = "linebreaker_spg", Name = "Linebreaker SPG", Code = "ARTY", Base = "Linebreaker_IFV", Type = VehicleType.ART, Role = new RoleIdentity { antiSurface = 1 },
            About = "Self-propelled 152 mm howitzer on the Linebreaker's hull. It fires over hills from far behind the front, like the artillery truck, but keeps its armor and its tracks.",
            Price = 15.5f, Ride = 1.29f, ArmourClass = 4, Toughness = 1.5f,
            Body = b => b.Howitzer(),
        },
        new Vehicle
        {
            Key = "TankPack_Linebreaker_EW", File = "linebreaker_ew", Name = "Linebreaker EW", Code = "EW", Base = "Linebreaker_APC", Type = VehicleType.AFV,
            About = "Jammer on the Linebreaker's hull. It blinds one enemy radar at a time within 25 km, and radar-guided missiles within 10 km, if it has a clear view of them. It keeps the carrier's machine gun.",
            Price = 9.5f, Ride = 1.29f, ArmourClass = 4, Toughness = 1.5f,
            Body = b => b.RoofJammer(range: 25000),
        },
        new Vehicle
        {
            Key = "TankPack_Kolos", File = "kolos", Name = "Kolos Land Cruiser", Code = "LC", Base = "MBT", Type = VehicleType.MBT, Role = new RoleIdentity { antiSurface = .9f, antiAir = .8f, antiMissile = .6f },
            About = "Land warship with a destroyer's weapons: two twin railgun turrets that reach 45 km, 24 missile cells, four small guns, a laser and a radar. It takes about ten heavy hits, and at 22 km/h off the road it can't run from anything.",
            Price = 120, HullMass = 3600, TurretMass = 100, Ride = 2.66f, Road = 30, OffRoad = 22, HullArmour = 900, TurretArmour = 900, Bulk = 35, ArmourClass = 6, Toughness = 20,
            Body = b => b.LandCruiser(),
        },
    };
}
