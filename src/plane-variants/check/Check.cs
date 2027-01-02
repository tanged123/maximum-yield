// Builds the variants' changes on stand-ins of their originals, with the game's own classes, outside the game.
// The stand-ins have the parts and components that the real aircraft have (read from their files); Unity itself is src/looks/check/Engine.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using PlaneVariants;
using PlaneVariants.F4j;
using PlaneVariants.Mig29k;
using PlaneVariants.P220m;
using PlaneVariants.Su39;
using UnityEngine;

internal static class Check
{
    private static int failed;

    private static void That(bool right, string what)
    {
        Console.WriteLine((right ? "ok    " : "FAIL  ") + what);
        if (!right) failed++;
    }

    private static Node Node(string name, Node parent = null)
    {
        Node node = Engine.Of(new GameObject(name));
        node.Parent = parent;
        if (parent != null) parent.Children.Add(node);
        return node;
    }

    private static T Field<T>(object owner, string name) { return (T)AccessTools.Field(owner.GetType(), name).GetValue(owner); }

    private static WeaponMount Mount(string key)
    {
        if (Encyclopedia.WeaponLookup.TryGetValue(key, out WeaponMount known)) return known;
        var mount = Engine.New<WeaponMount>();
        mount.jsonKey = key;
        Encyclopedia.WeaponLookup[key] = mount;
        return mount;
    }

    private static int Main(string[] arguments)
    {
        try
        {
            Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
            Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
            Su39();
            MiG29K();
            P220M();
            F4J(arguments.FirstOrDefault());
        }
        catch (Exception problem)
        {
            That(false, "stopped: " + problem);
        }
        Console.WriteLine(failed == 0 ? "All checks passed" : failed + " checks FAILED");
        return failed == 0 ? 0 : 1;
    }

    private static Aircraft Frogfoot(WeaponMount bomb)
    {
        Node root = Node("Su25"), front = Node("fuselage_F", root), cockpit = Node("cockpit", front), nose = Node("nose", cockpit), rear = Node("fuselage_R", root), tail = Node("tail", rear);
        var aircraft = Engine.Add<Aircraft>(root);
        foreach (Node part in new[] { root, front, cockpit, nose, rear, tail }) Engine.Add<AeroPart>(part).mass = 1000f;
        foreach (string side in new[] { "L", "R" }) Engine.Add<Turbofan>(Node("engine_" + side, root)).staticThrust = 40000f;
        Engine.Add<TargetDetector>(root);
        Engine.Add<RadarJammer>(root);
        Engine.Add<FlareEjector>(root).ammo = 120;
        aircraft.weaponManager = Engine.Add<WeaponManager>(cockpit);
        aircraft.weaponManager.hardpointSets = Enumerable.Range(0, 7).Select(i => new HardpointSet { name = "station " + i, weaponOptions = new List<WeaponMount> { null, bomb } }).ToArray();
        return aircraft;
    }

    private static void Su39()
    {
        WeaponMount bomb = Mount("bomb"), vikhr = Mount("ka50iii_APU6"), late = Mount("late"), heavy = Mount("EWP_KH31P");
        Aircraft original = Frogfoot(bomb), ours = Frogfoot(bomb);
        var definition = Engine.New<AircraftDefinition>();
        definition.aircraftInfo = new AircraftInfo();
        definition.aircraftParameters = Engine.New<AircraftParameters>();
        var su39 = new Frogfoot39();
        su39.Change(definition, ours);

        Radar radar = ours.GetComponentsInChildren<Radar>(true).SingleOrDefault();
        That(radar != null && ReferenceEquals(Field<Unit>(radar, "attachedUnit"), ours) && Field<Transform>(radar, "scanner") != null, "one radar, tied to the aircraft");
        That(radar != null && Engine.Of(radar).Parent.Name == "fuselage_F", "it breaks off with the part that carries the pod");
        That(radar != null && radar.RadarParameters.maxRange == 35000f && Field<Array>(radar, "rotators") != null, "it sees 35 km");
        TargetDetector sight = Engine.Of(ours).Components.OfType<TargetDetector>().Single();
        That(Field<float>(sight, "visualRange") == 14000f && !(sight is Radar), "the sight, not the radar, sees further");
        That(ours.GetComponentsInChildren<AeroPart>(true).Sum(part => part.mass) == 6900f, "900 kg heavier");
        That(ours.GetComponentsInChildren<Turbofan>(true).All(engine => Math.Abs(engine.staticThrust - 44000f) < 1f), "both engines stronger");
        That(definition.aircraftParameters.rankRequired == 3 && definition.value == 52f, "rank and price");

        original.weaponManager.hardpointSets[3].weaponOptions.Add(late);
        su39.Stock(ours, original);
        su39.Stock(ours, original);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        That(sets[3].weaponOptions.Contains(late), "it takes what another mod gave the Su-25 later");
        That(sets.Count(set => set.weaponOptions.Contains(vikhr)) == 3 && !original.weaponManager.hardpointSets.Any(set => set.weaponOptions.Contains(vikhr)), "Vikhr on three pairs of pylons, and not on the Su-25");
        That(sets[1].weaponOptions.Contains(heavy) && !sets[4].weaponOptions.Contains(heavy), "heavy missiles only further in");
        That(sets.All(set => set.weaponOptions.Distinct().Count() == set.weaponOptions.Count), "nothing twice after the list is filled again");

        // The methods that it patches have to be there.
        var harmony = new Harmony("check");
        Plugin.Apply(harmony, new Variant[] { su39 });
        That(harmony.GetPatchedMethods().Count() == 4, "the game has the four methods that it patches");
    }

