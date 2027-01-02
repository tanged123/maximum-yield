// Runs the plugin on the game's real hangar code outside the game. run.sh stubs Unity's native calls first.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using NuclearOption.SavedMission;
using Plugin = AirfieldLimits.Plugin;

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

    private static AircraftDefinition late;

    /// <summary>Many mods do this: they put their aircraft back into the list each time it is asked for.</summary>
    private static void AddAgain(Hangar __instance)
    {
        var list = (AircraftDefinition[])Roster.GetValue(__instance);
        if (late != null && !list.Contains(late)) Roster.SetValue(__instance, list.Concat(new[] { late }).ToArray());
    }

    private static readonly FieldInfo Roster = AccessTools.Field(typeof(Hangar), "availableAircraft");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        AircraftDefinition c31 = Plane("C31F_Transport", 102f, 1200f), fighter = Plane("F15EX_MTD", 13f, 1200f),
            c75 = Plane("CargoJet1", 75f, 900f), fs12 = Plane("Fighter1", 11f, 1200f);
        Hangar medium = Hangar(Base(null, 1199f, 20f), c31, fighter, fs12), large = Hangar(Base(null, 2416f, 60f), c31, c75),
            loose = Hangar(null, c31);
        That(Offers(medium, c31), "without the plugin, a small airport offers the C-31F");

        var harmony = new Harmony("check");
        foreach (string method in new[] { "GetAvailableAircraft", "CanSpawnAircraft" })
            harmony.Patch(AccessTools.Method(typeof(Hangar), method), new HarmonyMethod(typeof(Check), nameof(AddAgain)));
        Plugin.Install(harmony);

        That(!Offers(medium, c31), "a small airport no longer offers it");
        That(Offers(medium, fighter) && Offers(medium, fs12), "the fighters stay");
        That(Offers(large, c31) && Offers(large, c75), "a large airbase still offers it");
        That(Offers(loose, c31), "a hangar without an airbase is left alone");
        That(((AircraftDefinition[])Roster.GetValue(medium)).Contains(c31), "the hangar's own list is not changed");
        That(ReferenceEquals(medium.GetAvailableAircraft(), medium.GetAvailableAircraft()), "asking again makes no new list");
        That(ReferenceEquals(large.GetAvailableAircraft(), Roster.GetValue(large)), "nor does a hangar where everything fits");

        late = Plane("B1B_Lancer", 42f, 1200f);
        That(!Offers(medium, late), "an aircraft its mod adds back on every question stays out too");
        That(Offers(large, late), "and is offered where it fits");
        late = null;

        SetRunway(medium.parentAirbase, 1000f, 20f);
        That(!Offers(medium, fighter), "a mission that shortens the runway is noticed");
        medium.parentAirbase.runways = null;
        That(!Offers(medium, fighter) && Offers(medium, fs12), "an airbase without runways does no harm");
        SetRunway(medium.parentAirbase, 1199f, 20f);

        medium.attachedUnit.disabled = true;
        That(medium.GetAvailableAircraft().Length == 0, "a destroyed hangar offers nothing");
        medium.attachedUnit.disabled = false;

        Plugin.Configure(new Plugin.Settings { AnyAirfield = Plugin.Parse(" C31F_Transport ,") });
        That(Offers(medium, c31), "an exempt aircraft flies from anywhere");
        Plugin.Configure(new Plugin.Settings { Airfields = false });
        That(Offers(medium, c31), "switched off, everything is as before");
        Plugin.Configure(new Plugin.Settings());
        That(!Offers(medium, c31), "and switched on again it is not");
        That(!medium.CanSpawnAircraft(null), "no aircraft does no harm");
        Helicopters(fs12);
        Guests(c75);
        SmallHangars(fs12);
        Ships(fighter, fs12);
    }

    /// <summary>Undertow lists its helicopter in aircraft shelters too, where the AI can't lift off.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Helicopters(AircraftDefinition fs12)
    {
        AircraftDefinition ibis = Plane("UtilityHelo1", 14f, 0f), angler = Plane("UT_Angler", 14f, 0f), osprey = Plane("Modded_Tiltrotor", 20f, 0f);
        Arm(angler, false, Pilot.PilotType.Helo);
        Arm(ibis, false, Pilot.PilotType.Helo);
        Arm(osprey, false, Pilot.PilotType.Tiltwing);
        Hangar shelter = Hangar(Base(null, 2416f, 60f), fs12, angler, osprey), pad = Hangar(Base(null, 2416f, 60f), ibis, angler),
            deck = Hangar(Base(Vessel("Destroyer1"), 0f, 0f), angler);
        That(!Offers(shelter, angler), "a shelter doesn't offer a modded helicopter");
        That(Offers(shelter, osprey), "but a modded tiltrotor");
        That(Offers(pad, angler) && Offers(pad, ibis), "a helipad offers helicopters");
        That(Offers(deck, angler), "so does a ship");

        // The Sparrowhawk is a tiltrotor with the pilot of a plane. Its mod offers it wherever the VT-7 is.
        AircraftDefinition hawk = Plane("BS_RH68Sparrowhawk", 18f, 100f);
        hawk.aircraftParameters.verticalLanding = true;
        Arm(hawk, false);
        Hangar other = Hangar(Base(null, 2416f, 60f), fs12, hawk), frigate = Hangar(Base(Vessel("Frigate1"), 0f, 0f), ibis),
            carrier = Hangar(Base(Vessel("AssaultCarrier1"), 0f, 0f), hawk);
        Register(hawk);
        That(!Offers(other, hawk), "no hangar offers the Sparrowhawk");
        That(Offers(pad, hawk), "but every helipad");
        That(Offers(carrier, hawk) && !Offers(frigate, hawk), "ships stay as they are");
        Encyclopedia.Lookup.Remove(hawk.jsonKey);
        Plugin.Configure(new Plugin.Settings { AnyAirfield = Plugin.Parse("UT_Angler") });
        That(Offers(shelter, angler), "an exempt helicopter flies from anywhere");
        Plugin.Configure(new Plugin.Settings());
    }

    /// <summary>The B-52J's mod lists it for the medium hangar only.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Guests(AircraftDefinition c75)
    {
        AircraftDefinition b52 = Plane("B52J", 56f, 2200f);
        Hangar medium = Hangar(Base(null, 2416f, 60f), b52), large = Hangar(Base(null, 2416f, 60f), c75),
            strip = Hangar(Base(null, 1883f, 30f), c75);
        That(!Offers(large, b52), "without its mod, no hangar offers the B-52J");
        Register(b52);
        That(!Offers(medium, b52), "the medium hangar doesn't take it");
        That(Offers(large, b52), "the large one does");
        That(!Offers(strip, b52), "but not at a runway that is too short");
        large.GetAvailableAircraft();
        That(((AircraftDefinition[])Roster.GetValue(large)).Count(plane => plane == b52) == 1, "it is added once");
        Encyclopedia.Lookup.Remove("B52J");
    }

    private static void Register(AircraftDefinition plane)
    {
        if (Encyclopedia.Lookup == null)
            AccessTools.Field(typeof(Encyclopedia), "Lookup").SetValue(null, new System.Collections.Generic.Dictionary<string, UnitDefinition>());
        Encyclopedia.Lookup[plane.jsonKey] = plane;
    }

    /// <summary>The KR-37 lands vertically and is longer than an aircraft shelter.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SmallHangars(AircraftDefinition fs12)
    {
        AircraftDefinition jumper = Plane("BS_KR37Rosomakha", 19f, 180f);
        jumper.length = 26.7f;
        jumper.aircraftParameters.verticalLanding = true;
        Hangar shelter = Hangar(Base(null, 2416f, 60f), fs12, jumper), medium = Hangar(Base(null, 2416f, 60f), fs12, jumper),
            deck = Hangar(Base(Vessel("FleetCarrier1"), 211f, 20f), jumper);
        Name(shelter, "shelter1");
        Name(medium, "hangar_med");
        That(!Offers(shelter, jumper) && Offers(shelter, fs12), "a shelter doesn't offer an aircraft that is longer than it");
        AircraftDefinition ibis = Plane("UtilityHelo1", 14f, 0f);
        Hangar opened = Hangar(Base(null, 0f, 0f), ibis, jumper);
        Name(opened, "shelter1");
        That(Offers(opened, jumper), "one that puts its aircraft on a pad does");
        That(Offers(medium, jumper) && Offers(deck, jumper), "a medium hangar and a carrier do");
        Plugin.Configure(new Plugin.Settings { AnyAirfield = Plugin.Parse("BS_KR37Rosomakha") });
        That(Offers(shelter, jumper), "an exempt one spawns anywhere");
        Plugin.Configure(new Plugin.Settings());
    }

    private static void Name(Hangar hangar, string building)
    {
        hangar.attachedUnit.definition = New<BuildingDefinition>();
        hangar.attachedUnit.definition.jsonKey = building;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Ships(AircraftDefinition f15, AircraftDefinition fs12)
    {
        AircraftDefinition rafale = Plane("RafaleM_AC8", 11f, 1200f), f16 = Plane("Aryx_F16M_KingViper", 11f, 350f);
        Arm(f15, false);
        Arm(rafale, true);
        Arm(f16, true);
        Hangar deck = Hangar(Base(Vessel("FleetCarrier1"), 211f, 20f), f15, rafale, f16, fs12),
            flying = Hangar(Base(Vessel(FlyingCarrier), 211f, 20f), f15);
        That(Offers(deck, rafale) && Offers(deck, fs12), "a carrier offers a jet with a tail hook and the game's own");
        That(!Offers(deck, f15) && !Offers(deck, f16), "but no F-15, and no F-16 with a hook");
        That(Offers(flying, f15), "the flying carrier offers anything");

        Plugin.Configure(new Plugin.Settings { FreeMissions = Plugin.Parse("Modpack Test Range") });
        Mission("Modpack Test Range");
        That(Offers(deck, f15) && Offers(deck, f16), "so does every ship in the test range");
        Mission("Modpack Test Range Kaizen");
        That(Offers(deck, f15), "and in the test range on another map");
        Mission("Escalation");
        That(!Offers(deck, f15), "but not in the next mission");

        Plugin.Configure(new Plugin.Settings { OnShips = Plugin.Parse("F15EX_MTD"), OffShips = Plugin.Parse("RafaleM_AC8") });
        That(Offers(deck, f15) && !Offers(deck, rafale), "the settings can add and remove aircraft");
        Plugin.Configure(new Plugin.Settings { Carriers = false });
        That(Offers(deck, f15) && Offers(deck, f16), "switched off, ships are as before");
        Plugin.Configure(new Plugin.Settings());
    }

    private const string FlyingCarrier = "P1112_Aigaion";

    private static void Mission(string name)
    {
        var mission = New<Mission>();
        mission.Name = name;
        AccessTools.Property(typeof(MissionManager), "CurrentMission").SetValue(null, mission);
    }

    private static Ship Vessel(string key)
    {
        var ship = New<Ship>();
        ship.definition = New<ShipDefinition>();
        ship.definition.jsonKey = key;
        return ship;
    }

    private static readonly System.Collections.Generic.Dictionary<object, Aircraft> Bodies =
        new System.Collections.Generic.Dictionary<object, Aircraft>();

    /// <summary>Gives an aircraft one weapon station, which holds a tail hook or a missile.</summary>
    private static void Arm(AircraftDefinition plane, bool hook, Pilot.PilotType type = Pilot.PilotType.Plane)
    {
        // The stubbed engine asks this for components.
        AccessTools.Field(typeof(UnityEngine.GameObject), "Fake").SetValue(null,
            (Func<object, Type, object>)((owner, asked) => asked == typeof(Aircraft) && Bodies.TryGetValue(owner, out var found) ? found : null));
        var weapon = New<WeaponMount>();
        weapon.tailHook = hook;
        var body = New<Aircraft>();
        body.weaponManager = New<WeaponManager>();
        body.weaponManager.hardpointSets = new[] { new HardpointSet { weaponOptions = { null, weapon } } };
        body.pilots = new[] { New<Pilot>() };
        body.pilots[0].pilotType = type;
        plane.unitPrefab = New<UnityEngine.GameObject>();
        Bodies[plane.unitPrefab] = body;
    }

    /// <summary>The hangar page and the take-off must agree.</summary>
    private static bool Offers(Hangar hangar, AircraftDefinition plane)
    {
        bool listed = hangar.GetAvailableAircraft().Contains(plane), spawns = hangar.CanSpawnAircraft(plane);
        That(listed == spawns, "      the list and the take-off agree");
        return listed && spawns;
    }

    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static AircraftDefinition Plane(string key, float span, float takeoff)
    {
        var plane = New<AircraftDefinition>();
        plane.jsonKey = plane.unitName = key;
        plane.width = span;
        plane.aircraftParameters = New<AircraftParameters>();
        plane.aircraftParameters.takeoffDistance = takeoff;
        return plane;
    }

    private static Airbase Base(Unit ship, float length, float width)
    {
        var airbase = New<Airbase>();
        AccessTools.Field(typeof(Airbase), "attachedUnit").SetValue(airbase, ship);
        SetRunway(airbase, length, width);
        return airbase;
    }

    private static void SetRunway(Airbase airbase, float length, float width)
    {
        var runway = New<Airbase.Runway>();
        runway.Takeoff = true;
        AccessTools.Property(typeof(Airbase.Runway), "Length").SetValue(runway, length);
        AccessTools.Field(typeof(Airbase.Runway), "width").SetValue(runway, width);
        airbase.runways = new[] { runway };
    }

    private static Hangar Hangar(Airbase airbase, params AircraftDefinition[] roster)
    {
        var hangar = New<Hangar>();
        hangar.parentAirbase = airbase;
        hangar.attachedUnit = New<Building>();
        AccessTools.Field(typeof(Hangar), "available").SetValue(hangar, true);
        Roster.SetValue(hangar, roster);
        return hangar;
    }
}
