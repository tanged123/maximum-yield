using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace FarHorizon;

/// <summary>
/// The game draws nothing beyond 80 km. From very high up, only its haze hides where the sea is cut off. Client Effects &amp;
/// Weather thins that haze above 12 km, so the sea ends in a straight edge. This keeps the game's own haze up there.
/// </summary>
[BepInPlugin("tanged123.farhorizon", "Far Horizon", "1.0.0")]
[BepInDependency("aaron.boscali.weather-unified")]
public sealed class Plugin : BaseUnityPlugin
{
    private void Awake()
    {
        ConfigEntry<bool> on = Config.Bind("Horizon", "Keep the haze at great height", true,
            "Hides the straight edge of the sea when seen from very high up. Nothing changes below 12 km. Applies at once.");
        try
        {
            Haze.Install(new Harmony("tanged123.farhorizon"), () => on.Value);
        }
        catch (Exception e)
        {
            Logger.LogWarning("The edge of the sea stays visible from very high up. " + e.Message);
        }
    }
}
