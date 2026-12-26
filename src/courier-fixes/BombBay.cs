using System;
using System.Reflection;
using HarmonyLib;

namespace CourierFixes;

/// <summary>
/// The Bastion's three bomb magazines are ordinary weapon stations. Its mod hides them and puts a "Manage armament" button
/// on the game's own loadout menu instead, which can't be reached under NOWT's hangar. The mod can also show the
/// stations: it does so when it can't measure the bay doors. This always picks that, so the bay is loaded like any other.
/// </summary>
internal static class BombBay
{
    private const string Runtime = "Japensou.NuclearOption.Superheavy.SuperheavySpatialWeaponsRuntime";

    /// <summary>Returns what went wrong, or null. Without the Bastion there is nothing to do.</summary>
    internal static string Install(Harmony harmony)
    {
        Type runtime = AccessTools.TypeByName(Runtime);
        if (runtime == null) return null;
        MethodInfo normal = AccessTools.DeclaredMethod(runtime, "UsesNativeBaySelectors", new[] { typeof(Aircraft) });
        if (normal?.ReturnType != typeof(bool)) return "not found: the mod's choice between its organizer and the stations";
        harmony.Patch(normal, prefix: new HarmonyMethod(typeof(BombBay), nameof(ShowStations)));
        return null;
    }

    /// <summary>The mod only asks this about the Bastion.</summary>
    private static bool ShowStations(ref bool __result)
    {
        __result = true;
        return false;
    }
}
