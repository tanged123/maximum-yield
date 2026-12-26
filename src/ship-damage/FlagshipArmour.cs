using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ShipDamage;

/// <summary>
/// Blast damage is divided by a ship's blast tolerance: 10 to 12 on the collection's other battleships, 42 to 50 on
/// these two. Only the compartments are changed, because they are what an explosion hits.
/// </summary>
internal static class FlagshipArmour
{
    /// <summary>Share of the author's blast tolerance that is kept, by the ship's key.</summary>
    internal static readonly Dictionary<string, float> Kept = new Dictionary<string, float>
    {
        ["YamatoAegis_BB"] = 0.4f,
        ["Huaqing_BB"] = 0.25f,
    };

    private static AccessTools.FieldRef<UnitPart, ArmorProperties> armourOf;

    internal static void Install(Harmony harmony, Assembly naval)
    {
        armourOf = AccessTools.FieldRefAccess<UnitPart, ArmorProperties>("armorProperties");
        Type cell = naval.GetType("Teton.Runtime.FleetHullCell", throwOnError: true);
        harmony.Patch(
            AccessTools.DeclaredMethod(cell, "Configure") ?? throw new MissingMethodException("FleetHullCell.Configure"),
            postfix: new HarmonyMethod(typeof(FlagshipArmour), nameof(AfterConfigure)));
    }

    private static void AfterConfigure(UnitPart __instance)
    {
        if (!Settings.ThinFlagships || !Kept.TryGetValue(__instance.parentUnit.definition.jsonKey, out float kept)) return;
        armourOf(__instance) = WithBlastTolerance(armourOf(__instance), kept);
    }

    /// <summary>A copy, because the compartment shares its armour with the hull section.</summary>
    private static ArmorProperties WithBlastTolerance(ArmorProperties armour, float share) => new ArmorProperties
    {
        pierceArmor = armour.pierceArmor,
        blastArmor = armour.blastArmor,
        fireArmor = armour.fireArmor,
        pierceTolerance = armour.pierceTolerance,
        blastTolerance = armour.blastTolerance * share,
        fireTolerance = armour.fireTolerance,
        overpressureLimit = armour.overpressureLimit,
    };
}
