// Runs the rules over every airbase of the game's three maps: dotnet run --project src/airfield-limits/check/rules
// With --table it prints the table in the README. The numbers were read from game 0.35.4 and from the mods' files.
using System;
using System.Collections.Generic;
using System.Linq;
using AirfieldLimits;
using static Hangars;

[Flags]
internal enum Hangars
{
    Revetment = 1, Shelter = 2, Medium = 4, Large = 8, BunkerSmall = 16, BunkerMedium = 32,
    Bunkers = BunkerSmall | BunkerMedium,
    Everywhere = Revetment | Shelter | Medium | Large | Bunkers,
}

/// <summary>Runways are those for take-off, the longest first.</summary>
internal sealed record Field(string Map, string Name, Hangars Hangars, params Strip[] Runways);

/// <summary>Hangars are the ones its mod puts it in.</summary>
internal sealed record Plane(string Key, string Name, float Span, float Takeoff, Hangars Hangars)
{
    internal Airframe Frame => new(Key, Span, Takeoff, false);
}

internal static class Check
{
    private static readonly Field[] Fields =
    {
        new("Heartland", "North Boscali Airbase", Shelter | Medium | Large, new Strip(2416, 60)),
        new("Heartland", "Agrapol Airbase", Shelter | Medium | Large, new Strip(2308, 50)),
        new("Heartland", "Maris Airport", Shelter | Medium, new Strip(2006, 50), new Strip(1445, 40)),
        new("Heartland", "Vigil Cay Naval Airbase", Shelter | Medium, new Strip(1907, 50)),
        new("Heartland", "Sandrift Airbase", Shelter, new Strip(1306, 40)),
        new("Heartland", "South Boscali General Aviation", Revetment | Medium, new Strip(1199, 20)),
        new("Heartland", "Dustbowl Highway Strip", Revetment, new Strip(889, 25)),
        new("Heartland", "K92 Highway Strip", Revetment, new Strip(834, 25)),
        new("Ignus", "Feldspar International Airport", Shelter | Medium | Large, new Strip(3241, 45), new Strip(2607, 45), new Strip(2162, 45)),
        new("Ignus", "Harmony Sands Airstrip", Shelter | Medium | Large, new Strip(3200, 40), new Strip(1829, 40), new Strip(1631, 40)),
        new("Ignus", "Ashwood Airbase", Shelter | Medium | Large, new Strip(3137, 45), new Strip(2047, 40)),
        new("Ignus", "Cliffline Airbase", Shelter | Medium | Large, new Strip(2142, 40), new Strip(1113, 40)),
        new("Ignus", "Broken Atoll Airbase", Shelter | Medium | Large, new Strip(2077, 40)),
        new("Ignus", "Ashwood Auxiliary Airstrip", Revetment | Shelter, new Strip(1503, 25)),
        new("Ignus", "Hogshead Airbase", Revetment | Shelter, new Strip(1451, 25)),
        new("Ignus", "Opal Airport", Revetment, new Strip(1056, 16)),
        new("Ignus", "Bifurca Airport", Revetment, new Strip(856, 25)),
        new("Inverno", "Borealis International Airport", Shelter | Medium | Large, new Strip(3229, 50), new Strip(2783, 40)),
        new("Inverno", "Turowicz Spaceport", Shelter | Medium | Large, new Strip(3069, 45)),
        new("Inverno", "Kramenka Airport", Shelter | Medium | Large, new Strip(2963, 45), new Strip(1551, 45)),
        new("Inverno", "Lahar Airbase", Shelter | Medium | Large, new Strip(2479, 40), new Strip(1743, 40)),
        new("Inverno", "Larix Airbase", Shelter | Medium | Large, new Strip(2378, 36)),
        new("Inverno", "Kuria Airbase", Shelter | Medium, new Strip(1897, 30)),
        new("Inverno", "Pathara Airport", Shelter | Medium | Large, new Strip(1883, 30), new Strip(1557, 40)),
        new("Inverno", "Karst Airbase", Revetment | BunkerSmall | BunkerMedium, new Strip(1699, 30)),
        new("Inverno", "Baftan Airbase", Shelter, new Strip(1368, 30)),
        new("Inverno", "Durgha Mountain Complex", BunkerMedium, new Strip(1344, 30)),
        new("Inverno", "Murani Airbase", Revetment, new Strip(1252, 30)),
        new("Inverno", "Bayer Airbase", Revetment, new Strip(1201, 20)),
        new("Inverno", "Badlands Airbase", Revetment, new Strip(1166, 20)),
        new("Inverno", "Tyrzo Airbase", Revetment, new Strip(1066, 20)),
        new("Inverno", "Olis Airbase", Revetment, new Strip(1045, 30)),
        new("Inverno", "Red Belt Airstrip", Revetment, new Strip(966, 30)),
    };

