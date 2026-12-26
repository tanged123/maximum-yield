using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TakeoffMusic;

/// <summary>The takeoff tracks to choose from, and which ones the plugin picks by itself.</summary>
internal static class Tracks
{
    internal const string Original = "Original";
    internal const string None = "None";

    /// <summary>Name in the settings, and the game's own aircraft whose takeoff music it is.</summary>
    private static readonly (string Name, string JsonKey)[] Game =
    {
        ("A-19 Brawler", "CAS1"),
        ("Alkyon AB-4", "FastBomber1"),
        ("C-75 Mercator", "CargoJet1"),
        ("CI-22 Cricket", "COIN"),
        ("EW-25 Medusa", "EW1"),
        ("FS-12 Revoker", "Fighter1"),
        ("FS-20 Vortex", "SmallFighter1"),
        ("KR-67 Ifrit", "Multirole1"),
        ("Q-4D Hammerhead", "UCAV1"),
        ("SAH-46 Chicane", "AttackHelo1"),
        ("SFB-81 Darkreach", "Darkreach"),
        ("T/A-30 Compass", "trainer"),
        ("UH-90 Ibis", "UtilityHelo1"),
        ("VL-49 Tarantula", "QuadVTOL1"),
        ("VT-7 Vagrant", "VTOLTrainer1"),
    };

    /// <summary>Aircraft whose own track is a joke or a pop song. Every other aircraft keeps its track.</summary>
    private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["B1B_Lancer"] = "Alkyon AB-4",   // "America, F*** Yeah"
        ["F15EX_MTD"] = "KR-67 Ifrit",    // pop song with vocals
        ["JF17_Thunder"] = "FS-20 Vortex", // the same pop song
        ["MiG21K"] = "KR-67 Ifrit",       // a hard bass meme song
        ["RafaleM_AC8"] = "FS-12 Revoker", // "Rockstar", with vocals
    };

    /// <summary>Aircraft whose mod brings no music at all, and the game's aircraft whose track they get.</summary>
    private static readonly Dictionary<string, string> Silent = new Dictionary<string, string>
    {
        ["ka50_blackshark"] = "SAH-46 Chicane",
        ["ms17poacher"] = "Q-4D Hammerhead",
        ["qs46"] = "VL-49 Tarantula",
    };

    internal static string[] Choices => new[] { Original, None }.Concat(Game.Select(t => t.Name)).ToArray();

    internal static string DefaultFor(string jsonKey) =>
        Defaults.TryGetValue(jsonKey, out string track) ? track : Original;

    /// <summary>
    /// Gives a silent aircraft its track, unless its mod has brought one by now. Without any clip the game would not
    /// ask for music at all, so its setting would do nothing either.
    /// </summary>
    internal static void FillSilent(AircraftDefinition aircraft)
    {
        AircraftParameters parameters = aircraft.aircraftParameters;
        if (parameters.takeoffMusic == null && Silent.TryGetValue(aircraft.jsonKey ?? "", out string track))
            parameters.takeoffMusic = Find(track);
    }

    /// <summary>The game's clip for a track name, or null if this game version no longer has it.</summary>
    internal static AudioClip Find(string name)
    {
        foreach ((string track, string jsonKey) in Game)
        {
            if (track == name && Encyclopedia.Lookup != null
                && Encyclopedia.Lookup.TryGetValue(jsonKey, out UnitDefinition unit)
                && unit is AircraftDefinition aircraft)
                return aircraft.aircraftParameters.takeoffMusic;
        }
        return null;
    }
}
