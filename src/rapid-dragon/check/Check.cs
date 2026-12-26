// Runs the plugin outside the game: its hooks on the real game code and Eroge Weapon Pack, the shape of the boxes, how they fit the holds,
// and what they cost. run.sh stubs Unity's native calls first, so nothing here can show how a box looks or falls in the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;
using RapidDragon;
using UnityEngine;

internal static class Check
{
    private static int failures;

    private static int Main(string[] args)
    {
        Boxes();
        Holds();
        Costs();
        Targets();
        Pack(args[0]);
        if (args.Length > 1) CargoSight(args[1]);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    private static void Boxes()
    {
        foreach (int rows in new[] { 3 })
        {
            var crate = new Crate(3, rows);
            foreach (var part in new[] { ("box", crate.Box()), ("straps", crate.Straps()), ("yoke", Crate.Yoke()) })
            {
                Shape shape = part.Item2;
                int wrong = 0;
                for (int i = 0; i < shape.Faces.Count; i += 3)
                {
                    Vector3 a = shape.Points[shape.Faces[i]], face = Vector3.Cross(shape.Points[shape.Faces[i + 1]] - a, shape.Points[shape.Faces[i + 2]] - a);
                    if (!(Vector3.Dot(face, shape.Normals[shape.Faces[i]]) > 0f)) wrong++;
                }
                // A closed block's faces, taken from any point, enclose a positive volume when they look outwards.
                double volume = 0;
                for (int i = 0; i < shape.Faces.Count; i += 3) volume += Vector3.Dot(shape.Points[shape.Faces[i]], Vector3.Cross(shape.Points[shape.Faces[i + 1]], shape.Points[shape.Faces[i + 2]])) / 6.0;
                That(wrong == 0 && volume > 0 && shape.Points.All(p => !float.IsNaN(p.x + p.y + p.z)), $"{crate.Missiles} missiles, {part.Item1}: {shape.Faces.Count / 3} faces look outwards");
            }
            Vector3[] points = crate.Box().Points.ToArray();
            That(points.Min(p => p.z) >= Crate.Rear - .001f && points.Max(p => p.z) <= Crate.Front + .001f, "it is as long as the bays reckon with");
            That(points.Min(p => p.y) >= -crate.Height * .5f - .001f, "nothing sticks out below the platform");

            // The folded JASSM: .31 m to each side, .26 below and .55 above the middle of its body, where the tail fin ends.
            Vector3[] seats = Enumerable.Range(0, crate.Missiles).Select(crate.Seat).ToArray();
            That(seats.Distinct().Count() == crate.Missiles, crate.Missiles + " seats");
            That(seats.All(s => Mathf.Abs(s.x) + .31f < crate.Width * .5f - .04f), "missiles clear the side walls");
            That(seats.Min(s => s.y) - .26f > -crate.Height * .5f + .1f && seats.Max(s => s.y) + .55f < crate.Height * .5f, "missiles clear the platform and the lid");
            That(seats.All(a => seats.All(b => a == b || Mathf.Abs(a.x - b.x) > .62f || Mathf.Abs(a.y - b.y) > .51f)), "missiles clear each other");
        }
    }

    private static T Make<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    /// <summary>Loads pallets with the game's own packer, as its cargo screen does. Sizes and weight limits were read from the game's and the mods' files.</summary>
    private static void Holds()
    {
        var crate = new Crate(3, 3);
        Vector3 box = new Vector3(crate.Width + .22f, crate.Height, Crate.Front - Crate.Rear + .06f), loong = new Vector3(3.04f, 2.38f, 4.43f);
        const float mass = 9f * 1021f + 900f;
        foreach (var hold in new[]
        {
            ("C-75", new Vector3(7f, 4.5f, 20.5f), 130000f, 8, 8), ("MC-260", new Vector3(4.8f, 3.4f, 14.5f), 60000f, 3, 3), ("Courier", new Vector3(6.1f, 4.1f, 31.98f), 200000f, 12, 14),
            ("C-31F", new Vector3(8.4f, 5f, 36f), 345000f, 14, 16), ("C-31F, lower deck", new Vector3(5f, 2.4f, 9f), 145000f, 1, 2)
        })
        {
            int boxes = Fill(hold.Item2, box), pallets = Fill(hold.Item2, loong);
            That(boxes == hold.Item4 && boxes * mass <= hold.Item3, $"{hold.Item1}: {boxes} boxes, {boxes * mass / 1000f:0} of {hold.Item3 / 1000f:0} t");
            That(pallets == hold.Item5, $"{hold.Item1}: {pallets} Rapid Loong pallets");
        }
    }

    private static int Fill(Vector3 hold, Vector3 load)
    {
        if (load.y > hold.y) return 0;
        var floor = new RectPacker(hold.x, hold.z);
        int n = 0;
        while (n < 50 && floor.Insert(load.x, load.z).HasValue) n++;
        return n;
    }

    private static UnitDefinition Unit(string key, float value)
    {
        var unit = Make<UnitDefinition>();
        unit.jsonKey = key;
        unit.value = value;
        return unit;
    }

    private static void Set(object on, string field, object value) => AccessTools.Field(on.GetType(), field).SetValue(on, value);

    private static void Costs()
    {
        float price = 1.5f;
        UnitDefinition box = Unit(Load.All[0].PalletKey, 0f), truck = Unit("Truck", 9f);
        var pallet = new Pallet { Unit = box, Rack = Make<WeaponMount>(), Missiles = 9, Price = () => 9 * price };
        pallet.Rack.info = Make<WeaponInfo>();
        ((System.Collections.IDictionary)AccessTools.Field(typeof(Pallets), "ByKey").GetValue(null)).Add(box.jsonKey, pallet);
        Pallets.SetPrices();
        That(Mathf.Abs(box.value - 13.5f) < .001f, "a box costs what its nine missiles cost");
        price = 2f;
        Pallets.SetPrices();
        That(box.value == 18f && pallet.Rack.info.costPerRound == 18f, "a new price of the missile reaches the box");
        That(Pallets.TryGet(box, out _) && !Pallets.TryGet(truck, out _) && !Pallets.TryGet(Unit(box.jsonKey, 1f), out _) && !Pallets.TryGet((UnitDefinition)null, out _), "only our own cargo counts as a pallet");

        // A plane with two boxes and a truck aboard. The game's own sum gives each the price on the rack.
        var info = Make<WeaponInfo>();
        info.costPerRound = .5f;
        info.cargo = true;
        var hold = Make<UnitCargo>();
        hold.ammo = 3;
        Set(hold, "carriedUnits", new[] { box, truck, box }.Select(unit => { var carried = Make<CarriedUnit>(); Set(carried, "definition", unit); return carried; }).ToList());
        var station = Make<WeaponStation>();
        station.Cargo = true;
        station.WeaponInfo = info;
        station.Weapons = new List<Weapon> { hold };
        station.Ammo = 3;
        var plane = Make<Aircraft>();
        plane.weaponStations = new List<WeaponStation> { station };
        var manager = Make<WeaponManager>();
        manager.hardpointSets = new HardpointSet[0];
        Set(manager, "aircraft", plane);
        RapidDragon.Costs.Patch(new Harmony("check.costs"));
        That(Mathf.Abs(manager.GetCurrentValue(true) - 36.5f) < .001f, "two boxes and a truck: " + manager.GetCurrentValue(true) + "M");
        That(manager.GetCurrentValue(false) == 0f, "without cargo they don't count");
        var units = (List<CarriedUnit>)AccessTools.Field(typeof(UnitCargo), "carriedUnits").GetValue(hold);
        units.RemoveAt(0);
        station.Ammo = 2;
        That(Mathf.Abs(manager.GetCurrentValue(true) - 18.5f) < .001f, "a box that was dropped is not refunded");

        float each = .5f, truckEach = .5f;
        RapidDragon.Costs.BeforeVet(ref each, box.jsonKey);
        RapidDragon.Costs.BeforeVet(ref truckEach, "Truck");
        That(each == 18f && truckEach == .5f, "the server charges the same");

        var list = new List<UnitDefinition> { box, truck };
        AccessTools.Field(typeof(Carriers), "plane").SetValue(null, Plane("QuadVTOL1"));
        Carriers.AfterFits(list);
        That(list.SequenceEqual(new[] { truck }), "a tiltrotor is not offered boxes");
        list = new List<UnitDefinition> { box, truck };
        AccessTools.Field(typeof(Carriers), "plane").SetValue(null, Plane("C31F_Transport"));
        Carriers.AfterFits(list);
        That(list.Count == 2, "the C-31F is");
        Carriers.AfterSupplies(list);
        That(list.SequenceEqual(new[] { truck }), "the mission editor can't stock boxes");
    }

    private static AircraftDefinition Plane(string key)
    {
        var plane = Make<AircraftDefinition>();
        plane.jsonKey = key;
        return plane;
    }

    private static void Targets()
    {
        var list = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
        That(Drop.From(list, 9).Take(9).SequenceEqual(new[] { 9, 10, 11, 0, 1, 2, 3, 4, 5 }), "with 12 targets the second box starts with the tenth");
        That(Drop.From(list, 0).SequenceEqual(list) && Drop.From(new List<int> { 7 }, 9).SequenceEqual(new[] { 7 }) && Drop.From(new List<int>(), 9).Count == 0, "one target, or none");
    }

    /// <summary>The sight of the installed Cargo CCIP / CCRP Reticle is found and switched off for pallets.</summary>
    private static void CargoSight(string file)
    {
        Type sight = Assembly.LoadFrom(file).GetType("CargoReticleMod.CargoReticle");
        That(sight != null, "the cargo sight is found");
        Sight.Patch(new Harmony("check.sight"), sight);
        That(Harmony.GetPatchInfo(AccessTools.Method(sight, "Tick"))?.Prefixes.Count == 1, "and asks first what is next in the hold");
    }

    /// <summary>The names that the pack's own code looks for on a pallet. A new version that wants others would drop our boxes wrongly.</summary>
    private static void Pack(string file)
    {
        Assembly.LoadFrom(file);
        That(DropSystem.Find() == null, "Eroge Weapon Pack has all parts of the drop: " + (DropSystem.Find() ?? "none missing"));
        Hooks.Patch(new Harmony("check.pack"));
        That(Harmony.GetPatchInfo(DropSystem.Registered)?.Postfixes.Count == 1 && Harmony.GetPatchInfo(DropSystem.Named)?.Postfixes.Count == 1, "its two steps are followed");
        foreach (var hook in new[] { (typeof(CarriedUnit), "Initialize", 1), (typeof(CarriedUnit), "Deploy", 2), (typeof(WeaponManager), "Fire", 1), (typeof(WeaponManager), "GetCurrentValue", 1), (typeof(WeaponChecker), "GetLoadoutFullValue", 1),
            (typeof(WeaponChecker), "VetCargo", 1), (typeof(CargoManagerUI), "FilterList", 1), (typeof(CargoManagerUI), "GetUnitsThatFit", 1), (typeof(Encyclopedia), "SortByValue", 1) })
        {
            Patches found = Harmony.GetPatchInfo(AccessTools.Method(hook.Item1, hook.Item2));
            That(found != null && found.Prefixes.Concat(found.Postfixes).Count(patch => patch.owner == "check.pack") == hook.Item3, $"{hook.Item1.Name}.{hook.Item2} is hooked");
        }
        That(Harmony.GetPatchInfo(DropSystem.Synced)?.Postfixes.Count == 1, "the server learns another player's targets");

        using (ModuleDefinition pack = ModuleDefinition.ReadModule(file))
        {
            Func<string, string, HashSet<string>> words = (type, method) => new HashSet<string>(pack.GetType("ErogeWeaponPack.Wt42." + type).Methods.Where(m => m.Name == method && m.HasBody)
                .SelectMany(m => m.Body.Instructions).Where(i => i.OpCode == OpCodes.Ldstr).Select(i => (string)i.Operand));
            That(words("LoongRound", "Fire").Contains("Cassette") && words("LoongRound", "get_Capacity").Contains("Cassette/Cells"), "a round is still a Cassette with Cells");
            That(pack.GetType("ErogeWeaponPack.Wt42.RapidLoong").Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Any(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == DropSystem.RackStart), "its racks are still called " + DropSystem.RackStart);
            That(pack.GetType("ErogeWeaponPack.Wt42.LoongDrop").Methods.Single(m => m.Name == "Begin").Parameters.Select(p => p.Name).SequenceEqual(new[] { "owner", "plan", "firstSlot", "prefab", "canopy", "length", "delay", "point", "label" }), "the drop takes the same things in the same order");
            That(words("LoongDrop", "Begin").SetEquals(new[] { "Cells", "Bridle" }), "the drop still looks for Cells and Bridle");
            That(words("LoongDrop", "Deploy").Contains("Yoke"), "and for the Yoke");
        }
    }
}
