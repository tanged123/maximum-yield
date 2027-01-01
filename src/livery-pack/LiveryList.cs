using System.Collections.Generic;
using System.Linq;

namespace LiveryPack;

/// <summary>
/// Takes liveries off an aircraft's list that it can't show or that don't suit this pack. Used by the hangar, the encyclopedia and the computer's choice alike.
/// </summary>
internal static class LiveryList
{
    /// <summary>
    /// Aircraft with a list that belongs to the one they were made from. Their mods only take a livery's main colour, so a
    /// camouflage comes out as one plain colour.
    /// </summary>
    private static readonly HashSet<string> plain = new HashSet<string> { "HeavyLiftTandem1", "UT_Angler", "UT_Skua" };

    /// <summary>What the first livery of such an aircraft really looks like, where its name is another paint's.</summary>
    private static readonly Dictionary<string, string> standard = new Dictionary<string, string> { ["UT_Angler"] = "BDF Sea Gray", ["UT_Skua"] = "PALA Charcoal" };

    /// <summary>
    /// Jets with wings of their own, which their mod paints for its own liveries only. It lets every KR-67 livery onto the list,
    /// and those leave the wings in the last paint. Ours for the X2 have a part for the wings.
    /// </summary>
    private static readonly HashSet<string> ownOnly = new HashSet<string> { "JP_KR67_X2", "JP_KR67_EKT" };

    /// <summary>
    /// Steam liveries that leave the aircraft in its standard paint, seen with the check in LiveryCheck.cs. Players may be subscribed
    /// to them already: the Darkreach's Avro Vulcan, the AB-4's F-117 and the Kestrel's PALA Navy Test.
    /// </summary>
    private static readonly HashSet<ulong> broken = new HashSet<ulong> { 3388938600, 3706981890, 3691021551 };

    /// <summary>The CI-39 family shares its liveries.</summary>
    private static readonly HashSet<string> baklan = new HashSet<string> { "Yellow Tips", "Two Greens", "Red Net", "Fox" };

    /// <summary>
    /// The mods' own liveries that are too loud for this pack, by the name their mod gives them: bright orange, pink, neon green,
    /// gold, tiger stripes and the like, and an anime character on the Fenrir. Display teams and plain ace paint stay.
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> garish = new Dictionary<string, HashSet<string>>
    {
        ["F4E_Phantom"] = new HashSet<string> { "Luftwaffe WTD 61 (50 Years Test 37+16)" },
        ["XFA33B_Fenrir"] = new HashSet<string> { "11 Ruruka" },
        ["SuperBuccaneerS1A_Local"] = new HashSet<string> { "Pink Digital" },
        ["RafaleM_AC8"] = new HashSet<string> { "NATO Tiger Meet", "Test Aggressor", "Emerald Shadow", "Tropical Ace", "Flame Ace", "Volcanic Inferno" },
        ["Su33_FlankerD"] = new HashSet<string> { "Cobalt & Ember Splinter" },
        ["MiG31B"] = new HashSet<string> { "Cobalt & Ember Splinter", "Emerald Shadow", "Tropical Ace" },
        ["Su57_Felon"] = new HashSet<string> { "Cobalt & Ember Splinter", "Viper Emerald Tiger", "Crimson & Teal Aggressor" },
        ["EA36_AC8"] = new HashSet<string> { "Cobalt & Ember Test", "Emerald Shadow", "Tropical Ace" },
        ["F16XL"] = new HashSet<string> { "Gold Falcon" },
        ["ADFX02_Morgan"] = new HashSet<string> { "Metallic Gold", "Metallic Bronze", "Crimson Noir" },
        ["ms17poacher"] = new HashSet<string> { "BDF Victory", "PALA Victory" },
        ["NukeOps_Huntsmen"] = new HashSet<string> { "PALA Red Reaper" },
        ["JAS39E_Gripen"] = new HashSet<string> { "Test Aggressor Orange", "Arctic Red & Cyan", "Obsidian Coral Wing", "Obsidian Crimson Aggressor", "Obsidian Solar Amber" },
        ["F35C_LightningII"] = new HashSet<string> { "Test Aggressor", "Crimson Wave", "Cerulean Special", "Cobalt Tiger" },
        ["Su47_Berkut"] = new HashSet<string> { "Cobalt & Ember Splinter", "Gunship Crimson Trim", "Gunship Solar-Gold Trim", "Steel-Grey Amber Trim" },
        ["Mirage4000"] = new HashSet<string> { "Espada" },
        ["JP_FS42"] = new HashSet<string> { "BDF | Black Opal" },
        ["solar_su30"] = new HashSet<string> { "PALA Solar Squadron" },
        ["baanish_varun"] = new HashSet<string> { "Flight Test" },
        ["CI-39"] = baklan, ["CI-41"] = baklan, ["CI-42"] = baklan, ["CI-43"] = baklan,
    };

    /// <summary>The same for liveries in the Skins folder, by the name of their folder: an FS-12 in tiger stripes and a racing Cricket.</summary>
    private static readonly HashSet<string> garishFolders = new HashSet<string> { "TAL_Revoker_TigerMeet", "TAL_Cricket_SorrelRacer" };

    internal static void Tidy(List<(LiveryKey key, string label)> list, AircraftDefinition aircraft)
    {
        if (aircraft == null) return;
        list.RemoveAll(option => option.key.Type == LiveryKey.KeyType.Workshop && broken.Contains(option.key.Id));
        list.RemoveAll(option => option.key.Type == LiveryKey.KeyType.AppData && garishFolders.Contains(option.key.AppDataName));
        if (garish.TryGetValue(aircraft.jsonKey ?? "", out HashSet<string> loud))
            list.RemoveAll(option => option.key.Type == LiveryKey.KeyType.Builtin && option.key.Index != 0 && loud.Contains(option.label));
        if (ownOnly.Contains(aircraft.jsonKey ?? "")) list.RemoveAll(option => option.key.Type != LiveryKey.KeyType.Builtin && !(option.key.AppDataName ?? "").StartsWith("MY_KR67X2_"));
        // The first one stays: every aircraft arrives in it, and a menu that opens on it has to be able to name it.
        if (plain.Contains(aircraft.jsonKey ?? "") && list.Exists(option => option.key.Type != LiveryKey.KeyType.Builtin))
            list.RemoveAll(option => option.key.Type == LiveryKey.KeyType.Builtin && option.key.Index != 0);
        if (standard.TryGetValue(aircraft.jsonKey ?? "", out string name))
            for (int i = 0; i < list.Count; i++)
                if (list[i].key.Type == LiveryKey.KeyType.Builtin && list[i].key.Index == 0) list[i] = (list[i].key, name);
        OnlyOnce(list, aircraft.aircraftParameters);
    }

    /// <summary>
    /// The A-55B has each livery twice, once for each side, and where no side is chosen both show. Two that share a name but not a
    /// picture both stay.
    /// </summary>
    private static void OnlyOnce(List<(LiveryKey key, string label)> list, AircraftParameters aircraft)
    {
        var seen = new HashSet<(string, string)>();
        list.RemoveAll(option =>
        {
            if (option.key.Type != LiveryKey.KeyType.Builtin) return false;
            string file = aircraft.liveries.ElementAtOrDefault(option.key.Index)?.assetReference?.AssetGUID;
            return !string.IsNullOrEmpty(file) && !seen.Add((option.label, file));
        });
    }
}
