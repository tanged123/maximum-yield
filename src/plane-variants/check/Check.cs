// Builds the variants' changes on stand-ins of their originals, with the game's own classes, outside the game.
// The stand-ins have the parts and components that the real aircraft have (read from their files); Unity itself is src/looks/check/Engine.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using PlaneVariants;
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
        var mount = Engine.New<WeaponMount>();
        mount.jsonKey = key;
        Encyclopedia.WeaponLookup[key] = mount;
        return mount;
    }

    private static int Main()
    {
        try
        {
            Encyclopedia.WeaponLookup = new Dictionary<string, WeaponMount>();
            Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
            Su39();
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
}
