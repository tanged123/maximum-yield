using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;

namespace HiddenAircraft;

/// <summary>
/// The Vortex mod only starts multiplayer when all its variants are there, and only lets players meet whose fingerprints
/// match. A fingerprint covers every aircraft, weapon and mod with its version. Here a variant that was left out no longer
/// stops it, and the names of the ones left out go into the fingerprint, so only players who left out the same can meet.
/// </summary>
internal static class VortexMultiplayer
{
    private const string Space = "JpT.NuclearOption.VortexConventional.";

    /// <summary>What Vortex 0.8.2.6 asks for: eight variants, the SR-116 when its own plugin is installed, and four weapons.</summary>
    private const int VariantsAskedFor = 9, WeaponsAskedFor = 4;

    /// <summary>Returns what went wrong, or null. When something did, the Vortex mod's own check is as it was.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        MethodInfo create = AccessTools.DeclaredMethod(mod.GetType(Space + "Fs20NetworkSignature"), "Create");
        MethodInfo include = AccessTools.DeclaredMethod(mod.GetType("Fs20ENetwork"), "IncludeAircraftContract", new[] { typeof(byte[]), typeof(string), typeof(int) });
        MethodInfo refuse = AccessTools.DeclaredMethod(mod.GetType(Space + "Fs20Multiplayer"), "ShowCheckFailure", new[] { typeof(int), typeof(string) });
        if (create == null || include == null || refuse == null) return "multiplayer needs Skip Hidden Variants off, as the mod's multiplayer check has changed";

        HarmonyMethod Mine(string name) => new HarmonyMethod(typeof(VortexMultiplayer), name);
        // First the explanations, so that they are there even if the rest doesn't fit.
        harmony.Patch(create, finalizer: Mine(nameof(Explain)));
        harmony.Patch(refuse, prefix: Mine(nameof(ExplainMismatch)));
        try { harmony.Patch(create, transpiler: Mine(nameof(AllowSkipped)), postfix: Mine(nameof(AddSkipped))); }
        catch (Exception e) { return "multiplayer needs Skip Hidden Variants off: " + (e.InnerException ?? e).Message; }
        harmony.Patch(include, prefix: Mine(nameof(LeaveOut)));
        return null;
    }

    private static IEnumerable<CodeInstruction> AllowSkipped(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = instructions.ToList();
        int Replace(Type asked, string mine)
        {
            MethodInfo contains = AccessTools.Method(asked, "ContainsKey");
            CodeInstruction[] calls = code.Where(instruction => instruction.Calls(contains)).ToArray();
            foreach (CodeInstruction call in calls)
            {
                call.opcode = OpCodes.Call;
                call.operand = AccessTools.Method(typeof(VortexMultiplayer), mine);
            }
            return calls.Length;
        }
        int variants = Replace(typeof(Dictionary<string, UnitDefinition>), nameof(ThereOrSkipped));
        int weapons = Replace(typeof(Dictionary<string, WeaponMount>), nameof(WeaponThereOrSkipped));
        if (variants != VariantsAskedFor || weapons != WeaponsAskedFor)
            throw new InvalidOperationException($"it asks for {variants} variants and {weapons} weapons, not {VariantsAskedFor} and {WeaponsAskedFor}");
        return code;
    }

    private static bool ThereOrSkipped(Dictionary<string, UnitDefinition> units, string key) => units.ContainsKey(key) || VortexVariants.IsSkipped(key);

    /// <summary>
    /// The FQ-20AN's bombs, whose keys begin with its key, are missing when it was left out, and also when Modpack Balance
    /// gives it one of the game's bombs instead. The fingerprint covers all weapons, so everyone still needs the same ones.
    /// </summary>
    private static bool WeaponThereOrSkipped(Dictionary<string, WeaponMount> weapons, string key) =>
        weapons.ContainsKey(key) || key.StartsWith(VortexVariants.NuclearDrone + "_", StringComparison.Ordinal);

    /// <summary>The FS-20EX has a part of its own in the fingerprint, which can't be made without it.</summary>
    private static bool LeaveOut(byte[] __0, string __1, ref byte[] __result)
    {
        if (!VortexVariants.IsSkipped(__1)) return true;
        __result = __0;
        return false;
    }

    private static void AddSkipped(ref byte[] __result)
    {
        if (__result == null || VortexVariants.Skipped.Count == 0) return;
        byte[] names = Encoding.UTF8.GetBytes("variants left out:" + string.Join(",", VortexVariants.Skipped));
        using SHA256 hash = SHA256.Create();
        __result = hash.ComputeHash(__result.Concat(names).ToArray());
    }

    /// <summary>The Vortex mod shows this message in a box when hosting or joining fails.</summary>
    private static Exception Explain(Exception __exception) =>
        __exception == null || VortexVariants.Skipped.Count == 0 ? __exception : new InvalidOperationException(
            __exception.Message + "\nThis pack doesn't load the FS-20 variants you have hidden. If that is the reason, turn off \"Skip Hidden Variants\" "
            + "in the Hidden Aircraft settings, restart the game and try again.", __exception);

    private static void ExplainMismatch(ref string __1)
    {
        if (VortexVariants.Skipped.Count > 0)
            __1 += "\nThis pack doesn't load the FS-20 variants you have hidden. The host and every player need the same ones hidden and the same "
                + "\"Skip Hidden Variants\" in the Hidden Aircraft settings. Restart the game after changing it.";
    }
}
