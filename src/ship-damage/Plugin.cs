using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace ShipDamage;

/// <summary>
/// Makes the ships of the Eroge Naval Collection take about as many heavy hits as vanilla, Aryx and ShipPack ships of
/// the same class, and makes the damage show where it was done. It changes that mod's damage code in memory; its files stay as the author made them.
/// </summary>
[BepInPlugin("tanged123.shipdamage", "Ship Damage", "1.1.0")]
[BepInDependency(NavalCollection, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string NavalCollection = "com.eroge.navalcollection";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        Settings.Bind(Config);
        if (!Chainloader.PluginInfos.TryGetValue(NavalCollection, out PluginInfo naval) || naval.Instance == null)
        {
            Logger.LogInfo("The Eroge Naval Collection is not loaded, so there is nothing to change.");
            return;
        }
        Install(new Harmony("tanged123.shipdamage"), naval.Instance.GetType().Assembly);
    }

    /// <summary>Installs each change on its own, so that an update of the naval mod can only break the one it touches.</summary>
    internal static void Install(Harmony harmony, Assembly naval)
    {
        Try("heavy hits", () => HeavyHits.Install(harmony, naval));
        Try("flagship armour", () => FlagshipArmour.Install(harmony, naval));
        Try("visible damage", () => VisibleDamage.Install(harmony, naval));
        Try("fires and lost weapons", () => BattleDamage.Install(harmony, naval));
    }

    private static void Try(string change, Action install)
    {
        try
        {
            install();
            Log?.LogInfo($"Installed: {change}.");
        }
        catch (Exception e)
        {
            Log?.LogError($"The naval mod's code has changed, so this is left out: {change}. {e}");
        }
    }
}

/// <summary>The settings, with the plugin's defaults for use before a config file is bound.</summary>
internal static class Settings
{
    private static ConfigEntry<bool> enabled, visibleDamage, flagshipArmour, localFires, weaponsBlownOff;
    private static ConfigEntry<float> carryThrough;
    private static ConfigEntry<int> mostFlyingPieces;

    internal static bool Enabled => enabled?.Value ?? true;
    internal static bool ShowDamage => Enabled && (visibleDamage?.Value ?? true);
    internal static bool ThinFlagships => Enabled && (flagshipArmour?.Value ?? true);
    internal static bool LocalFires => Enabled && (localFires?.Value ?? true);
    internal static bool WeaponsBlownOff => Enabled && (weaponsBlownOff?.Value ?? true);
    internal static int MostFlyingPieces => mostFlyingPieces?.Value ?? 12;
    internal static float CarryThrough => Enabled ? carryThrough?.Value ?? 0.5f : 0f;

    internal static void Bind(ConfigFile config)
    {
        enabled = config.Bind("Ship Damage", "Enabled", true,
            "Off = the Eroge ships take damage exactly as their author made them.");
        carryThrough = config.Bind("Ship Damage", "Carry Through", 0.5f, new ConfigDescription(
            "How much of a heavy hit's damage reaches the hull section once the compartment it struck is destroyed. " +
            "Higher = ships sink in fewer missiles. 0 = as the author made it.",
            new AcceptableValueRange<float>(0f, 1f)));
        flagshipArmour = config.Bind("Ship Damage", "Thinner Flagship Armour", true,
            "Yamato and Huaqing shipped with 4 to 5 times the blast protection of the other battleships. On = they are " +
            "still the toughest ships, but can be sunk. Applies to ships that appear after the change.");
        visibleDamage = config.Bind("Ship Damage", "Show Full Damage", true,
            "On = the hull looks as damaged as it is. Off = the author's version, which hides most of the damage.");
        localFires = config.Bind("Battle Damage", "Fires Where Hit", true,
            "On = smoke, fire and debris come from the place that was hit. Off = only from the middle of each hull section.");
        weaponsBlownOff = config.Bind("Battle Damage", "Weapons Blown Off", true,
            "On = guns and launchers on a destroyed part of the hull are blown overboard. They had stopped working anyway.");
        mostFlyingPieces = config.Bind("Battle Damage", "Most Flying Pieces", 12, new ConfigDescription(
            "How many blown-off weapons may be in the air at once, in the whole battle. Past that they just disappear in the blast.",
            new AcceptableValueRange<int>(0, 40)));
    }
}
