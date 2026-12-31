// Runs the rules over every airbase of the game's three maps: dotnet run --project src/airfield-limits/check/rules
// With --table it prints the table in the README. The runways were read from game 0.35.4,
// and the aircraft's measures are in units/aircraft.toml.
using System;
using System.Collections.Generic;
using System.Linq;
using AirfieldLimits;
using static Hangars;

[Flags]
internal enum Hangars
{
    Revetment = 1, Shelter = 2, Medium = 4, Large = 8, BunkerSmall = 16, BunkerMedium = 32,
}

/// <summary>Runways are those for take-off, the longest first.</summary>
internal sealed record Field(string Map, string Name, Hangars Hangars, params Strip[] Runways);

/// <summary>Hangars are the ones its mod puts it in.</summary>
internal sealed record Plane(string Key, string Name, float Span, float Takeoff, float Length, Hangars Hangars);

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

    private static int failures;

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    /// <summary>Whether the mod offers the aircraft here.</summary>
    private static bool Offered(Plane plane, Field field) => (plane.Hangars & field.Hangars) != 0;

    private static readonly (Hangars, string)[] Small = { (Shelter, "shelter1"), (BunkerSmall, "hangar_underground_small"), (Revetment, "revetment1") };

    /// <summary>Whether one of the hangars that offer it still does.</summary>
    private static bool Kept(Plane plane, Field field, string key = null)
    {
        var frame = new Airframe(key ?? plane.Key, plane.Span, plane.Takeoff, false, plane.Length);
        Hangars both = plane.Hangars & field.Hangars;
        foreach (var (hangar, name) in Small)
            if (AirfieldRules.RefuseHangar(frame, name) != null) both &= ~hangar;
        return (both & Large) != 0 && AirfieldRules.Refuse(frame, field.Runways, true) == null
            || (both & ~Large) != 0 && AirfieldRules.Refuse(frame, field.Runways, false) == null;
    }

    private static Plane Find(string key) => MeasuredAircraft.Modded.Single(plane => plane.Key == key);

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

        That(!Kept(Find("BS_KR37Rosomakha"), At("Sandrift Airbase")), "the KR-37 doesn't fit in an aircraft shelter");
        That(Kept(Find("BS_KR37Rosomakha"), At("Maris Airport")), "but in a medium hangar");
        That(!Kept(Find("MY_FR88_Peregrine"), At("Sandrift Airbase")), "nor do the Peregrine's wings");
        That(AirfieldRules.RefuseHangar(new Airframe("long", 12, 100, true, 99), "someone_elses_hangar") == null, "a hangar that isn't known takes anything");

        // Under another key the game's own aircraft are judged like modded ones. That shows whether the rules are fair.
        foreach (Plane plane in MeasuredAircraft.Game)
        {
            That(Fields.All(field => Offered(plane, field) == Kept(plane, field)), $"{plane.Name} stays where the game has it");
            That(Fields.All(field => !Offered(plane, field) || Kept(plane, field, "copy")), $"and so would a copy of it");
        }
        foreach (Plane plane in MeasuredAircraft.Modded)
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

    /// <summary>Everything a mod offers on some ship, as the game loaded it on Dec 26, 2026.</summary>
    private static void Carriers()
    {
        foreach (var (key, takeoff, vertical, hook, fromShips) in MeasuredAircraft.Offered)
            That((CarrierRules.Refuse(new Airframe(key, 14, takeoff, vertical), hook) == null) == fromShips, $"{key} {(fromShips ? "flies from ships" : "doesn't")}");
    }

    private static void Table()
    {
        Console.WriteLine("| Aircraft | Take-off | Span | No longer flies from |");
        Console.WriteLine("| --- | --- | --- | --- |");
        foreach (Plane plane in MeasuredAircraft.Modded)
        {
            string[] lost = Fields.Where(field => Offered(plane, field) && !Kept(plane, field)).Select(field => field.Name).ToArray();
            if (lost.Length > 0)
                Console.WriteLine($"| {plane.Name} | {plane.Takeoff:0} m | {plane.Span:0} m | {string.Join(", ", lost)} |");
        }
        Console.WriteLine();
        Console.WriteLine("Unchanged: " + string.Join(", ", MeasuredAircraft.Modded.Where(plane => Fields.All(field => Offered(plane, field) == Kept(plane, field)))
            .Select(plane => plane.Name)));
    }
}
