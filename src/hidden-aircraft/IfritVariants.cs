using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace HiddenAircraft;

/// <summary>
/// The Ifrit mod builds all its variants at every start, also those that its own "Variants" settings hide. This leaves out
/// the hidden ones. Each variant is made from the game's own KR-67, so none needs another, except the KR-67Z: the mod only
/// builds it after the KR-67NG.
/// </summary>
internal static class IfritVariants
{
    private const string Space = "Japensou.NuclearOption.Kr67Family.";
    private const string Tailless = "JP_KR67_NGAD", Scramjet = "JP_KR67_Z", Unmanned = "JP_KR67_U", ForwardSwept = "JP_KR67_EKT", TwoSeatDelta = "JP_KRB67_B";

    private static Func<string, bool> shown;
    private static Action<string> log = _ => { };

    /// <summary>Returns what went wrong, or null when it worked or the mod isn't installed.</summary>
    internal static string Install(Harmony harmony, Action<string> write)
    {
        Assembly family = Find("Kr67Ngad"), delta = Find("Krb67a"), unmanned = Find("Kr67U");
        if (family == null || delta == null || unmanned == null) return null;

        Type settings = family.GetType(Space + "IfritVariants");
        var keys = AccessTools.DeclaredField(settings, "Keys")?.GetValue(null) as string[];
        FieldInfo options = AccessTools.DeclaredField(settings, "Options");
        if (keys == null || options?.FieldType != typeof(ConfigEntry<bool>[]) || new[] { Tailless, Scramjet, Unmanned, ForwardSwept, TwoSeatDelta }.Except(keys).Any())
            return "its variant settings have changed, so hidden variants are still built";

        Type[] list = { typeof(Encyclopedia) };
        MethodInfo tailless = AccessTools.DeclaredMethod(family.GetType(Space + "Kr67NgadPlugin"), "Register", list);
        MethodInfo scramjet = AccessTools.DeclaredMethod(family.GetType(Space + "Kr67Z"), "Register", new[] { typeof(Encyclopedia), typeof(AircraftDefinition) });
        MethodInfo remote = AccessTools.DeclaredMethod(unmanned.GetType(Space + "Kr67UPlugin"), "Register", list);
        MethodInfo others = AccessTools.DeclaredMethod(delta.GetType(Space + "Krb67aPlugin"), "RegisterVariant", new[] { typeof(Encyclopedia), typeof(bool), typeof(bool), typeof(bool) });
        if (tailless == null || scramjet == null || remote == null || others == null || others.ReturnType != typeof(AircraftDefinition))
            return "the way it builds its variants has changed, so hidden ones are still built";

        log = write;
        shown = key => (options.GetValue(null) as ConfigEntry<bool>[])?[Array.IndexOf(keys, key)]?.Value ?? true;
        void Before(MethodInfo method, string prefix) =>
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(IfritVariants), prefix) { priority = Priority.First });
        Before(tailless, nameof(BeforeTailless));
        Before(scramjet, nameof(BeforeScramjet));
        Before(remote, nameof(BeforeUnmanned));
        Before(others, nameof(BeforeOthers));
        return null;
    }

    private static Assembly Find(string name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == name);

    private static bool Build(string key)
    {
        if (shown(key)) return true;
        log($"{key} is hidden in the Ifrit settings, so it is not built.");
        return false;
    }

    // Without the KR-67NG the mod never gets to the KR-67Z, so it is only left out when both are hidden.
    private static bool BeforeTailless() => shown(Scramjet) || Build(Tailless);
    private static bool BeforeScramjet() => Build(Scramjet);
    private static bool BeforeUnmanned() => Build(Unmanned);

    /// <summary>
    /// One method builds the KRB-67A, KRB-67B, KR-67-X2 and KR-67EKT. The mod stores what it returns, and goes on without
    /// the variant when that is null. The KRB-67A stays, because the KRB-67B wears its paint, and so does the X2.
    /// </summary>
    private static bool BeforeOthers(bool twoSeats, bool experimental, bool ektVersion)
    {
        if (ektVersion) return Build(ForwardSwept);
        return !twoSeats || experimental || Build(TwoSeatDelta);
    }
}
