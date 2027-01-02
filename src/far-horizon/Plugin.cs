using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace FarHorizon;

/// <summary>
/// What the player sees in the distance. The game draws nothing beyond 80 km, and from high up only its haze hides where the sea is cut
/// off. This draws the sea on to 180 km and keeps the haze, which Client Effects &amp; Weather and Dawn thin above 12 km. It also draws
/// forests three times as far as the game does, softens the condensation trails of Client Effects &amp; Weather, makes nights
/// glow less and hide less, and puts the storms' lightning inside the clouds.
/// </summary>
[BepInPlugin("tanged123.farhorizon", "Far Horizon", "1.4.2")]
[BepInDependency("aaron.boscali.weather-unified")]
[BepInDependency(Dawn, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string Dawn = "com.dawnvisualpack.environment";

    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        ConfigEntry<bool> haze = Config.Bind("Horizon", "Keep the haze at great height", true,
            "Hides the straight edge of the sea when seen from very high up. Nothing changes below 12 km. Applies at once.");
        ConfigEntry<bool> sea = Config.Bind("Horizon", "Draw the sea to the horizon", true,
            "The sea reaches 180 km instead of 80 km, so no straight edge shows from high up. Applies at once.");
        ConfigEntry<bool> forests = Config.Bind("Forests", "Far forests", true,
            "Draws trees three times as far as the game does, the distant ones as small pictures. Applies at once.");
        ConfigEntry<bool> contrails = Config.Bind("Contrails", "Soft contrails", true,
            "Condensation trails spread and fade with age instead of staying hard white lines. Applies to new trails.");
        ConfigEntry<float> glow = Config.Bind("Nights", "Night glow", .4f, new ConfigDescription(
            "How strongly lights, flames and screens glow at night. 1 is the game's own, which is six times the day's. 0 is as by day. Applies at once.",
            new AcceptableValueRange<float>(0f, 1f)));
        ConfigEntry<bool> nights = Config.Bind("Nights", "Clearer storm nights", true,
            "Thinner and less black haze in storms at night, so that fires and flames show from farther away. Days stay as they are. Applies at once.");
        ConfigEntry<bool> lightning = Config.Bind("Storms", "Lightning inside the clouds", true,
            "Flashes flicker through parts of the clouds instead of lighting up the whole sky as one white ball. Applies to the next flash.");
        var harmony = new Harmony("tanged123.farhorizon");
        Install("The edge of the sea stays visible from very high up. ", () => Haze.Install(harmony, Haze.ClientEffects, () => haze.Value));
        if (Chainloader.PluginInfos.ContainsKey(Dawn))
            Install("With Dawn the edge of the sea stays visible from very high up. ", () => Haze.Install(harmony, Haze.Dawn, () => haze.Value));
        Install("The sea ends at 80 km. ", () =>
        {
            Sea.Install(harmony, () => sea.Value);
            sea.SettingChanged += (_, _) => Sea.Refresh();
            Logger.LogInfo("Sea: drawn to 180 km");
        });
        Install("Trees end where the game ends them. ", () => Forests.Patches.Install(harmony, () => forests.Value));
        Install("Lights glow at night as the game has them. ", () => Nights.InstallGlow(harmony, () => glow.Value));
        Install("Storm nights keep the game's haze. ", () =>
        {
            Nights.InstallHaze(harmony, () => nights.Value);
            Logger.LogInfo("Nights: less glow, thinner storm haze");
        });
        if (Chainloader.PluginInfos.ContainsKey(Dawn))
            Install("Storm nights keep Dawn's haze. ", () => Nights.InstallDawn(harmony, () => nights.Value));
        Install("Lightning stays as the game has it. ", () =>
        {
            Storms.Install(harmony, () => lightning.Value);
            Logger.LogInfo("Lightning: flickers inside the clouds");
        });
        if (Chainloader.PluginInfos.ContainsKey(Dawn))
            Install("Dawn's storms have thunder without light in the clouds. ", () => Storms.InstallDawn(harmony, () => lightning.Value));
        Install("Contrails keep their hard edges. ", () => Contrails.Install(harmony, () => contrails.Value));
    }

    private void Install(string otherwise, Action part)
    {
        try { part(); }
        catch (Exception e) { Logger.LogWarning(otherwise + e.Message); }
    }
}
