using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace LivelierSea;

/// <summary>
/// Client Effects &amp; Weather already draws waves, foam and the sky's reflection on the graphics card, but in light wind, which
/// is most of the time, it keeps nearly all of that turned down. This turns it up. Nothing is drawn that wasn't drawn before.
/// </summary>
[BepInPlugin("tanged123.liveliersea", "Livelier Sea", "1.0.0")]
[BepInDependency(WeatherGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string WeatherGuid = "aaron.boscali.weather-unified";

    internal static ManualLogSource Log;

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> on = Config.Bind("Sea", "Livelier Sea", true,
            "Foam, waves and darker water in light wind too. Off gives back the sea as Client Effects & Weather makes it. Applies at once.");
        ConfigEntry<float> foam = Config.Bind("Sea", "Foam", 0.3f, new ConfigDescription(
            "How much of the sea carries foam. 0 leaves the foam to the wind.", new AcceptableValueRange<float>(0f, 0.5f)));
        ConfigEntry<float> waves = Config.Bind("Sea", "Least wind for waves", 8f, new ConfigDescription(
            "The waves are at least as high as this wind (m/s) makes them: 3.5 gives 0.7 m, 8 gives 1.5 m, 12 gives about 3 m. Only the picture changes: ships, aircraft and missiles go by a flat sea.",
            new AcceptableValueRange<float>(0f, 14f)));
        ConfigEntry<bool> dark = Config.Bind("Sea", "Darker water", true, "Deep blue instead of light blue, so that foam and waves stand out.");
        try
        {
            Sea.Install(new Harmony("tanged123.liveliersea"), () => new Look(on.Value, foam.Value, waves.Value, dark.Value));
        }
        catch (Exception e)
        {
            Log.LogWarning("The sea stays as it is. " + e.Message);
        }
    }
}

/// <summary>What the settings ask for.</summary>
internal readonly struct Look
{
    internal readonly bool On, Dark;
    internal readonly float Foam, LeastWind;

    internal Look(bool on, float foam, float leastWind, bool dark)
    {
        On = on;
        Foam = foam;
        LeastWind = leastWind;
        Dark = dark;
    }
}
