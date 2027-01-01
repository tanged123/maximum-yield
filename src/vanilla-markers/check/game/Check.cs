// Runs the plugin on the game's real unit list outside the game. run.sh stubs Unity's native calls first.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;
using VanillaMarkers;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run();
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static readonly Dictionary<Sprite, string> names = new Dictionary<Sprite, string>();
    private static readonly List<UnitDefinition> boats = new List<UnitDefinition>(), carriers = new List<UnitDefinition>();
    private static AircraftDefinition j20, boat;

    /// <summary>Many mods do this: they add their aircraft once the game has loaded its list.</summary>
    private static void AddLate(Encyclopedia __instance)
    {
        __instance.aircraft.Add(j20);
        __instance.aircraft.Add(boat);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        Markers.NameOf = sprite => names[sprite];
        Markers.IsSubmarine = boats.Contains;
        Markers.HasAirbase = carriers.Contains;

        Sprite plane = Picture("hudIcon_aircraft"), shipFriend = Picture("hudIcon_ship_friendly"), shipEnemy = Picture("hudIcon_ship_hostile"),
            deckFriend = Picture("hudIcon_carrier_friendly"), deckEnemy = Picture("hudIcon_carrier_hostile"), missile = Picture("hudIcon_missile"),
            samFriend = Picture("hudIcon_sam_friendly"), samEnemy = Picture("hudIcon_sam_hostile"),
            truck = Picture("mapIcon_vehicle"), rocket = Picture("incomingMissile"), outline = Picture("J20_Icon"), own = Picture("somebody's drawing");

        // Buildings are the one kind that the game can list without a prefab, so they carry its pictures here.
        var book = New<Encyclopedia>();
        foreach (FieldInfo list in typeof(Encyclopedia).GetFields().Where(f => !f.IsStatic && typeof(System.Collections.IList).IsAssignableFrom(f.FieldType)))
            list.SetValue(book, Activator.CreateInstance(list.FieldType));
        int n = 0;
        foreach (Sprite[] p in new[] { new[] { plane, plane, truck }, new[] { shipFriend, shipEnemy, rocket }, new[] { deckFriend, deckEnemy, null }, new[] { missile, missile, null }, new[] { samFriend, samEnemy, null } })
            book.buildings.Add(Unit<BuildingDefinition>("vanilla" + n++, p[0], p[1], p[2]));
        j20 = Unit<AircraftDefinition>("J-20A", outline, outline, outline);
        boat = Unit<AircraftDefinition>("Borei", own, own, own);
        boats.Add(boat);

        var harmony = new Harmony("check");
        MethodInfo load = AccessTools.Method(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes);
        harmony.Patch(load, postfix: new HarmonyMethod(typeof(Check), nameof(AddLate)));
        Plugin.Install(harmony);
        load.Invoke(book, null);

        That(j20.friendlyIcon == plane && j20.hostileIcon == plane, "the J-20 gets the game's aircraft marker");
        That(j20.mapIcon == outline, "and keeps its outline on the map");
        That(boat.friendlyIcon == shipFriend && boat.hostileIcon == shipEnemy, "a submarine gets the ship markers");
        That(book.buildings[0].friendlyIcon == plane && book.buildings[4].hostileIcon == samEnemy, "the game's own units stay as they are");

        var flying = Unit<ShipDefinition>("Aigaion", own, own, own);
        carriers.Add(flying);
        That(Markers.Apply(flying) && flying.friendlyIcon == deckFriend && flying.hostileIcon == deckEnemy, "a flying carrier gets the carrier markers");
        That(!Markers.Apply(flying), "a second look changes nothing");

        var bomb = Unit<MissileDefinition>("Bomb", own, own, own);
        That(Markers.Apply(bomb) && bomb.hostileIcon == missile && bomb.mapIcon == rocket && bomb.iconSize == 0.5f, "a missile gets the missile pictures at their size");

        var bare = Unit<MissileDefinition>("Copy without pictures", null, null, null);
        bare.mapIconSize = 1f;
        That(Markers.Apply(bare) && bare.friendlyIcon == missile && bare.hostileIcon == missile && bare.mapIcon == rocket && bare.mapIconSize == 0.5f && bare.mapOrient, "a missile without pictures gets them, not a square on the map");
        var boxed = Unit<MissileDefinition>("Missile with a vehicle's box", missile, missile, truck);
        That(Markers.Apply(boxed) && boxed.mapIcon == rocket, "nor a vehicle's box");
        That(!Markers.Apply(bare) && !Markers.Apply(boxed), "and only once");

        var launcher = Unit<VehicleDefinition>("Launcher", own, samEnemy, own);
        launcher.code = "SAM R";
        That(Markers.Apply(launcher) && launcher.friendlyIcon == samFriend && launcher.hostileIcon == samEnemy && launcher.mapIcon == truck, "a launcher gets the launcher marker");

        var copy = Unit<VehicleDefinition>("Copy", Picture("hudIcon_sam_friendly"), samEnemy, truck);
        copy.code = "MBT";
        That(Markers.Apply(copy) && copy.friendlyIcon == samFriend, "a mod's copy of a marker is swapped for the same one of the game");

        var tent = Unit<BuildingDefinition>("Tent", shipFriend, shipEnemy, own);
        That(Markers.Apply(tent) && tent.mapIcon == null, "a building becomes a rectangle on the map");
        That(!Markers.Apply(Unit<BuildingDefinition>("Rock", null, null, null)), "a unit without a picture stays without");
        That(!Markers.Apply(null), "no unit does no harm");

        var tank = Unit<VehicleDefinition>("Tank", own, own, truck);
        tank.code = "MBT";
        That(!Markers.Apply(tank) && tank.friendlyIcon == own, "a marker that the game no longer has leaves the unit alone");

        CheckSymbols(truck, own, plane, samEnemy);
        CheckWeaponScreen();
        CheckDarkGround();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckDarkGround()
    {
        That(Markers.OnHud.Any() && Markers.OnHud.All(sprite => names[sprite].StartsWith("hudIcon_")), "only the game's HUD markers get a black ground");
        // The ground, its brightest spots, and a line of a marker with its soft edge.
        var pixels = new[] { new Color32(0, 0, 0, 255), new Color32(1, 1, 1, 255), new Color32(8, 4, 8, 255), new Color32(24, 28, 24, 255), new Color32(255, 255, 255, 255) };
        That(DarkGround.Blacken(pixels) == 2 && pixels.Take(3).All(p => p.r + p.g + p.b == 0) && pixels[3].g == 28 && pixels[4].r == 255, "the ground turns black and the lines stay");
        That(DarkGround.Blacken(pixels) == 0, "and is black after that");
    }

    /// <summary>The same units with the map symbols on. Pictures stand in for the ones that Unity would make.</summary>
    private static void CheckSymbols(Sprite square, Sprite drawing, Sprite plane, Sprite launcherMarker)
    {
        Sprite tankSymbol = Picture("mapSymbol_tank"), carrierSymbol = Picture("mapSymbol_carrier"), clean = Picture("clean"), broken = Picture("broken");
        MapPictures.Add("tank", tankSymbol);
        MapPictures.Add("carrier", carrierSymbol);
        MapPictures.Clean = sprite => sprite == broken ? throw new InvalidOperationException() : clean;

        MapPictures.LengthOf = sprite => 1f;
        var tank = Unit<VehicleDefinition>("Tank", launcherMarker, launcherMarker, square);
        tank.code = "MBT";
        That(Markers.Apply(tank) && tank.mapIcon == tankSymbol && tank.friendlyIcon == launcherMarker, "the game's tank gets the tank symbol in lists, not on the HUD");
        That(Markers.TryMap(tank, out Sprite shown) && shown == square, "and keeps the game's square on the map");
        That(!Markers.Apply(tank) && tank.mapIcon == tankSymbol, "a second look changes nothing");

        var ship = Unit<ShipDefinition>("Carrier", launcherMarker, launcherMarker, drawing);
        ship.mapIconSize = 4f;
        carriers.Add(ship);
        That(Markers.Apply(ship) && ship.mapIcon == carrierSymbol, "a carrier gets the carrier symbol");
        That(Markers.TryMap(ship, out shown) && shown == drawing && ship.mapIconSize == 2f, "and keeps its own picture on the map, drawn smaller");
        That(!Markers.Apply(ship) && ship.mapIconSize == 2f, "and is made smaller only once");

        // As Blueprinter and others make their units: a copy of one that has our picture already.
        var tankCopy = Unit<VehicleDefinition>("Tank copy", launcherMarker, launcherMarker, tankSymbol);
        tankCopy.code = "MBT";
        That(Markers.Apply(tankCopy) && tankCopy.mapIcon == tankSymbol && Markers.TryMap(tankCopy, out shown) && shown == square, "a copy of a changed vehicle shows the game's square on the map too");
        That(!Markers.Apply(tankCopy), "and is looked at only once");
        var shipCopy = Unit<ShipDefinition>("Carrier copy", launcherMarker, launcherMarker, carrierSymbol);
        shipCopy.mapIconSize = 4f;
        carriers.Add(shipCopy);
        That(Markers.Apply(shipCopy) && shipCopy.mapIcon == carrierSymbol && Markers.TryMap(shipCopy, out shown) && shown == drawing && shipCopy.mapIconSize == 2f, "a copy of a changed ship shows the first one's picture on the map, made smaller too");

        var jet = Unit<AircraftDefinition>("Jet", plane, plane, drawing);
        jet.mapIconSize = 2f;
        That(Markers.Apply(jet) && jet.mapIcon == clean && jet.mapIconSize == 2f, "an aircraft gets its cleaned outline in lists");
        That(Markers.TryMap(jet, out shown) && shown == drawing, "and keeps its own picture and size on the map");
        That(!Markers.Apply(jet) && Markers.TryMap(jet, out shown) && shown == drawing, "and only once");

        var jetCopy = Unit<AircraftDefinition>("Jet copy", plane, plane, clean);
        That(Markers.Apply(jetCopy) && Markers.TryMap(jetCopy, out shown) && shown == drawing, "a copy of a changed aircraft shows the first one's outline on the map");

        var odd = Unit<AircraftDefinition>("Odd", plane, plane, broken);
        That(!Markers.Apply(odd) && odd.mapIcon == broken && !Markers.TryMap(odd, out _), "an outline that can't be read stays");

        // Their keys are in the records as units that came with another one's picture.
        Sprite fromModel = Picture("from the model");
        MapPictures.OfModel = unit => unit.unitName == "No model" ? null : unit.unitName == "Bad model" ? throw new InvalidOperationException() : fromModel;
        MapPictures.LengthOf = sprite => sprite == drawing ? 0.5f : 1f;
        Func<string, AircraftDefinition> named = name => { var it = Unit<AircraftDefinition>(name, plane, plane, drawing); it.jsonKey = "Su34_Fullback"; it.mapIconSize = 2f; return it; };
        var fullback = named("Su-34");
        That(Markers.Apply(fullback) && fullback.mapIcon == fromModel && !Markers.TryMap(fullback, out _), "an aircraft with another one's outline gets one from its model, in lists and on the map");
        That(fullback.mapIconSize == 1f, "drawn as long as the old one was");
        That(!Markers.Apply(fullback) && fullback.mapIcon == fromModel, "and only once");
        foreach (string name in new[] { "No model", "Bad model" })
        {
            var hollow = named(name);
            That(Markers.Apply(hollow) && hollow.mapIcon == clean && Markers.TryMap(hollow, out shown) && shown == drawing, $"{name}: keeps the picture it had");
        }
        MapPictures.Add("frigate", tankSymbol);
        var frigate = Unit<ShipDefinition>("Constellation", launcherMarker, launcherMarker, drawing);
        frigate.jsonKey = "Constellation_FFG";
        frigate.mapIconSize = 2f;
        That(Markers.Apply(frigate) && frigate.mapIcon == tankSymbol && Markers.TryMap(frigate, out shown) && shown == fromModel && frigate.mapIconSize == 1f, "a ship shows its model on the map and its symbol in lists");
        That(!Markers.Apply(frigate) && frigate.mapIconSize == 1f, "and only once");

        var radar = Unit<VehicleDefinition>("Radar", launcherMarker, launcherMarker, drawing);
        radar.code = "RDR";
        That(Markers.Apply(radar) && radar.mapIcon == square, "without its symbol a vehicle still gets the game's square");
        var truckOfMod = Unit<VehicleDefinition>("Mod tank", launcherMarker, launcherMarker, drawing);
        truckOfMod.code = "MBT";
        That(Markers.Apply(truckOfMod) && truckOfMod.mapIcon == tankSymbol && Markers.TryMap(truckOfMod, out shown) && shown == square, "a mod's own vehicle picture gives way to the square on the map");
        var hut = Unit<BuildingDefinition>("Hut", launcherMarker, launcherMarker, drawing);
        That(Markers.Apply(hut) && hut.mapIcon == null, "buildings stay rectangles");
        MapPictures.Add("aa_gun_fixed", tankSymbol);
        var gun = Unit<BuildingDefinition>("Gun", launcherMarker, launcherMarker, null);
        gun.jsonKey = "Emplacement1_23mm";
        That(Markers.Apply(gun) && gun.mapIcon == tankSymbol && !Markers.Apply(gun), "an emplaced gun gets its symbol, though it is a building without a picture");
        That(Markers.TryMap(gun, out shown) && shown == null, "and stays a rectangle on the map");
    }

    /// <summary>
    /// The game gives its screen one entry per pylon. The F-4E has 14 pylons in seven groups, the Su-35S a gun and 12 in eight.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckWeaponScreen()
    {
        FieldInfo entries = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets");
        Type entry = entries.FieldType.GetElementType();
        foreach (var plane in new[] { ("a jet that fits its screen", new[] { 1, 2, 2 }, 0), ("F-4E", new[] { 1, 2, 2, 1, 2, 4, 2 }, 7), ("Su-35S", new[] { 1, 2, 2, 2, 2, 2, 1, 1 }, 6) })
        {
            var screen = New<PylonIndicator>();
            entries.SetValue(screen, Array.CreateInstance(entry, 7));
            var weapons = New<WeaponManager>();
            AccessTools.Field(typeof(WeaponManager), "HardpointsIndexes").SetValue(weapons, new Dictionary<int, List<Weapon>>()); // nothing armed yet
            int next = 0;
            weapons.hardpointSets = plane.Item2.Select(count =>
            {
                var set = New<HardpointSet>();
                set.hardpoints = Enumerable.Range(0, count).Select(_ => { var pylon = New<Hardpoint>(); pylon.HardpointIndex = next++; return pylon; }).ToList();
                return set;
            }).ToArray();
            That(WeaponScreen.Fit(screen, weapons) == plane.Item3, $"{plane.Item1}: {plane.Item3} entries added to the weapon screen");
            var all = (Array)entries.GetValue(screen);
            for (int i = 7; i < next; i++)
            {
                AccessTools.Method(entry, "ComputeSaturationRatios").Invoke(all.GetValue(i), null);
                AccessTools.Method(entry, "Update").Invoke(all.GetValue(i), new object[] { Color.gray, false });
            }
            That(WeaponScreen.Fit(screen, weapons) == 0, $"{plane.Item1}: a second look changes nothing");
        }
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static Sprite Picture(string name)
    {
        var sprite = New<Sprite>();
        names[sprite] = name;
        return sprite;
    }

    private static T Unit<T>(string name, Sprite friendly, Sprite hostile, Sprite map) where T : UnitDefinition
    {
        var unit = New<T>();
        unit.jsonKey = unit.unitName = name;
        unit.friendlyIcon = friendly;
        unit.hostileIcon = hostile;
        unit.mapIcon = map;
        return unit;
    }
}