    private static readonly Plane[] Game =
    {
        new("COIN", "CI-22 Cricket", 11.6f, 100, Everywhere),
        new("trainer", "T/A-30 Compass", 12.1f, 300, Everywhere),
        new("CAS1", "A-19 Brawler", 19.0f, 500, Everywhere),
        new("VTOLTrainer1", "VT-7 Vagrant", 9.8f, 100, Revetment | Shelter | Medium | Large),
        new("Fighter1", "FS-12 Revoker", 11.0f, 1200, Everywhere & ~Revetment),
        new("Multirole1", "KR-67 Ifrit", 14.3f, 1200, Everywhere & ~Revetment),
        new("SmallFighter1", "FS-20 Vortex", 9.3f, 100, Everywhere & ~Revetment),
        new("UCAV1", "Q-4D Hammerhead", 6.0f, 1200, Everywhere & ~Revetment),
        new("EW1", "EW-25 Medusa", 18.1f, 150, Medium | Large | BunkerMedium),
        new("Darkreach", "SFB-81 Darkreach", 36.5f, 1200, Medium | Large | BunkerMedium),
        new("FastBomber1", "Alkyon AB-4", 31.6f, 1200, Medium | Large | BunkerMedium),
        new("CargoJet1", "C-75 Mercator", 75.0f, 900, Large),
    };

    private static readonly Plane[] Modded =
    {
        new("C31F_Transport", "C-31F", 102f, 1200, Medium | Large),
        new("baanish_praetor", "SB-150 Praetor", 77.2f, 1907, Large),
        new("YAL1", "YAL-1", 64.4f, 900, Large),
        new("E9_Blackout", "E-9 Blackout", 44.2f, 1200, Large),
        new("P5_Mako", "P-5 Mako", 36.95f, 1200, Large),
        new("baanish_centurion", "MRB-100 Centurion", 43.6f, 1907, Medium),
        new("B1B_Lancer", "B-1B Lancer", 41.8f, 1200, Medium),
        new("B52J", "B-52J Stratofortress", 56.4f, 2200, Medium | Large),
        new("mig29_Fulcrum", "MiG-29", 11.4f, 1200, Medium),
        new("Su35S", "Su-35S", 14.75f, 1200, Revetment | Medium | Large | BunkerMedium),
        new("F4E_Phantom", "F-4E Phantom II", 11.8f, 500, Everywhere),
        new("MiG21K", "MiG-21K", 7.2f, 1200, Revetment | Shelter | Medium),
        new("Su25_Frogfoot", "Su-25", 14.5f, 500, Revetment | Shelter | Medium),
        new("P220Primrose", "P-220 Primrose", 35.1f, 1800, Medium),
        new("Aryx_CargoPlane1", "MC-260 Chimera", 40.2f, 800, Medium | Large | BunkerMedium),
        new("PB22Trident", "PB-22 Trident", 27.4f, 1800, Medium),
        new("ADA01B_Adler", "ADA-01B Adler", 32f, 1200, Medium | BunkerMedium),
        new("A55BEvictor_Local", "A-55B Evictor", 20f, 1200, Medium | Large | BunkerMedium),
        new("Eroge_J36_Yulong", "J-36 Yulong", 23f, 1200, Medium),
        new("P_Trisurface1", "FS-3 Ternion", 14.6f, 1200, Medium | Bunkers),
        new("F35A_Vector2080", "F-35A", 11f, 1200, Everywhere),
        new("J20_NativeMinimum", "J-20A Weilong", 13.3f, 1200, Revetment | Medium),
        new("JF17_Thunder", "JF-17 Thunder", 9.4f, 1200, Revetment | Shelter | Medium),
        new("NukeOps_Huntsmen", "FR-80 Huntsman", 19.2f, 1200, Revetment | Shelter | Medium),
        new("SuperBuccaneerS1A_Local", "SB-3 Super Buccaneer", 13.4f, 1090, Everywhere),
        new("F16XL", "F-16XL", 11f, 1200, Everywhere & ~Revetment),
        new("PALA_KR44_Revenant", "KR-44 Revenant", 14.1f, 1200, Everywhere & ~Revetment),
        new("Su57_Felon", "Su-57 Felon", 14f, 1100, Medium | Bunkers),
        new("F15EX_MTD", "F-15EX", 13.1f, 1200, Medium | Bunkers),
        new("EA36_AC8", "EA-36", 14.1f, 1200, Medium | Bunkers),
        new("Su33_FlankerD", "Su-33M", 14.7f, 1200, Medium | BunkerMedium),
        new("MiG31B", "MiG-31B", 13.5f, 1200, Medium | BunkerMedium),
        new("ADFX02_Morgan", "ADFX-02 Morgan", 15.8f, 1200, Medium | BunkerMedium),
        new("CFA44_Nosferatu", "CFA-44 Nosferatu", 14.6f, 1200, Medium | BunkerMedium),
        new("XFA27_Scarface", "XFA-27 Scarface", 14f, 950, Medium | BunkerMedium),
        new("PWMK1", "PW-Mk.I", 14.3f, 0, Medium), // lands vertically
        new("ADF11F_Raven", "ADF-11F Raven", 18.7f, 420, Medium),
        new("Aryx_F16M_KingViper", "F-16M King Viper", 10.6f, 350, Everywhere),
        new("Aryx_F22E_StrikeRaptor", "F-22E", 13.6f, 350, Medium | Large | BunkerMedium),
        new("AC7_YF23_BlackWidowII", "YF-23", 13.3f, 600, Everywhere & ~Revetment),
        new("Aryx_Interceptor1", "FS-41 Eclipse", 17.6f, 500, Everywhere & ~Revetment),
        new("Aryx_LightFighter1", "F-99 Shrike", 8.4f, 500, Everywhere & ~Large),
        new("Aryx_PropAttacker1", "OA-27 Cavalier", 11.5f, 300, Everywhere),
        new("1509_palafighter1", "KR-33 Agni", 12.8f, 600, Shelter | Medium),
        new("A10E_Thunderbolt", "A-10E", 17.5f, 450, Revetment | Medium),
        new("qs46", "QS-46 Vandal", 15.1f, 400, Revetment),
        new("kestrel", "FQ-106 Kestrel", 9.3f, 100, Revetment | Shelter | Medium),
    };

