using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace UndertowCompat;

/// <summary>
/// Joins Undertow and the Submarine Pack, without touching either mod's files. Undertow brings the hunters (helicopter,
/// patrol plane, ships and their sonar) and the Submarine Pack the boats they hunt.
/// <see cref="AirOnly"/> leaves out what is for sailing a submarine yourself, <see cref="Boats"/> lets Undertow's sonar
/// hear the pack's boats, and <see cref="Weapons"/> lets each mod's weapons sink the other's boats. <see cref="Ocean"/>
/// lets Undertow's submarines dive under the mod Nuclear Ocean, and <see cref="Reloads"/> makes Undertow's weapons work with
/// reloads in flight.
/// </summary>
[BepInPlugin("tanged123.undertowcompat", "Undertow Compat", "1.2.0")]
[BepInDependency(UndertowGuid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(SubmarinePackGuid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Ocean.Guid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string UndertowGuid = "com.undertow.core";
    private const string SubmarinePackGuid = "ddsd.leviathan";

    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        if (!Installed(UndertowGuid))
        {
            Logger.LogInfo("Undertow is not installed; nothing to do");
            return;
        }
        var harmony = new Harmony(Info.Metadata.GUID);
        Try("Undertow's submarines can still be sailed", () => AirOnly.Install(harmony));
        Try("one reload in flight puts back all torpedoes, depth charges and sonobuoys", () => Reloads.Install(harmony));
        if (Installed(Ocean.Guid))
        {
            Assembly ocean = Chainloader.PluginInfos[Ocean.Guid].Instance.GetType().Assembly;
            Try("Nuclear Ocean sinks Undertow's submarines when they dive", () => Ocean.Install(harmony, ocean));
        }
        if (!Installed(SubmarinePackGuid)) return;
        Try("Undertow's sonar doesn't hear the Submarine Pack's boats", () => Boats.Install(harmony));
        Try("the two mods' weapons don't sink each other's boats", () => Weapons.Install(harmony));
    }

    private static bool Installed(string guid) => Chainloader.PluginInfos.TryGetValue(guid, out PluginInfo mod) && mod.Instance != null;

    /// <summary>A later version of a mod may lack what a part needs. That part is then left out and the rest still works.</summary>
    private void Try(string effect, Action install)
    {
        try
        {
            install();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"This version of Undertow, the Submarine Pack or Nuclear Ocean is different, so {effect}: {e.Message}");
        }
    }
}
