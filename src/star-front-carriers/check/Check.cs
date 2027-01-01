using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using StarFrontCarriers;
using UnityEngine;

/// <summary>Made-up aircraft with the stations of the real ones, and Star Front's own list of carriers.</summary>
static class Check
{
    static readonly Dictionary<object, Aircraft> bodies = new Dictionary<object, Aircraft>();
    static Encyclopedia book;
    static int failed;

    static T New<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }

    static void Same(string what, object got, object expected)
    {
        bool same = Equals(got, expected);
        if (!same) failed++;
        Console.WriteLine($"{(same ? "ok  " : "FAIL")} {what}: {got}{(same ? "" : ", expected " + expected)}");
    }

    static HardpointSet[] Aircraft(string key, params string[] stations)
    {
        var definition = New<AircraftDefinition>();
        definition.jsonKey = key;
        definition.unitPrefab = New<GameObject>();
        var body = New<Aircraft>();
        body.weaponManager = New<WeaponManager>();
        body.weaponManager.hardpointSets = stations.Select(name =>
        {
            var set = New<HardpointSet>();
            set.name = name;
            set.weaponOptions = new List<WeaponMount> { null };
            return set;
        }).ToArray();
        bodies[definition.unitPrefab] = body;
        book.aircraft.Add(definition);
        names[definition.unitPrefab] = key + "_prefab";
        return body.weaponManager.hardpointSets;
    }

    static readonly Dictionary<object, string> names = new Dictionary<object, string>();
    public static bool Name(UnityEngine.Object __instance, ref string __result) { return !names.TryGetValue(__instance, out __result); }

    static string Offering(HardpointSet[] stations, WeaponMount missile)
    {
        return string.Join(", ", stations.Where(set => set.weaponOptions.Contains(missile)).Select(set => set.name + " x" + set.weaponOptions.Count(m => ReferenceEquals(m, missile))));
    }

    static string Direction(IDictionary list, string name)
    {
        return ((ValueTuple<string, Vector3, MountedMissile.RailDirection, float, float>)list[name]).Item3.ToString();
    }

    static string Adapter(string model)
    {
        var rotation = new Quaternion(0f, 0f, 0f, 1f);
        CentrePlaces.UseAdapter(ref model, ref rotation);
        return model + (rotation.z == 1f ? " turned over" : "");
    }

    static int Main(string[] args)
    {
        AccessTools.Field(typeof(GameObject), "Fake").SetValue(null, (Func<object, Type, object>)((asked, type) => type == typeof(Aircraft) && bodies.TryGetValue(asked, out Aircraft body) ? body : null));
        new Harmony("check").Patch(AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name"), new HarmonyMethod(typeof(Check), nameof(Name)));
        AccessTools.Field(typeof(StarFrontCarriers.Plugin), "Log").SetValue(null, new BepInEx.Logging.ManualLogSource("check"));

        Same("Without Star Front", CentrePlaces.Find() == null, true);
        Assembly starFront = Assembly.LoadFrom(args[0]);
        CentrePlaces places = CentrePlaces.Find();
        Same("With Star Front", places != null, true);
        var list = (IDictionary)AccessTools.Field(starFront.GetType("StarFront.CentreCarrier"), "Places").GetValue(null);
        int own = list.Count;

        book = New<Encyclopedia>();
        book.aircraft = new List<AircraftDefinition>();
        HardpointSet[] falcon = Aircraft("ADF01_FALKEN", "Side Missile Bays", "Inner Wing Pylons", "Outer Wing Pylons");
        HardpointSet[] scarface = Aircraft("XFA27_Scarface", "Under-Nacelle Pylons", "Centerline Belly Station");
        HardpointSet[] morgan = Aircraft("ADFX02_Morgan", "Renamed");
        HardpointSet[] nightjar = Aircraft("BS_Nightjar", "Forward Weapon Bay", "Rear Weapon Bay");
        HardpointSet[] cricket = Aircraft("COIN", "Inner Wing Pylons");

        var lookup = new Dictionary<string, WeaponMount>();
        AccessTools.Field(typeof(Encyclopedia), "WeaponLookup").SetValue(null, lookup);
        Same("Before the missile exists", places.Apply(book).Count() + " lines, " + (list.Count - own) + " places", "0 lines, 0 places");

        var missile = New<WeaponMount>();
        lookup["SF_AsatMissile_single"] = missile;
        falcon[2].weaponOptions.Add(missile);
        cricket[0].weaponOptions.Add(missile);
        foreach (string line in places.Apply(book)) Console.WriteLine("     " + line);
        for (int again = 0; again < 2; again++)
        {
            Same("ADF-01, one station only", Offering(falcon, missile), "Inner Wing Pylons x1");
            Same("XFA-27", Offering(scarface, missile), "Centerline Belly Station x1");
            Same("ADFX-02 without its station", Offering(morgan, missile), "");
            Same("Other aircraft untouched", Offering(cricket, missile), "Inner Wing Pylons x1");
            Same("Places added, by prefab name", string.Join(", ", list.Keys.Cast<string>().Skip(own)), "XFA27_Scarface_prefab, ADF01_FALKEN_prefab, BS_Nightjar_prefab");
            Same("XF-72", Offering(nightjar, missile), "Rear Weapon Bay x1");
            falcon[0].weaponOptions.Add(missile);
            Same("Second time is quiet", places.Apply(book).Count(), 0);
        }
        Same("ADF-01 hangs", Direction(list, "ADF01_FALKEN_prefab"), "Down");
        Same("XFA-27 throws up", Direction(list, "XFA27_Scarface_prefab"), "Up");
        Same("XF-72 throws up", Direction(list, "BS_Nightjar_prefab"), "Up");
        Same("Adapter, XFA-27", Adapter("SF_AsatCarrier_XFA27_Scarface_prefab"), "SF_AsatCarrier_Fighter1 turned over");
        Same("Adapter, ADF-01", Adapter("SF_AsatCarrier_ADF01_FALKEN_prefab"), "SF_AsatCarrier_Fighter1");
        Same("Adapter, F-22E keeps its own", Adapter("SF_AsatCarrier_Aryx_KingRaptor"), "SF_AsatCarrier_Aryx_KingRaptor");
        Same("Other models untouched", Adapter("SF_AsatMissile"), "SF_AsatMissile");
        Same("Star Front still has the model method", AccessTools.DeclaredMethod(starFront.GetType("StarFront.RaceUnits"), "Model", new[] { typeof(GameObject), typeof(string), typeof(Quaternion) }) != null, true);
        MethodInfo takes = CentrePlaces.Takes();
        if (takes == null) Console.WriteLine("     This Star Front doesn't ask the stations.");
        else
        {
            new Harmony("check").Patch(takes, postfix: new HarmonyMethod(typeof(StarFrontCarriers.Plugin), "Taken"));
            foreach (HardpointSet set in falcon.Concat(cricket)) set.hardpoints = new List<Hardpoint>();
            Same("ADF-01's station without its aircraft takes it", takes.Invoke(null, new object[] { falcon[1] }), true);
            Same("Its other stations don't", takes.Invoke(null, new object[] { falcon[2] }), false);
            Same("Other aircraft don't", takes.Invoke(null, new object[] { cricket[0] }), false);
        }
        Console.WriteLine(failed == 0 ? "All fine." : failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
