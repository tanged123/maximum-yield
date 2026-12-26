using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace VanillaWeapons;

/// <summary>Finds and removes what another mod patched into the game.</summary>
internal static class ModPatches
{
    internal static Type TypeIn(Assembly mod, string name) =>
        mod.GetType(name) ?? throw new MissingMemberException($"{name} is gone");

    internal static MethodInfo MethodIn(Assembly mod, string type, string name) =>
        AccessTools.DeclaredMethod(TypeIn(mod, type), name) ?? throw new MissingMemberException($"{type}.{name} is gone");

    /// <summary>
    /// Removes the patches that these classes put on the game's methods. All of them are looked up before the first is
    /// removed, so a mod is changed completely or not at all.
    /// </summary>
    internal static void Remove(Harmony harmony, Assembly mod, params (MethodBase Game, string PatchClass)[] patches) =>
        Remove(harmony, patches.Select(p =>
        {
            Type type = TypeIn(mod, p.PatchClass);
            return (p.Game, p.PatchClass, (Func<MethodInfo, bool>)(m => m.DeclaringType == type));
        }));

    /// <summary>The same for a mod that keeps all its patches in one class, so they go by the name of the method.</summary>
    internal static void RemoveFrom(Harmony harmony, Assembly mod, string patchClass, params (MethodBase Game, string Method)[] patches)
    {
        Type type = TypeIn(mod, patchClass);
        Remove(harmony, patches.Select(p => (p.Game, p.Method, (Func<MethodInfo, bool>)(m => m.DeclaringType == type && m.Name == p.Method))));
    }

    private static void Remove(Harmony harmony, IEnumerable<(MethodBase Game, string Name, Func<MethodInfo, bool> IsIt)> patches)
    {
        var found = new List<(MethodBase Game, MethodInfo Patch)>();
        foreach ((MethodBase game, string name, Func<MethodInfo, bool> isIt) in patches)
        {
            Patches all = game == null ? null : Harmony.GetPatchInfo(game);
            MethodInfo[] own = all == null ? Array.Empty<MethodInfo>()
                : all.Prefixes.Concat(all.Postfixes).Concat(all.Transpilers).Concat(all.Finalizers)
                    .Select(p => p.PatchMethod).Where(isIt).ToArray();
            if (own.Length == 0) throw new MissingMemberException($"{name} no longer patches {game?.Name ?? "the method it did"}");
            found.AddRange(own.Select(m => (game, m)));
        }
        foreach ((MethodBase game, MethodInfo patch) in found) harmony.Unpatch(game, patch);
    }
}
