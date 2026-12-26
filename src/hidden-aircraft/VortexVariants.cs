using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace HiddenAircraft;

/// <summary>
/// The Vortex mod builds all its variants at every start, also those that its own "Variants" settings hide. The hidden
/// ones cost about three seconds and up to 0.8 GB, most of it for the FS-20T. This leaves out building those that no
/// other variant is made from. The FS-20A is always built, because the FS-20E is made from it.
/// </summary>
internal static class VortexVariants
{
    private const string Space = "Japensou.NuclearOption.VortexConventional.";

    // Key, and the method that builds the variant. The mod stores what the last four return, and goes on without the
    // variant when that is null.
    private static readonly (string Key, string Type, string Method)[] Steps =
    {
        ("JP_FS20_T", Space + "VortexConventionalPlugin", "RegisterT"),
        ("JP_FS20_NA", Space + "VortexConventionalPlugin", "RegisterNA"),
        ("JP_FS20_CHS", Space + "Fs20CHSAirframe", "Register"),
        ("JP_FS20_AHS", Space + "Fs20AHSAirframe", "Register"),
        ("JP_FQ20_A", Space + "Fq20Airframe", "Register"),
        ("JP_FS20_EX", "Fs20EPlugin", "RegisterEx"),
    };

    private static readonly Dictionary<MethodBase, string> keys = new Dictionary<MethodBase, string>();
    private static readonly SortedSet<string> skipped = new SortedSet<string>(StringComparer.Ordinal);
    private static Func<string, bool> shown;
    private static Action<string> log = _ => { };

    /// <summary>The variants that were left out in this run, always in the same order.</summary>
    internal static IReadOnlyCollection<string> Skipped => skipped;

    internal static bool IsSkipped(string key) => skipped.Contains(key);

    /// <summary>Returns what went wrong, or null when it worked or the mod isn't installed.</summary>
    internal static string Install(Harmony harmony, Action<string> write)
    {
        Assembly mod = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "VortexConventional");
        if (mod == null) return null;
        MethodInfo enabled = AccessTools.DeclaredMethod(mod.GetType(Space + "Fs20VariantPolicy"), "Enabled", new[] { typeof(ushort), typeof(string) });
        MethodInfo mask = AccessTools.PropertyGetter(mod.GetType(Space + "Fs20VariantAvailability"), "LocalMask");
        if (enabled == null || mask == null) return "its variant settings have changed, so hidden variants are still built";
        var methods = Steps.Select(step => (step.Key, Method: AccessTools.DeclaredMethod(mod.GetType(step.Type), step.Method))).ToArray();
        if (methods.Any(step => step.Method == null)) return "the way it builds its variants has changed, so hidden ones are still built";

        log = write;
        shown = key => (bool)enabled.Invoke(null, new[] { mask.Invoke(null, null), key });
        foreach (var (key, method) in methods)
        {
            keys[method] = key;
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(VortexVariants), nameof(BeforeBuild)) { priority = Priority.First });
        }
        return VortexMultiplayer.Install(harmony, mod);
    }

    private static bool BeforeBuild(MethodBase __originalMethod)
    {
        string key = keys[__originalMethod];
        if (shown(key)) return true;
        skipped.Add(key);
        log($"{key} is hidden in the Vortex settings, so it is not built.");
        return false;
    }
}