    private static AircraftDefinition Definition()
    {
        var definition = Engine.New<AircraftDefinition>();
        definition.aircraftInfo = new AircraftInfo();
        definition.aircraftParameters = Engine.New<AircraftParameters>();
        return definition;
    }

    /// <summary>An aircraft with these parts, all on its middle, and one station for each name. Each station takes a weapon of its own.</summary>
    private static Aircraft Plane(string[] parts, params string[] stations)
    {
        Node root = Node("plane");
        var aircraft = Engine.Add<Aircraft>(root);
        foreach (string part in parts) Engine.Add<AeroPart>(Node(part, root)).mass = 1000f;
        Engine.Add<TargetDetector>(root);
        var radar = Engine.Add<Radar>(root);
        radar.RadarParameters = new RadarParams(50000f, 4f, 0.5f, 0.1f, 0.1f);
        aircraft.weaponManager = Engine.Add<WeaponManager>(root);
        aircraft.weaponManager.hardpointSets = stations.Select(name => new HardpointSet
        {
            name = name, precludingHardpointSets = new List<byte>(), hardpoints = new List<Hardpoint> { new Hardpoint() }, weaponOptions = new List<WeaponMount> { null, Mount(name + " weapon") }
        }).ToArray();
        return aircraft;
    }

    private static string Keys(Loadout loadout) { return string.Join(", ", loadout.mounts.Select(mount => mount.WeaponMount == null ? "-" : mount.WeaponMount.jsonKey)); }

    private static void MiG29K()
    {
        Aircraft ours = Plane(new[] { "forward_fuselage", "centre_wing_L", "centre_wing_R" }, "Inner Pylons", "Tail Hook");
        AircraftDefinition definition = Definition();
        bool refused = false;
        try { new SeaFulcrum().Change(definition, ours); }
        catch (InvalidOperationException) { refused = true; }
        That(refused, "no MiG-29K without a tail hook");

        ours.weaponManager.hardpointSets[1].weaponOptions[1].tailHook = true;
        var gear = Engine.Add<LandingGear>(Node("gear", Engine.Of(ours)));
        AccessTools.Field(typeof(LandingGear), "dampingRate").SetValue(gear, 1000f);
        var engine = Engine.Add<Turbojet>(Node("nacelle", Engine.Of(ours)));
        AccessTools.Field(typeof(Turbojet), "maxThrust").SetValue(engine, 50000f);
        new SeaFulcrum().Change(definition, ours);
        That(Field<float>(gear, "dampingRate") == 1400f && Math.Abs(Field<float>(engine, "maxThrust") - 54500f) < 1f, "a stronger gear and engine");
        That(ours.GetComponentsInChildren<Radar>(true).Single().RadarParameters.maxRange == 80000f, "its radar sees 80 km");
    }

