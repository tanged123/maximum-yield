using System;
using BepInEx.Bootstrap;
using Blueprinter;
using HarmonyLib;

namespace StartupNotices;

/// <summary>
/// Blueprinter compares the game version each mod was built for with the running one. Ace Combat Reloads adds
/// its own name to the game version ("0.35.4_acecombatreloads-v1.3"), which Blueprinter cannot read as a version,
/// so it reports every mod as outdated. Here the check gets the plain version.
///
/// Mods that really are outdated, but that one of our plugins makes work, are taken off the list afterwards.
/// </summary>
internal static class OutdatedCheck
{
    /// <summary>An outdated mod that works on <see cref="TestedGame"/> while the plugin <c>Helper</c> is loaded.</summary>
    private readonly struct Covered
    {
        internal readonly string Name, Version, Helper;

        internal Covered(string name, string version, string helper) => (Name, Version, Helper) = (name, version, helper);
    }

    // A new version of a mod, or a new game version, has to be checked again, so it is reported again.
    private static readonly Version TestedGame = new(0, 35);

    private static readonly Covered[] CoveredMods =
    {
        new("1509_PalaFighter1", "1.0.2", "tanged123.legacymodcompat"),
        new("PhoenixShipPack", "0.2.1", "tanged123.legacymodcompat"),
        new("FQ-106", "2.4.0", "tanged123.legacymodcompat"),
        new("A-10E Thunderbolt II", "1.0.0", "tanged123.legacymodcompat"),
        new("AH-31 Kukri", "1.1.1", "tanged123.legacymodcompat"),
        new("MiG-21", "1.0.1", "tanged123.legacymodcompat"),
        new("Su25_Frogfoot", "0.1.0", "tanged123.legacymodcompat"),
        new("PWMK1", "0.0.4", "tanged123.legacymodcompat"),
        new("Multi-Missile RawFear", "1.5.0", "tanged123.legacymodcompat"),
        new("General's GroundEx1", "1.0.1", "tanged123.legacymodcompat"),
        new("J-36 Yulong", "0.0.17", "tanged123.erogecompat"),
    };

    internal static Func<string, bool> IsLoaded = guid => Chainloader.PluginInfos.ContainsKey(guid);

    internal static void Install(Harmony harmony)
    {
        var check = AccessTools.Method(typeof(BundleRegistry), "CheckOutdatedMods")
            ?? throw new MissingMethodException("BundleRegistry.CheckOutdatedMods");
        // First, because JF17_Compat035 copies the game version into its own mod's manifest at the same point.
        harmony.Patch(check,
            prefix: new HarmonyMethod(typeof(OutdatedCheck), nameof(ReadPlainVersion)) { priority = Priority.First },
            postfix: new HarmonyMethod(typeof(OutdatedCheck), nameof(RemoveCovered)));
    }

    // Blueprinter uses GameVersion for this check only.
    private static void ReadPlainVersion() =>
        Blueprinter.Plugin.Instance.GameVersion = PlainVersion(Blueprinter.Plugin.Instance.GameVersion);

    internal static string PlainVersion(string version)
    {
        var end = version.IndexOf('_');
        return end < 0 ? version : version.Substring(0, end);
    }

    private static void RemoveCovered(BundleRegistry __instance)
    {
        if (!Version.TryParse(Blueprinter.Plugin.Instance.GameVersion, out var game)
            || game.Major != TestedGame.Major || game.Minor != TestedGame.Minor)
            return;

        foreach (var mod in CoveredMods)
        {
            // Blueprinter's own format: name, two spaces, version.
            if (IsLoaded(mod.Helper) && __instance.OutdatedMods.Remove($"{mod.Name}  {mod.Version}"))
                Plugin.Log.LogInfo($"{mod.Name} {mod.Version} is an older build that {mod.Helper} makes work. Not reported.");
        }
    }
}
