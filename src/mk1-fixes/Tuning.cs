using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Blueprinter;
using HarmonyLib;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>The Mk.1's numbers. They are written into its prefabs each time the game has loaded its unit list.</summary>
internal static class Tuning
{
    internal const string RailgunMount = "pwmk1_RG_single", BurstMount = "pwmk1_BML", BombMount = "pwmk1_EUFB_single", MissileMount = "pwmk1_RAM45D";
    /// <summary>The game's own large and small jet fighters, by prefab. The first one with a turbine sound lends it.</summary>
    private static readonly string[] SoundDonors = { "Multirole1", "Fighter1", "SmallFighter1" };

    private const string BurstMissile = "pwmk1_BML_Submissile";

    /// <summary>Launch cells used at once in each of the four banks, and salvos carried.</summary>
    internal const int CellsPerBank = 8, Salvos = 4;

    /// <summary>In km/h, in level flight with afterburners at 12 km. Just above the sea it is about 1800.</summary>
    private const float TopSpeed = 2750f;

    /// <summary>Shots the railgun has. Each bursts like a small nuclear bomb.</summary>
    internal const int Shots = 6;

    /// <summary>One value of a component of the mod or the game. The author's value is in the comment beside it.</summary>
    internal readonly struct Number
    {
        internal readonly string Component, Field;
        internal readonly object Value;

        internal Number(string component, string field, object value) => (Component, Field, Value) = (component, field, value);
    }

    internal static readonly Number[] Aircraft =
    {
        // 440 kN for 17 to 25 t, and 660 with the afterburners of Jets. The author's push of 40 m/s2 on top had no top speed.
        new("PWMk1.PWTurbojet", "maxThrust", 220000f), // 1000000
        new("PWMk1.PWTurbojet", "maxSpeed", Jets.FullUpTo), // 10000; thrust fades out above it, and Jets lowers it near the sea
        new("PWMk1.PWTurbojet", "fuelConsumptionMin", 0.05f), // 0.0001 kg/s, which never ran out
        new("PWMk1.PWTurbojet", "fuelConsumptionMax", 0.3f), // 0.0005; 1200 kg last 33 minutes without the afterburners and 12 with them
        new("PWMk1.PWOmniThrustModule", "throttleForwardAcceleration", 0f), // 40
        new("PWMk1.PWOmniThrustModule", "aoaLiftAcceleration", 15f), // 40
        new("PWMk1.PWOmniThrustModule", "vtolEngageTime", Jets.DoorTime), // 0.4 s: the lift comes as the doors of the lift jets open
        // A start-up film over the HUD at every spawn. In 0.35.4 it also stops with an error half way.
        new("PWMk1.HUD.PWHmdBootAnimation", "playOnStart", false), // true
    };

    internal static readonly Number[] RailgunNumbers =
    {
        new("PWMk1.Weapons.RailgunWeapon", "autoCalibrationMaxAngle", 5f), // 15: the nose has to be near the target
        new("PWMk1.Weapons.RailgunWeapon", "beamRadius", 4f), // 100: a miss is a miss
        new("PWMk1.Weapons.RailgunWeapon", "projectileSpeed", 3000f), // 4000: 10 s to 30 km, time to turn away
        new("PWMk1.Weapons.RailgunWeapon", "maxRange", 30000f), // 80000
        new("PWMk1.Weapons.RailgunWeapon", "shotsPerGroup", 1), // 5
        new("PWMk1.Weapons.RailgunWeapon", "fireCooldown", 20f), // 10
        new("PWMk1.Weapons.RailgunWeapon", "directPierceDamage", 2500f), // 50000: enough for any aircraft, not for a whole ship
        new("PWMk1.Weapons.RailgunWeapon", "directBlastDamage", 100f), // 50000
        new("PWMk1.Weapons.RailgunWeapon", "trailPierceDamagePerSecond", 0f), // 1200: hurt everything along 80 km for 6 s, and cost frames
        new("PWMk1.Weapons.RailgunWeapon", "fullAmmo", Shots), // 30
        new("Weapon", "ammo", Shots), // 30
    };

    internal static readonly Number[] BurstNumbers =
    {
        new("PWMk1.Weapons.BMLWeapon", "roundsPerGroup", 4 * CellsPerBank), // 82
        new("PWMk1.Weapons.BMLWeapon", "groupSizes", new[] { CellsPerBank, CellsPerBank, CellsPerBank, CellsPerBank }), // 23, 23, 18, 18
        new("PWMk1.Weapons.BMLWeapon", "fullGroups", Salvos), // 30
        new("Weapon", "ammo", Salvos), // 30
    };

