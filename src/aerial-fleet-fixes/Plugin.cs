using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace AerialFleetFixes;

/// <summary>
/// For the flying ships of the Macmillan superplanes, by yamato2199: makes the two escorts as hard to bring down as they look, and lets every
/// aircraft that fits start from the Aigaion, whose launch hall is lit. The author's files stay untouched.
/// </summary>
[BepInPlugin("tanged123.aerialfleetfixes", "Aerial Fleet Fixes", "1.1.2")]
[BepInDependency(Carrier, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Escorts, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string Carrier = "local.p1112.aigaion", Escorts = "local.aerialfleet.escorts";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<float> toughness = Config.Bind("Escorts", "Toughness", Toughness.Default, new ConfigDescription(
            "How many times more damage the hull and wings of Kottos and Gyges take before they fail. 1 = as their author made them. Restart to apply.",
            new AcceptableValueRange<float>(1f, 10f)));
        var harmony = new Harmony(Info.Metadata.GUID);
        Try(Escorts, $"Kottos and Gyges take {toughness.Value:0.#} times the damage", mod => Toughness.Install(harmony, mod, toughness.Value));
        Try(Carrier, "every aircraft that fits starts from the Aigaion", _ => Deck.Install(harmony));
        Try(Carrier, "the lamps in the Aigaion's launch hall light it", mod => HallLights.Install(harmony, mod));
    }

    /// <summary>A part that fails leaves the other alone.</summary>
    private static void Try(string mod, string what, Action<Assembly> install)
    {
        if (!Chainloader.PluginInfos.TryGetValue(mod, out PluginInfo info) || info.Instance == null)
        {
            Log.LogInfo($"Not needed: {what}. {mod} isn't loaded.");
            return;
        }
        try
        {
            install(info.Instance.GetType().Assembly);
            Log.LogInfo($"On: {what}.");
        }
        catch (Exception e)
        {
            Log.LogError($"Off: {what}. This version of the Aerial Fleet may be a different one: {e}");
        }
    }
}
