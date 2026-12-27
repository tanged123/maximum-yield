using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// The pack makes its missiles, torpedoes and depth bombs from copies of the game's, with the copy's explosion, motor flame,
/// smoke and sound. It looks for them among all weapons by their names' order, so with other mods installed it finds theirs:
/// its Kalibr and Tomahawk went off like the CFA-44's 5 kg micro-missile. Here it only gets to see the weapons that it finds
/// in the game alone.
/// </summary>
internal static class Donors
{
    /// <summary>The first or strongest of each kind that the pack looks for, without any other mod.</summary>
    internal static readonly HashSet<string> Names = new HashSet<string>
    {
        "info_AShM1", "AShM2_info", "ballisticMissile1_info", "info_nuclearBomb1_strategic", // submarine missiles
        "AAM1_info", "info_blastFrag500", "info_bomb_250_glide", "ballisticMissile1_tacNuke_info", // anti-submarine weapons
    };

    private static readonly MethodInfo All = AccessTools.Method(typeof(Resources), nameof(Resources.FindObjectsOfTypeAll), Type.EmptyTypes)
        .MakeGenericMethod(typeof(WeaponInfo));

    private static string problem;

    // Replaced by the check, which runs without Unity.
    internal static Func<WeaponInfo, string> nameOf = weapon => weapon.name;

    /// <summary>Returns what is missing in the pack, or null when everything was found.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        problem = null;
        foreach ((string type, string name) in new[] { ("Akula941.Weapons", "Prepare"), ("Akula941.AswWeapons", "RegisterAll") })
        {
            Type owner = mod.GetType(type);
            MethodInfo method = owner == null ? null : AccessTools.Method(owner, name, new[] { typeof(Encyclopedia) });
            if (method == null) return $"no {type}.{name}";
            harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Donors), nameof(LookInTheGame)));
        }
        return problem;
    }

    private static IEnumerable<CodeInstruction> LookInTheGame(IEnumerable<CodeInstruction> code, MethodBase original)
    {
        List<CodeInstruction> lines = code.ToList();
        if (lines.Count(line => line.Calls(All)) != 1) problem = $"{original.DeclaringType}.{original.Name} looks for weapons in another way";
        return lines.MethodReplacer(All, AccessTools.Method(typeof(Donors), nameof(FromTheGame)));
    }

    private static WeaponInfo[] FromTheGame() => Pick(Resources.FindObjectsOfTypeAll<WeaponInfo>());

    /// <summary>When a game update has renamed them, the pack chooses for itself as before.</summary>
    internal static WeaponInfo[] Pick(WeaponInfo[] all)
    {
        WeaponInfo[] own = all.Where(weapon => Names.Contains(nameOf(weapon))).ToArray();
        int found = own.Select(nameOf).Distinct().Count();
        if (found == Names.Count) return own;
        Plugin.Log?.LogWarning($"Only {found} of the game's {Names.Count} weapons are there that the Submarine Pack copies, so it may copy other mods' weapons");
        return all;
    }
}
