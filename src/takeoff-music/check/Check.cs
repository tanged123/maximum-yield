using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TakeoffMusic;
using UnityEngine;

/// <summary>Checks which track each aircraft gets, against the real game DLLs. Started by run.sh.</summary>
internal static class Check
{
    private static ConfigFile config;

    private static void Main()
    {
        AccessTools.Property(typeof(BepInEx.Paths), "BepInExConfigPath").SetValue(null, Path.GetFullPath("bepinex.cfg"), null);
        config = new ConfigFile(Path.GetFullPath("music.cfg"), true);
        Plugin.Init(config, new ManualLogSource("check"));

        Encyclopedia.Lookup = new Dictionary<string, UnitDefinition>();
        string[] vanilla =
        {
            "CAS1", "FastBomber1", "CargoJet1", "COIN", "EW1", "Fighter1", "SmallFighter1", "Multirole1", "UCAV1",
            "AttackHelo1", "Darkreach", "trainer", "UtilityHelo1", "QuadVTOL1", "VTOLTrainer1",
        };
        foreach (string key in vanilla)
            Add(key, New<AudioClip>());
        AircraftDefinition lancer = Add("B1B_Lancer", New<AudioClip>());
        AircraftDefinition felon = Add("Su57_Felon", New<AudioClip>());
        AircraftDefinition vandal = Add("qs46", null);
        AircraftDefinition blackShark = Add("ka50_blackshark", null);
        AircraftDefinition kestrel = Add("kestrel", null);
        AircraftDefinition unknown = Add("some_other_mod", null);
        AudioClip own = New<AudioClip>();
        Plugin.AddSettings();

        Expect("B-1B gets the Alkyon's track", Chosen(lancer) == Music("FastBomber1"));
        Expect("Su-57 keeps its own track", Chosen(felon) == Music("Su57_Felon"));
        Expect("Silent QS-46 gets the Tarantula's track", Chosen(vandal) == Music("QuadVTOL1"));
        Expect("Silent Ka-50 gets the Chicane's track", Chosen(blackShark) == Music("AttackHelo1"));
        Expect("Silent Kestrel gets the Vortex's track", Chosen(kestrel) == Music("SmallFighter1"));
        Expect("Other silent aircraft stay silent", (object)unknown.aircraftParameters.takeoffMusic == null);

        blackShark.aircraftParameters.takeoffMusic = own;
        Plugin.AddSettings();
        Expect("A track that a mod adds later is kept", Chosen(blackShark) == (object)own);

        config.TryGetEntry("Takeoff music", "qs46", out ConfigEntry<string> setting);
        setting.Value = "None";
        Expect("None plays nothing", !Plugin.Choose(vandal, ref own));
        foreach (string track in Tracks.Choices.Except(new[] { Tracks.None, Tracks.Original }))
        {
            setting.Value = track;
            Expect("Track " + track, Chosen(vandal) != null && Chosen(vandal) == (object)Tracks.Find(track));
        }
    }

    // The game's objects are made without their constructors, because Unity isn't running. Comparing them as plain
    // objects avoids Unity's own null check, which needs the engine.
    private static T New<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static AircraftDefinition Add(string key, AudioClip music)
    {
        var aircraft = New<AircraftDefinition>();
        aircraft.jsonKey = key;
        aircraft.unitName = key;
        aircraft.aircraftParameters = New<AircraftParameters>();
        aircraft.aircraftParameters.takeoffMusic = music;
        Encyclopedia.Lookup[key] = aircraft;
        return aircraft;
    }

    private static object Music(string key) => ((AircraftDefinition)Encyclopedia.Lookup[key]).aircraftParameters.takeoffMusic;

    private static object Chosen(AircraftDefinition aircraft)
    {
        AudioClip clip = aircraft.aircraftParameters.takeoffMusic;
        return Plugin.Choose(aircraft, ref clip) ? clip : null;
    }

    private static void Expect(string what, bool holds)
    {
        Console.WriteLine((holds ? "ok    " : "FAIL  ") + what);
        if (!holds) Environment.ExitCode = 1;
    }
}
