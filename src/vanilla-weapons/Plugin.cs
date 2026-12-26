using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace VanillaWeapons;

/// <summary>
/// Makes ordinary modded weapons aim, guide, show and explode like the game's own. It takes away what a mod added on top of the
/// game's rules and leaves the mod's files as their author made them.
/// </summary>
[BepInPlugin("tanged123.vanillaweapons", "Vanilla Weapons", "1.2.0")]
// These have to patch the game first, so that there is something to take away.
[BepInDependency(Mig29, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Mig29Smt, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(ErogeWeapons, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Su35S, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Mig29 = "iornman.mig29.instruments";
    internal const string Mig29Smt = "iornman.mig29smt.instruments";
    internal const string ErogeWeapons = "com.erogeweaponpack.additional";
    internal const string Su35S = "com.no.su35s.flanker";

    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        bool sights = Setting("MiG-29 Sights", "The MiG-29s use the game's own weapon display: no messages about their missiles, no extra gunsight ring, bomb mark or helmet sight, and no BEAM message.");
        bool chaff = Setting("MiG-29 Chaff And R-27R", "Chaff from the MiG-29s and an R-27R fired without a target follow the game's own rules.");
        bool radar = Setting("Semi-Active Missiles", "The Eroge pack's R-27R, R-27ER, R-24R, AIM-7M, PL-11 and Sedjeel follow the game's own rule for semi-active missiles. Without this they only launch at, and only follow, the first selected target inside the radar's cone.");
        bool jamming = Setting("Su-35S R-27ER", "The Su-35S's R-27ER can be jammed like the game's own semi-active missiles. Without this it turns towards the jammer and keeps its lock.");
        bool flares = Setting("Su-35S Flares", "Flares from the Su-35S work as well as any other aircraft's.");
        bool explosions = Setting("Explosions", "Modded warheads go off with the game's own explosion for their size. Superweapons, large nuclear weapons and napalm keep theirs.");

        var harmony = new Harmony(Info.Metadata.GUID);
        foreach (string id in new[] { Mig29, Mig29Smt })
        {
            if (sights) Change(id, "weapon display", mod => MigWeapons.UseGameSights(harmony, mod));
            if (chaff) Change(id, "chaff and R-27R", mod => MigWeapons.UseGameChaff(harmony, mod));
        }
        if (radar) Change(ErogeWeapons, "semi-active missiles", mod => SemiActive.UseGameRules(harmony, mod));
        if (jamming) Change(Su35S, "jamming of the R-27ER", mod => FlankerWeapons.UseGameJamming(harmony, mod));
        if (flares) Change(Su35S, "flares", mod => FlankerWeapons.UseGameFlares(harmony, mod));
        if (explosions) Explosions.Install(harmony);
    }

    private bool Setting(string name, string text) => Config.Bind("Vanilla Weapons", name, true, text + " Needs a restart.").Value;

    /// <summary>A mod that is missing is skipped. One that changed too much keeps its own ways and says so in the log.</summary>
    private static void Change(string id, string what, Action<Assembly> change)
    {
        if (!Chainloader.PluginInfos.TryGetValue(id, out PluginInfo mod) || mod.Instance == null) return;
        try
        {
            change(mod.Instance.GetType().Assembly);
            Log.LogInfo($"{mod.Metadata.Name} {mod.Metadata.Version}: the game's own {what}");
        }
        catch (Exception e) { Log.LogError($"{mod.Metadata.Name} {mod.Metadata.Version} keeps its own {what}, look for a new version of this plugin: {e.Message}"); }
    }
}