    private static void P220M()
    {
        string[] parts = { "fuselage_F", "fuselage_R", "tail", "wing2_L", "wing2_R" }, stations = { "Dorsal Radar", "Wing Pylons", "Bay Left", "Bay Right", "Rear Bay (combined)", "Tail Laser" };
        Aircraft original = Plane(parts, stations), ours = Plane(parts, stations);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        sets[2].precludingHardpointSets.Add(4);
        sets[2].precludingHardpointSets.Add(3);
        AircraftDefinition definition = Definition();
        definition.aircraftParameters.DefaultPlayerLoadout = new Loadout(sets.Select(set => new Loadout.Mount(set.weaponOptions[1])).ToList());
        var hunter = new SubHunter();
        hunter.Change(definition, ours);
        sets = ours.weaponManager.hardpointSets;
        That(string.Join(", ", sets.Select(set => set.name)) == "Wing Pylons, Bay Left, Bay Right, Outer Wing Pylons", "no radar dish, laser or its battery, and a second pair of pylons");
        That(sets[1].precludingHardpointSets.SequenceEqual(new byte[] { 2 }), "a bay still rules out the station that it did before");
        That(Keys(definition.aircraftParameters.DefaultPlayerLoadout) == "Wing Pylons weapon, Bay Left weapon, Bay Right weapon", "each weapon stays on its station");
        List<Hardpoint> outer = sets[3].hardpoints;
        That(Engine.Of(outer[0].transform).Parent.Name == "wing2_L" && outer[0].transform.position.x == -outer[1].transform.position.x && ReferenceEquals(outer[1].part, ours.GetComponentsInChildren<AeroPart>(true).Single(part => part.name == "wing2_R")), "one pylon under each wing");
        WeaponMount late = Mount("late missile");
        original.weaponManager.hardpointSets[1].weaponOptions.Add(late);
        hunter.Stock(ours, original);
        That(sets[0].weaponOptions.Contains(late) && sets[3].weaponOptions.Contains(late) && !sets[1].weaponOptions.Contains(late), "both pairs of pylons take what the Primrose's take");
        Radar radar = ours.GetComponentsInChildren<Radar>(true).Single();
        That(radar.RadarParameters.maxRange == 90000f && Field<float>(radar, "radarCone") == 180f, "its radar looks all around");
    }

    /// <param name="mod">The F-4E mod's DLL, if it is at hand.</param>
    private static void F4J(string mod)
    {
        const string Gun = "Chin Bay (Vulcan / F-4G Jammer)";
        Aircraft original = Plane(new string[0], Gun, "Fwd Sparrow Belly Recesses", "Heater Pylons"), ours = Plane(new string[0], Gun, "Fwd Sparrow Belly Recesses", "Heater Pylons");
        AircraftDefinition definition = Definition();
        var jay = new NavyPhantom();
        jay.Change(definition, ours);
        jay.Stock(ours, original);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        That(sets.Length == 2 && sets[0].weaponOptions.Count == 2 && sets[0].weaponOptions[1].jsonKey == "Fwd Sparrow Belly Recesses weapon", "no cannon, and the Sparrows are on the first station");
        if (mod == null)
        {
            Console.WriteLine("left  the F-4E mod's own code, because its DLL wasn't given");
            return;
        }
        Assembly.LoadFrom(mod);
        var harmony = new Harmony("check jay");
        jay.Patch(harmony);
        That(harmony.GetPatchedMethods().Count() == 2, "the F-4E's mod has the two methods that it patches");

        // The mod must not see the first station while it looks for its cannon, and the aircraft must have it back afterwards.
        ((Unit)ours).definition = definition;
        definition.jsonKey = "MY_F4J";
        object flight = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(AccessTools.TypeByName("F4PhantomMod.F4PhantomFlightBehaviour"));
        AccessTools.Field(flight.GetType(), "aircraft").SetValue(flight, ours);
        object[] seen = { flight, null };
        AccessTools.Method(typeof(NavyPhantom), "BeforeBrokenMounts").Invoke(null, seen);
        That(ours.weaponManager.hardpointSets.Length == 3 && ours.weaponManager.hardpointSets[0] == null, "the mod finds nothing where it looks for its cannon");
        AccessTools.Method(typeof(NavyPhantom), "AfterBrokenMounts").Invoke(null, new[] { flight, seen[1] });
        That(ReferenceEquals(ours.weaponManager.hardpointSets, sets), "and the aircraft has its stations back");
        AccessTools.Field(typeof(WeaponManager), "aircraft").SetValue(ours.weaponManager, ours);
        That(!(bool)AccessTools.Method(typeof(NavyPhantom), "BeforeLateWeapons").Invoke(null, new object[] { ours.weaponManager }), "the mod's list by number stays off it");
    }
}
