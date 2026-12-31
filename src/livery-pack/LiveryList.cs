using System.Collections.Generic;
using System.Linq;

namespace LiveryPack;

/// <summary>
/// Takes liveries off an aircraft's list that it can't show. Used by the hangar, the encyclopedia and the computer's choice alike.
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
    /// and those leave the wings in the last paint.
    /// </summary>
    private static readonly HashSet<string> ownOnly = new HashSet<string> { "JP_KR67_X2", "JP_KR67_EKT" };

    /// <summary>
    /// Steam liveries that leave the aircraft in its standard paint, seen with the check in LiveryCheck.cs. Players may be subscribed
    /// to them already: the Darkreach's Avro Vulcan, the AB-4's F-117 and the Kestrel's PALA Navy Test.
    /// </summary>
    private static readonly HashSet<ulong> broken = new HashSet<ulong> { 3388938600, 3706981890, 3691021551 };

    internal static void Tidy(List<(LiveryKey key, string label)> list, AircraftDefinition aircraft)
    {
        if (aircraft == null) return;
        list.RemoveAll(option => option.key.Type == LiveryKey.KeyType.Workshop && broken.Contains(option.key.Id));
        if (ownOnly.Contains(aircraft.jsonKey ?? "")) list.RemoveAll(option => option.key.Type != LiveryKey.KeyType.Builtin);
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