    internal static readonly Number[] BurstMissileNumbers =
    {
        new("OpticalSeeker", "triggerMissileWarning", true), // false: nobody was told that they were coming
        new("OpticalSeeker", "maxTargetSpeed", 380f), // 600 m/s: they aim short of anything faster
        new("Missile", "blastYield", 40f), // 500 kg, the size of a large bomb, in each of 82
        new("Missile", "pierceDamage", 600f), // 1500
    };

    internal static readonly Number[] BombNumbers =
    {
        // The game's own shock wave is on the same object, so each blast hit twice.
        new("PWMk1.VFX.EUFBWarheadController", "applyDamage", false), // true
        new("PWMk1.VFX.EUFBWarheadController", "applyPhysicsForce", false), // true
    };

    internal static readonly string[] OwnDisplays =
    {
        "PWMk1.HUD.PWThrottleHud", "PWMk1.HUD.PWMk1WarningHud", "PWMk1.HUD.PWVtolStatusHud", "PWMk1.HUD.PWTargetCamHud",
        "PWMk1.HUD.PWHudRwr", "PWMk1.HUD.MissileIndicator"
    };

    private static readonly Dictionary<string, Type> Types = new();
    private static bool packsLoaded, reported;

    /// <summary>Looks up everything named above. Returns what this version of the mod or the game doesn't have, or null.</summary>
    internal static string Find(Assembly mod)
    {
        Types.Clear();
        IEnumerable<Number> numbers = Aircraft.Concat(RailgunNumbers).Concat(BurstNumbers).Concat(BurstMissileNumbers).Concat(BombNumbers);
        foreach (string name in numbers.Select(number => number.Component).Concat(OwnDisplays).Distinct())
        {
            Type type = mod.GetType(name) ?? typeof(Aircraft).Assembly.GetType(name);
            if (type == null) return "no " + name;
            Types[name] = type;
        }
        foreach (Number number in numbers)
        {
            FieldInfo field = AccessTools.Field(Types[number.Component], number.Field);
            if (field == null || field.FieldType != number.Value.GetType()) return $"no {number.Component}.{number.Field}";
        }
        return AccessTools.Field(Types["PWMk1.PWTurbojet"], "turbineAudio")?.FieldType == typeof(AudioSource) ? null : "no PWMk1.PWTurbojet.turbineAudio";
    }