    private static int failures;

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    /// <summary>Whether the mod offers the aircraft here.</summary>
    private static bool Offered(Plane plane, Field field) => (plane.Hangars & field.Hangars) != 0;

    /// <summary>Whether one of the hangars that offer it still does.</summary>
    private static bool Kept(Plane plane, Field field, string key = null)
    {
        var frame = new Airframe(key ?? plane.Key, plane.Span, plane.Takeoff, false);
        Hangars both = plane.Hangars & field.Hangars;
        return (both & Large) != 0 && AirfieldRules.Refuse(frame, field.Runways, true) == null
            || (both & ~Large) != 0 && AirfieldRules.Refuse(frame, field.Runways, false) == null;
    }

    private static Plane Find(string key) => Modded.Single(plane => plane.Key == key);

    private static Field At(string name) => Fields.Single(field => field.Name == name);

    private static int Main(string[] args)
    {
        if (args.Contains("--table"))
        {
            Table();
            return 0;
        }

        Field small = At("South Boscali General Aviation");
        That(Offered(Find("C31F_Transport"), small), "its mod offers the C-31F at South Boscali");
        That(!Kept(Find("C31F_Transport"), small), "the C-31F no longer flies from South Boscali");
        That(!Kept(Find("C31F_Transport"), At("Vigil Cay Naval Airbase")), "nor from an airbase without a large hangar");
        That(Kept(Find("C31F_Transport"), At("North Boscali Airbase")), "it still flies from North Boscali");
        That(!Kept(Find("B1B_Lancer"), small), "the B-1B no longer flies from South Boscali");
        That(!Kept(Find("B52J"), At("Vigil Cay Naval Airbase")), "the B-52J needs a large hangar");
        That(Kept(Find("B52J"), At("North Boscali Airbase")), "and has one at North Boscali");
        That(Kept(Find("F15EX_MTD"), small), "a fighter that needs 1200 m still flies from South Boscali's 1199 m");
        That(!Kept(Find("JF17_Thunder"), At("Opal Airport")), "but not from a strip of 1056 m");

        // Under another key the game's own aircraft are judged like modded ones. That shows whether the rules are fair.
        foreach (Plane plane in Game)
        {
            That(Fields.All(field => Offered(plane, field) == Kept(plane, field)), $"{plane.Name} stays where the game has it");
            That(Fields.All(field => !Offered(plane, field) || Kept(plane, field, "copy")), $"and so would a copy of it");
        }
        foreach (Plane plane in Modded)
        foreach (var map in Fields.GroupBy(field => field.Map))
            if (map.Any(field => Offered(plane, field)))
                That(map.Count(field => Kept(plane, field)) >= 2, $"{plane.Name} keeps two airbases or more on {map.Key}");

        Carriers();

        var none = Array.Empty<Strip>();
        That(AirfieldRules.Refuse(new Airframe("jet", 12, 1200, false), none, false) != null, "without a runway, a jet stays out");
        That(AirfieldRules.Refuse(new Airframe("helicopter", 12, 0, true), none, false) == null, "a helicopter doesn't");
        That(AirfieldRules.Refuse(new Airframe("lander", 14, 1200, true), none, false) == null, "nor does a vertical lander");
        That(AirfieldRules.Refuse(new Airframe("submarine", 23, 1, false), none, false) == null, "nor does a submarine");
        That(AirfieldRules.Refuse(new Airframe(null, 99, 9000, false), none, false) == null, "an aircraft without a key does no harm");
        var narrow = new[] { new Strip(3000, 20), new Strip(1500, 50) };
        That(AirfieldRules.Refuse(new Airframe("bomber", 45, 1200, false), narrow, true) != null, "one runway has to be both long and wide enough");

        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>Everything a mod offers on some ship, as the game loaded it on Dec 26, 2026. Each belongs in one list.</summary>
    private static void Carriers()
    {
        (string Key, float Takeoff, bool Vertical, bool Hook)[] stay =
        {
            ("RafaleM_AC8", 1200, false, true), ("Su33_FlankerD", 1200, false, true), ("Aryx_Interceptor1", 500, false, true),
            ("SuperBuccaneerS1A_Local", 1090, false, true), ("Aryx_LightFighter1", 500, false, true),
            ("EA36_AC8", 1200, false, true), ("CFA44_Nosferatu", 1200, false, true), ("XFA27_Scarface", 950, false, false),
            ("ADFX02_Morgan", 1200, false, false), ("Aryx_F22E_StrikeRaptor", 350, false, true),
            ("ASFX_ShindenII", 100, true, false), ("NukeOps_Huntsmen", 1200, false, true), ("kestrel", 100, false, true),
            ("P_MiniDrone1", 40, false, true), ("qs46", 400, false, false), ("Aryx_PropAttacker1", 300, false, false),
            ("JP_FS20_CTOL", 800, false, true), ("JP_KR67_B", 1200, false, true), ("JP_KR67_X2", 1200, false, true),
            ("JP_KRB67_A", 1200, false, true), ("AH31_Kukri", 0, true, false), ("Aryx_LightHelicopter1", 0, true, false),
            ("AH16N_LittleOwl", 0, true, false), ("Multirole1", 1200, false, true), ("COIN", 100, false, false),
        };
        (string Key, float Takeoff, bool Hook)[] leave =
        {
            ("F15EX_MTD", 1200, false), ("F15E_StrikeEagle", 1200, false), ("F15C_Eagle", 1200, false),
            ("F35A_Vector2080", 1200, false), ("Aryx_F16M_KingViper", 350, true),
            ("JF17_Thunder", 1200, false), ("J20_NativeMinimum", 1200, false), ("PALA_KR44_Revenant", 1200, false),
            ("1509_palafighter1", 600, false), ("X02S_StrikeWyvern", 1200, false),
            ("AC7_YF23_BlackWidowII", 600, false),
            ("JP_FS20_E", 800, false), ("JP_EF20_G", 800, false),
        };
        foreach (var (key, takeoff, vertical, hook) in stay)
            That(CarrierRules.Refuse(new Airframe(key, 14, takeoff, vertical), hook) == null, $"{key} flies from ships");
        foreach (var (key, takeoff, hook) in leave)
            That(CarrierRules.Refuse(new Airframe(key, 14, takeoff, false), hook) != null, $"{key} doesn't");
    }

    private static void Table()
    {
        Console.WriteLine("| Aircraft | Take-off | Span | No longer flies from |");
        Console.WriteLine("| --- | --- | --- | --- |");
        foreach (Plane plane in Modded)
        {
            string[] lost = Fields.Where(field => Offered(plane, field) && !Kept(plane, field)).Select(field => field.Name).ToArray();
            if (lost.Length > 0)
                Console.WriteLine($"| {plane.Name} | {plane.Takeoff:0} m | {plane.Span:0} m | {string.Join(", ", lost)} |");
        }
        Console.WriteLine();
        Console.WriteLine("Unchanged: " + string.Join(", ", Modded.Where(plane => Fields.All(field => Offered(plane, field) == Kept(plane, field)))
            .Select(plane => plane.Name)));
    }
}
