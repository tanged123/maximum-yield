using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace FarHorizon;

/// <summary>
/// What the player sees in the distance. The game draws nothing beyond 80 km, and from very high up only its haze hides where the
/// sea is cut off: this keeps that haze, which Client Effects &amp; Weather thins above 12 km. It also draws forests three times
/// as far as the game does.
/// </summary>
[BepInPlugin("tanged123.farhorizon", "Far Horizon", "1.1.0")]
[BepInDependency("aaron.boscali.weather-unified")]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> haze = Config.Bind("Horizon", "Keep the haze at great height", true,
            "Hides the straight edge of the sea when seen from very high up. Nothing changes below 12 km. Applies at once.");
        ConfigEntry<bool> forests = Config.Bind("Forests", "Far forests", true,
            "Draws trees three times as far as the game does, the distant ones as small pictures. Applies at once.");
        var harmony = new Harmony("tanged123.farhorizon");
        Install("The edge of the sea stays visible from very high up. ", () => Haze.Install(harmony, () => haze.Value));
        Install("Trees end where the game ends them. ", () => Forests.Patches.Install(harmony, () => forests.Value));
    }

    private void Install(string otherwise, Action part)
    {
        try { part(); }
        catch (Exception e) { Logger.LogWarning(otherwise + e.Message); }
    }
}