    /// <summary>
    /// Blueprinter adds the aircraft and its weapons some time after the game has loaded its own list, without loading the list
    /// again. So the numbers are set once all its packs are in, and again whenever the game loads its list after that.
    /// </summary>
    internal static void Install(Harmony harmony) =>
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Tuning), nameof(ListLoaded)));

    internal static void WaitForPacks()
    {
        Api.StateChanged += BlueprinterChanged;
        BlueprinterChanged(Api.CurrentState);
    }

    private static void BlueprinterChanged(Api.State state)
    {
        if (state != Api.State.Ready && state != Api.State.Failed) return;
        Api.StateChanged -= BlueprinterChanged;
        PacksLoaded(Encyclopedia.i);
    }

    internal static void PacksLoaded(Encyclopedia book)
    {
        packsLoaded = true;
        if (book != null) ListLoaded(book); // or else the game loads its list later, and that sets the numbers
    }

    internal static void ListLoaded(Encyclopedia __instance)
    {
        if (!packsLoaded) return;
        // An error in here would stop the game's own loading, and with it the main menu.
        try { SetAll(__instance); }
        catch (Exception problem) { Plugin.Log?.LogError($"The Mk.1's numbers were not all set: {problem}"); }
    }

    private static void SetAll(Encyclopedia book)
    {
        AircraftDefinition aircraft = book.aircraft.Find(unit => unit != null && unit.jsonKey == Plugin.Key);
        if (aircraft == null)
        {
            Plugin.Log?.LogWarning("The Mk.1 is not in the game's list, so nothing was changed");
            return;
        }
        int changed = Apply(aircraft.unitPrefab, Aircraft)
            + Apply(Mount(book, RailgunMount)?.prefab, RailgunNumbers)
            + Apply(Mount(book, BurstMount)?.prefab, BurstNumbers);
        MissileDefinition missile = book.missiles.Find(unit => unit != null && unit.jsonKey == BurstMissile);
        changed += Apply(missile?.unitPrefab, BurstMissileNumbers);
        if (missile != null) missile.value = 0.05f; // it was free
        foreach (UnityEngine.Object blast in Resources.FindObjectsOfTypeAll(Types["PWMk1.VFX.EUFBWarheadController"])) changed += Apply(((Component)blast).gameObject, BombNumbers);
        Railgun.Prepare(book);
        Defence.Prepare(Mount(book, BurstMount)?.prefab);
        Jets.Prepare(book);
        Weapons.Describe(Mount(book, RailgunMount), Mount(book, BurstMount), Mount(book, BombMount), Mount(book, MissileMount));
        // It hovers with its skids out, so short fields and ships suit it too (Airfield Limits asks).
        if (aircraft.aircraftParameters != null) aircraft.aircraftParameters.verticalLanding = true;
        if (aircraft.aircraftInfo != null) // what the hangar and the encyclopedia show
        {
            aircraft.aircraftInfo.maxSpeed = TopSpeed; // 1500, left over from the KR-67
            aircraft.aircraftInfo.maneuverability = Hover.LoadLimit; // 9
        }
        GiveTurbineSound(aircraft.unitPrefab, book);
        if (!Plugin.OwnDisplays) HideDisplays(aircraft.aircraftParameters?.HUDExtras);
        int dressed = Model.Worn ? 0 : Skids.Dress(aircraft.unitPrefab);
        Looks.Change(aircraft.unitPrefab);
        Model.Change(aircraft.unitPrefab, Mount(book, RailgunMount)?.prefab);
        if (!reported) Plugin.Log?.LogInfo($"{changed} of the Mk.1's numbers set, {dressed} of {Skids.Parts} parts of its legs dressed, engine effects calmed");
        reported = true;
    }

    /// <summary>
    /// The engines whine with the game's compass_turbine, which 0.35 no longer has. They get the turbine of one of the
    /// game's own fighters instead. The mod's engine sets its pitch from the engine's speed.
    /// </summary>
    private static void GiveTurbineSound(GameObject prefab, Encyclopedia book)
    {
        if (prefab == null) return;
        AccessTools.FieldRef<Turbojet, AudioClip> spool = AccessTools.FieldRefAccess<Turbojet, AudioClip>("exteriorSpoolSound");
        AudioClip turbine = SoundDonors
            .Select(donor => book.aircraft.Find(unit => unit != null && unit.unitPrefab != null && unit.unitPrefab.name == donor))
            .Where(unit => unit != null)
            .SelectMany(unit => unit.unitPrefab.GetComponentsInChildren<Turbojet>(true))
            .Select(engine => spool(engine)).FirstOrDefault(clip => clip != null);
        if (turbine == null) Plugin.Log?.LogWarning("The Mk.1's turbines stay silent: none of the game's fighters has a turbine sound");
        else
            foreach (Component own in prefab.GetComponentsInChildren(Types["PWMk1.PWTurbojet"], true))
                if (AccessTools.Field(own.GetType(), "turbineAudio").GetValue(own) is AudioSource source && source != null && source.clip == null) source.clip = turbine;
    }

    private static WeaponMount Mount(Encyclopedia book, string key) => book.weaponMounts.Find(mount => mount != null && mount.jsonKey == key);

    /// <summary>Sets the numbers on all matching components of a prefab. Returns how many of them found one.</summary>
    internal static int Apply(GameObject prefab, Number[] numbers) =>
        prefab == null ? 0 : numbers.Count(number => Set(prefab.GetComponentsInChildren(Types[number.Component], true), number) > 0);

    internal static int Set(Component[] components, Number number)
    {
        foreach (Component component in components)
            AccessTools.Field(component.GetType(), number.Field).SetValue(component, number.Value is Array list ? list.Clone() : number.Value);
        return components.Length;
    }

    /// <summary>
    /// The mod's displays repeat what the HUD already shows. Switching their objects off isn't enough: when the HUD starts, the
    /// game switches every display on again that its 3D HUD has no match for. So the components are off, which stops them from
    /// being updated, and the objects are shrunk to nothing. Two sit on the root, beside the game's own gauges, which must stay.
    /// </summary>
    private static void HideDisplays(GameObject extras)
    {
        if (extras == null) return;
        foreach (string name in OwnDisplays)
            foreach (Component display in extras.GetComponentsInChildren(Types[name], true))
            {
                ((Behaviour)display).enabled = false;
                if (display.gameObject != extras) display.transform.localScale = Vector3.zero;
            }
    }
}
