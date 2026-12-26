using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace HiddenAircraft;

/// <summary>
/// Leaves weapons out of the BG-280 Bastion's armament organizer. Its mod lists them from its own catalog and not from
/// the hangar's list, so Modpack Balance's loadout rules don't reach it.
/// </summary>
internal static class BastionBay
{
    private const string CatalogType = "Japensou.NuclearOption.Superheavy.SuperheavyArmamentCatalog";
    private static HashSet<string> hidden = new HashSet<string>();

    internal static void Hide(IEnumerable<string> keys) => hidden = new HashSet<string>(keys);

    /// <summary>Returns what went wrong, or null when it worked or the mod isn't installed.</summary>
    internal static string Install(Harmony harmony)
    {
        Type catalog = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.GetName().Name == "SuperheavyGroundPhysics")
            .Select(assembly => assembly.GetType(CatalogType)).FirstOrDefault();
        if (catalog == null) return Installed ? "the Courier mod has no armament catalog" : null;
        MethodInfo isItem = AccessTools.DeclaredMethod(catalog, "IsItem", new[] { typeof(string) });
        if (isItem?.ReturnType != typeof(bool)) return "the Courier mod's armament catalog has changed";
        harmony.Patch(isItem, postfix: new HarmonyMethod(typeof(BastionBay), nameof(AfterIsItem)));
        return null;
    }

    private static bool Installed =>
        AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "SuperheavyGroundPhysics");

    /// <summary>The catalog measures, lists and mounts only what this accepts.</summary>
    private static void AfterIsItem(string id, ref bool __result)
    {
        if (id != null && hidden.Contains(id)) __result = false;
    }
}
