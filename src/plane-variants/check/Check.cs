// Builds the variants' changes on stand-ins of their originals, with the game's own classes, outside the game.
// The stand-ins have the parts and components that the real aircraft have (read from their files); Unity itself is src/looks/check/Engine.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using PlaneVariants;
using PlaneVariants.Ac48;
using PlaneVariants.F35b;
using PlaneVariants.F4j;
using PlaneVariants.Mig29k;
using PlaneVariants.P220m;
using PlaneVariants.B1r;
using PlaneVariants.Su34mp;
using PlaneVariants.Su39;
using PlaneVariants.Su57m;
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
            F4J(arguments.ElementAtOrDefault(0));
            Su34MP();
            AC48();
            F35B(arguments.ElementAtOrDefault(2));
            string macmillan = arguments.ElementAtOrDefault(1);
            Su57M(macmillan);
            B1R(macmillan);
            J20S(arguments.ElementAtOrDefault(3), arguments.ElementAtOrDefault(4));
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
        That(harmony.GetPatchedMethods().Count() == 6, "the game has the six methods that it patches");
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

    /// <summary>The game's side gun, as far as it is used: shapes, turret, three firing cones and the gun.</summary>
    private static GameObject SideGunOfTheGame()
    {
        Node root = Node("turret_76mm_SideMount"), foot = Node("angleOffset", root), turret = Node("turret", foot), gun = Node("gun", turret), barrel = Node("barrel", gun);
        foreach (Node shape in new[] { foot, turret, gun, barrel, Node("ammoRack", root) }) { Engine.Add<MeshFilter>(shape); Engine.Add<MeshRenderer>(shape); }
        foreach (string effect in new[] { "sparks", "muzzle", "muzzleSmoke" }) Node(effect, barrel);
        Node("muzzleFlash", gun);
        Engine.Add<ColorableMount>(root);
        Func<string, bool, FiringCone> lookout = (name, exclusion) =>
        {
            var cone = new FiringCone();
            AccessTools.Field(typeof(FiringCone), "transform").SetValue(cone, Engine.Add<Transform>(Node(name, foot)));
            AccessTools.Field(typeof(FiringCone), "exclusion").SetValue(cone, exclusion);
            return cone;
        };
        Turret aims = Engine.Add<Turret>(turret);
        AccessTools.Field(typeof(Turret), "firingCones").SetValue(aims, new[] { lookout("firingCone", false), lookout("firingConeExclusion1", true), lookout("firingConeExclusion2", true) });
        FieldInfo flashes = AccessTools.Field(typeof(Gun), "muzzleParticles");
        flashes.SetValue(Engine.Add<Gun>(gun), Array.CreateInstance(flashes.FieldType.GetElementType(), 0));
        return root.Object;
    }

    private static void AC48()
    {
        string[] parts = { "cockpit_F", "nose", "fuselage" }, stations = { "Cargo Bay", "Door guns", "Inner Wing Pylons", "Outer Wing Pylons" };
        Aircraft original = Plane(parts, stations), ours = Plane(parts, stations);
        AircraftDefinition definition = Definition();
        Func<Loadout> full = () => new Loadout(ours.weaponManager.hardpointSets.Select(set => new Loadout.Mount(set.weaponOptions[1])).ToList());
        definition.aircraftParameters.DefaultPlayerLoadout = full();
        definition.aircraftParameters.StandardLoadouts = new[] { new StandardLoadout { Name = "Supplies", loadout = full() } };
        ((Unit)ours).definition = definition;
        Transform door = Engine.Add<Transform>(Node("door_L", Engine.Of(ours)));
        Linkage linkage = Engine.Add<Linkage>(Engine.Of(ours));
        linkage.Doors(door);
        Engine.Of(ours).Parent = Node("shelf");
        WeaponMount donor = Mount("76mmSideMount");
        donor.info = Engine.New<WeaponInfo>();
        donor.prefab = SideGunOfTheGame();
        Engine.Copies = _ => SideGunOfTheGame();
        var gunship = new Gunship();
        gunship.Change(definition, ours);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        That(string.Join(", ", sets.Select(set => set.name)) == "Inner Wing Pylons, Outer Wing Pylons, Front Gun, Middle Gun, Rear Gun", "three guns in place of the hold and the door guns");
        That(sets.Skip(2).All(set => set.hardpoints.Count == 1 && set.hardpoints[0].transform.position.x < -0.7f), "all three in the left side");
        That(door.localPosition.z < -1f && linkage.Doors() == null, "the left door stands open, and the UC-48 no longer shuts it");

        var book = Engine.New<Encyclopedia>();
        book.IndexLookup = new List<INetworkDefinition>();
        book.weaponMounts = new List<WeaponMount>();
        AccessTools.Property(typeof(Roster), "Book").SetValue(null, book);
        gunship.Stock(ours, original);
        gunship.Stock(ours, original);
        That(book.weaponMounts.Count == 3 && book.IndexLookup.Count == 3 && sets.Skip(2).All(set => set.weaponOptions.Count == 2), "each gun is in the game's list and on its station once");
        foreach (Loadout loadout in new[] { definition.aircraftParameters.DefaultPlayerLoadout, definition.aircraftParameters.StandardLoadouts[0].loadout })
            That(Keys(loadout) == "Inner Wing Pylons weapon, Outer Wing Pylons weapon, MY_AC48_30mm, MY_AC48_40mm, MY_AC48_105mm", "a ready-made loadout has all three guns");
        That(book.weaponMounts.Select(mount => mount.info).Distinct().Count() == 3, "each gun is a weapon of its own, or the game would fire them as one");
        foreach (WeaponMount mount in book.weaponMounts)
        {
            Gun gun = mount.prefab.GetComponentInChildren<Gun>(true);
            FiringCone[] cones = Field<FiringCone[]>(mount.prefab.GetComponentInChildren<Turret>(true), "firingCones");
            That(ReferenceEquals(gun.info, mount.info) && Field<int>(gun, "magazineCapacity") == mount.ammo && Field<MissileDefinition>(gun, "guidedProjectile") == null && cones.Length == 1
                && mount.prefab.GetComponentsInChildren<MeshFilter>(true).Length == (mount.jsonKey == "MY_AC48_105mm" ? 10 : 6), $"{mount.mountName}: its own shells, barrel and one firing cone");
        }
        foreach (Mesh piece in new[] { Tubes.Shape("tube", (0f, 1f), (2f, 1f)), Tubes.Body("ball", new[] { new Vector2(-1f, 0.1f), new Vector2(0f, 1f), new Vector2(1f, 0.1f) }), Tubes.Plate("cheek", 1f, 2f, new[] { new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(-0.5f, 1f) }) })
        {
            Vector3[] at = piece.vertices, facing = piece.normals;
            int[] faces = piece.triangles;
            That(Enumerable.Range(0, faces.Length / 3).All(i =>
            {
                Vector3 a = at[faces[i * 3]], b = at[faces[i * 3 + 1]], c = at[faces[i * 3 + 2]], n = facing[faces[i * 3]];
                Vector3 u = b - a, v = c - a;
                return (u.y * v.z - u.z * v.y) * n.x + (u.z * v.x - u.x * v.z) * n.y + (u.x * v.y - u.y * v.x) * n.z > 0f;
            }), $"a gun's {piece.name} is seen from outside on every side");
        }
    }

    /// <param name="mod">The F-35A mod's DLL, if it is at hand.</param>
    private static void F35B(string mod)
    {
        Aircraft ours = Plane(new[] { "fuselage", "tail", "wing1b_L", "wing1b_R" }, "Bays");
        Func<string, Node> part = name => Engine.Of(ours).Children.Single(node => node.Name == name);
        part("tail").Position = new Vector3(0f, -0.26f, -3.75f);
        part("fuselage").Position = new Vector3(0f, 0.04f, 3.34f);
        Node nozzle = Node("nozzle", part("tail")), push = Node("thrustTransform", nozzle), haze = Node("heat_haze", part("tail"));
        nozzle.Position = new Vector3(0f, 0.13f, -0.21f);
        AccessTools.Field(typeof(JetNozzle), "thrustTransform").SetValue(Engine.Add<JetNozzle>(nozzle), push.Transform);
        Engine.Add<Turbojet>(Engine.Of(ours));
        AccessTools.Field(typeof(FuelTank), "fuelCapacity").SetValue(Engine.Add<FuelTank>(part("fuselage")), 1000f);
        FieldInfo turning = AccessTools.Field(typeof(ControlsFilter), "flyByWire"), hover = AccessTools.Field(typeof(ControlsFilter), "autoHover");
        var filter = Engine.Add<ControlsFilter>(Engine.Of(ours));
        turning.SetValue(filter, Activator.CreateInstance(turning.FieldType, true));
        hover.SetValue(filter, Activator.CreateInstance(hover.FieldType, true));

        AircraftDefinition definition = Definition();
        bool refused = false;
        try { new JumpJet().Change(definition, ours); }
        catch (InvalidOperationException) { refused = true; }
        That(refused, "no F-35B without the Vortex to take the hover from");

        Aircraft vortex = Plane(new[] { "liftFan" });
        foreach (int i in new[] { 0, 1 }) Engine.Add<AudioSource>(Engine.Of(vortex).Children.Single(node => node.Name == "liftFan"));
        object holds = Activator.CreateInstance(hover.FieldType, true);
        AccessTools.Field(hover.FieldType, "Enabled").SetValue(holds, true);
        AccessTools.Field(hover.FieldType, "hoverBaseThrottle").SetValue(holds, 0.8f);
        hover.SetValue(Engine.Add<ControlsFilter>(Engine.Of(vortex)), holds);
        var theirs = Engine.New<AircraftDefinition>();
        theirs.unitPrefab = Engine.Of(vortex).Object;
        Encyclopedia.Lookup["SmallFighter1"] = theirs;
        new JumpJet().Change(definition, ours);

        object held = hover.GetValue(filter);
        That(!ReferenceEquals(held, holds) && Field<bool>(held, "Enabled") && Field<float>(held, "hoverBaseThrottle") == 0.8f, "it holds a hover as the Vortex does, with numbers of its own");
        That(definition.aircraftParameters.verticalLanding && Field<float>(ours.GetComponentsInChildren<FuelTank>(true).Single(), "fuelCapacity") == 700f, "lands on the spot, and has less fuel");

        // The game's own code turns the nozzle.
        var system = ours.GetComponentsInChildren<SwivelDuctSystem>(true).Single();
        That((push.Transform.position - new Vector3(0f, -0.13f, -3.96f)).magnitude < 0.001f && push.Transform.forward.z > 0.999f, "looking back, the thrust is where it was");
        Animate(system, "movingPanels", 1f);
        Animate(system, "thrustDoors", 1f);
        That(push.Transform.forward.y > 0.999f && haze.Transform.forward.y > 0.999f, "looking down, it pushes straight up");
        That(push.Transform.position.z < -4.5f && push.Transform.position.z > -5f, "from under the tail");
        Transform fan = Below(ours, "Lift fan thrust");
        That(fan.forward.y > 0.99f && fan.position.z > 2.8f, "the fan pushes up from behind the cockpit");
        foreach (string side in new[] { "L", "R" }) That(Below(ours, "Lift roll post " + side).forward.y > 0.999f, "roll post " + side + " pushes up");
        That(Below(ours, "Lift fan door").forward.y > 0.8f, "the fan's door opens upward");
        That(Below(ours, "Lift intake door L").TransformPoint(new Vector3(0.4f, 0f, 0f)).y > 1.25f && Below(ours, "Lift intake door R").TransformPoint(new Vector3(-0.4f, 0f, 0f)).y > 1.25f, "so do the two behind it");

        var inputs = new ControlInputs { yaw = 1f };
        Array bearings = Field<Array>(system, "bearings");
        object swing = bearings.GetValue(0);
        AccessTools.Method(swing.GetType(), "Animate").Invoke(swing, new object[] { 1f, inputs });
        That(push.Transform.forward.x < -0.2f && push.Transform.forward.y > 0.95f, "turning right pushes the tail left");

        if (mod == null)
        {
            Console.WriteLine("left  the F-35A mod's own code, because its DLL wasn't given");
            return;
        }
        var harmony = new Harmony("check jump jet");
        new JumpJet().Patch(harmony, Assembly.LoadFrom(mod));
        That(harmony.GetPatchedMethods().Count() == 2, "the F-35A's mod has the two methods that it patches");
    }

    private static void Animate(SwivelDuctSystem system, string what, float amount)
    {
        Array all = Field<Array>(system, what);
        foreach (object one in all) AccessTools.Method(one.GetType(), "Animate").Invoke(one, new object[] { amount });
    }

    private static Transform Below(Aircraft aircraft, string name) { return aircraft.GetComponentsInChildren<Transform>(true).Single(one => one.name == name); }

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

    private static void Su34MP()
    {
        string[] parts = { "fuselage_F" }, stations = { "Internal Cannon", "Forward Weapon Bay", "Rear Weapon Bay", "Side Weapon Bays", "Inner Wing Pylons", "Outer Wing Pylons", "Outer Wing Pylons II" };
        Aircraft original = Plane(parts, stations), ours = Plane(parts, stations);
        WeaponMount pod = Mount("JammingPod1");
        var power = Engine.Add<PowerSupply>(Engine.Of(ours));
        foreach (string field in new[] { "maxCharge", "maxPower", "chargePerRPM" }) AccessTools.Field(typeof(PowerSupply), field).SetValue(power, 10f);
        var jammer = Engine.Add<RadarJammer>(Engine.Of(ours));
        AccessTools.Field(typeof(RadarJammer), "jammingIntensity").SetValue(jammer, 10f);
        AircraftDefinition definition = Definition();
        var variant = new Jammer();
        variant.Change(definition, ours);
        variant.Stock(ours, original);
        variant.Stock(ours, original);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        That(sets.Length == 5 && !sets.Any(set => set.name.EndsWith("Weapon Bay")), "the Su-34MP has no bombs under its belly");
        That(string.Join(", ", sets.Where(set => set.weaponOptions.Count(one => one == pod) == 1).Select(set => set.name)) == "Outer Wing Pylons, Outer Wing Pylons II", "jamming pods only on the outer pylons, once each");
        That(!original.weaponManager.hardpointSets.Any(set => set.weaponOptions.Contains(pod)), "and none on the Su-34");
        That(Field<float>(jammer, "jammingIntensity") == 16f && Field<float>(power, "maxPower") == 20f, "a stronger jammer and twice the power");
    }

    /// <param name="mods">The folder with Macmillan's DLLs, if it is at hand.</param>
    /// <param name="mod">The J-20A's DLL, if it is at hand.</param>
    /// <param name="inner">A folder with the plugins that are packed inside it.</param>
    private static void J20S(string mod, string inner)
    {
        Aircraft ours = Plane(new[] { "fuselage" }, "main bay");
        AccessTools.Field(typeof(FuelTank), "fuelCapacity").SetValue(Engine.Add<FuelTank>(Engine.Of(ours)), 1000f);
        float[] before = ours.GetComponentsInChildren<AeroPart>(true).Select(part => part.mass).ToArray();
        AircraftDefinition definition = Definition();
        var twin = new PlaneVariants.J20s.TwinSeat();
        twin.Change(definition, ours);
        That(definition.aircraftParameters.rankRequired == 4 && Field<float>(ours.GetComponentsInChildren<FuelTank>(true).Single(), "fuelCapacity") == 920f, "the J-20S pays for its seat with fuel");
        That(before.SequenceEqual(ours.GetComponentsInChildren<AeroPart>(true).Select(part => part.mass)), "and no part's weight changes, which the J-20's mod would refuse");
        if (mod == null || inner == null)
        {
            Console.WriteLine("left  the J-20A mod's own code, because its DLLs weren't given");
            return;
        }
        Assembly[] parts = System.IO.Directory.GetFiles(inner, "Reasonix.J20.*.dll").Select(Assembly.LoadFrom).ToArray();
        int readers = twin.Patch(new Harmony("check twin seat"), Assembly.LoadFrom(mod), parts);
        That(parts.Length == 9 && readers == 40, readers + " methods of the J-20's mod take the J-20S for a J-20A");
    }

    private static void Su57M(string mods)
    {
        Aircraft ours = Plane(new[] { "fuselage_R" }, "Inner Wing Pylons");
        var engine = Engine.Add<Turbojet>(Node("engine_L", Engine.Of(ours)));
        AccessTools.Field(typeof(Turbojet), "maxThrust").SetValue(engine, 100000f);
        AircraftDefinition definition = Definition();
        definition.jsonKey = "MY_Su57M";
        definition.radarSize = 0.01f;
        ((Unit)ours).definition = definition;
        var felon = new StrongFelon();
        felon.Change(definition, ours);
        That(Math.Abs(Field<float>(engine, "maxThrust") - 118000f) < 1f, "the Su-57M's engines are 18% stronger");
        That(definition.aircraftParameters.rankRequired == 5 && Math.Abs(definition.radarSize - 0.003f) < 0.0001f, "the Su-57M is rank 5 and much harder to find than the Su-57");
        That(Math.Abs(Equipment.Only<Radar>(ours).RadarParameters.maxRange - 75000f) < 1f, "the Su-57M's radar reaches 75 km");
        Assembly mod = Macmillans(mods, "Su57.Felon.dll");
        if (mod == null) return;
        int readers = Macmillan.Adopt(new Harmony("check felon"), mod, felon);
        That(readers > 25, readers + " methods of the Su-57's mod take it for a Su-57");
        AccessTools.Field(typeof(StrongFelon), "felon").SetValue(null, felon);
        StrongFelon.PatchEngines(new Harmony("check felon engines"), mod);
        // His code, as the game would run it, on an engine that he doesn't know: twice, and ours must come on top only once.
        MethodInfo his = AccessTools.Method(mod.GetTypes().Single(type => type.Name == "Su57Engines"), "RamAirThrustPrefix");
        AccessTools.Field(typeof(Turbojet), "maxThrust").SetValue(engine, 100000f);
        his.Invoke(null, new object[] { engine });
        his.Invoke(null, new object[] { engine });
        That(Math.Abs(Field<float>(engine, "maxThrust") - 118000f) < 1f, "the thrust that he sets is raised once");
        object hook = mod.GetTypes().Single(type => type.Name == "Positions");
        MethodInfo ask = AccessTools.Method(typeof(Macmillan), "Original");
        That((string)ask.Invoke(null, new object[] { "MY_Su57M" }) == "Su57_Felon" && (string)ask.Invoke(null, new object[] { "EW1" }) == "EW1" && hook != null, "only the copy's key is translated");
    }

    private static void B1R(string mods)
    {
        string[] parts = { "fuselage_FF", "fuselage_F", "fuselage_R" }, stations = { "Forward Weapon Bay", "Intermediate Weapon Bay", "Combined Weapon Bays", "Aft Weapon Bay" };
        Aircraft original = Plane(parts, stations), ours = Plane(parts, stations);
        foreach (Hardpoint point in ours.weaponManager.hardpointSets.Select(set => set.hardpoints[0]))
        {
            point.transform = Engine.Add<Transform>(Node("HP_Bay", Engine.Of(ours)));
            point.bayDoors = new BayDoor[1];
            point.doorOpenDuration = 1.65f;
        }
        var engine = Engine.Add<Turbofan>(Node("engine", Engine.Of(ours)));
        engine.staticThrust = 1000f;
        FieldInfo burners = AccessTools.Field(typeof(JetNozzle), "afterburners");
        Array all = Array.CreateInstance(burners.FieldType.GetElementType(), 1);
        object burner = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(burners.FieldType.GetElementType());
        AccessTools.Field(burner.GetType(), "thrust").SetValue(burner, 1000f);
        all.SetValue(burner, 0);
        burners.SetValue(Engine.Add<JetNozzle>(Node("nozzle", Engine.Of(ours))), all);
        WeaponMount missile = Mount("EWP_AIM260A");
        var regional = new Regional();
        regional.Change(Definition(), ours);
        regional.Stock(ours, original);
        HardpointSet[] sets = ours.weaponManager.hardpointSets;
        That(sets.Length == 6 && sets.Skip(4).All(set => set.hardpoints.Count == 4 && set.weaponOptions.Contains(missile)), "the B-1R has eight missiles on two stations");
        That(sets.Skip(4).All(set => set.hardpoints.All(point => point.bayDoors.Length == 1 && point.doorOpenDuration == 1.65f)), "behind the doors of its bays");
        Func<int, string> without = i => string.Join(" ", sets[i].precludingHardpointSets);
        That(without(0) == "4" && without(1) == "5" && without(2) == "4 5" && without(3) == "" && without(4) == "0 2" && without(5) == "1 2", "and in place of what those take otherwise");
        InBays(sets[4].hardpoints, sets[0].hardpoints[0]);
        That(engine.staticThrust == 1350f && Field<float>(burner, "thrust") == 1350f, "stronger engines and afterburners");
        Assembly mod = Macmillans(mods, "B1B.Lancer.dll");
        if (mod == null) return;
        var harmony = new Harmony("check lancer");
        int readers = Macmillan.Adopt(harmony, mod, regional, "B1BWeaponBays.BeforeSpawnMount", "B1BWeaponBays.AfterGetAvailableWeapons");
        string[] left = harmony.GetPatchedMethods().Select(method => method.DeclaringType.Name + "." + method.Name).ToArray();
        That(readers > 20 && !left.Contains("B1BWeaponBays.BeforeSpawnMount") && left.Contains("B1BWeaponBays.AfterSpawnMount"), readers + " methods of the B-1B's mod take it for a B-1B, but not its bays");
    }

    /// <summary>What a missile's rail does in a bay, and on a station that isn't ours.</summary>
    private static void InBays(List<Hardpoint> ours, Hardpoint other)
    {
        MethodInfo after = AccessTools.Method(typeof(Regional), "AfterSpawnMount"), before = AccessTools.Method(typeof(Regional), "BeforeModify");
        Func<Hardpoint, string> launch = point =>
        {
            Node store = Node("missile");
            MountedMissile missile = Engine.Add<MountedMissile>(store);
            after.Invoke(null, new object[] { point, store.Object });
            return AccessTools.Field(typeof(MountedMissile), "railDirection").GetValue(missile) + " " + Field<float>(missile, "railLength") + " " + missile.priority;
        };
        That(string.Join(", ", ours.Select(launch)) == "Down 2.6 0, Down 2.6 0, Down 2.6 1, Down 2.6 1", "the missiles drop out, the lower ones first");
        string rail = launch(other);
        That(!rail.StartsWith("Down") || rail.EndsWith(" 0 0"), "other stations keep their rails");
        That(ours.All(point => !(bool)before.Invoke(null, new object[] { point })) && (bool)before.Invoke(null, new object[] { other }), "what is in the bays doesn't show on radar");
    }

    private static Assembly Macmillans(string folder, string file)
    {
        string path = folder == null ? null : System.IO.Directory.GetFiles(folder, file, System.IO.SearchOption.AllDirectories).FirstOrDefault();
        if (path == null) Console.WriteLine("left  " + file + ", because it wasn't given");
        return path == null ? null : Assembly.LoadFrom(path);
    }
}

/// <summary>Stands in for the UC-48's own, by its name.</summary>
internal sealed class Linkage : MonoBehaviour
{
    private Transform[] doors;
    public void Doors(Transform left) { doors = new[] { left, null }; }
    public Transform Doors() { return doors[0]; }
}
