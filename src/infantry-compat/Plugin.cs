using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

namespace InfantryCompat;

/// <summary>
/// Makes the mod NO Infantry fit beside the rest of the pack, without touching its files.
/// <see cref="NearMisses"/> keeps it from stopping two other mods at the start, <see cref="OwnScreens"/> leaves out its own
/// menus and messages, and <see cref="Aircraft"/> keeps squads out of aircraft for now. The deck crews that the mod puts on
/// ships are left out too, so that a trial measures squads and nothing else.
/// </summary>
/// <remarks>
/// The GUID matters. BepInEx starts plugins in the order of their GUIDs and pulls a plugin's dependencies ahead of it. So
/// this one runs right after NO Infantry and before the mods that <see cref="NearMisses"/> is about, whose GUIDs start with
/// "local.". A GUID like those of our other plugins would run too late.
/// </remarks>
[BepInPlugin("compat.infantry", "Infantry Compat", "0.1.0")]
[BepInDependency(InfantryGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string InfantryGuid = "leo.no.infantry";

    internal static ManualLogSource Log { get; private set; }

    private Harmony harmony;
    private Assembly infantry;

    private void Awake()
    {
        Log = Logger;
        if (!Chainloader.PluginInfos.TryGetValue(InfantryGuid, out PluginInfo mod) || mod.Instance == null)
        {
            Logger.LogInfo("NO Infantry is not installed; nothing to do");
            return;
        }
        infantry = mod.Instance.GetType().Assembly;
        harmony = new Harmony(Info.Metadata.GUID);
        Try("the Aigaion and the Little Owl may not start", () => NearMisses.TakeOut(harmony, infantry));
        Try("its own menus or messages may show", () => OwnScreens.LeaveOut(harmony, infantry));
        Try("ships with a flight deck have a crew on it", () => Patching.Remove(harmony, Patching.Type(infantry, "DeckCrewAttach")));
        Try("aircraft may offer squads as cargo", () => Aircraft.KeepSquadsOut(harmony, infantry));
    }

    /// <summary>Every plugin has started by now.</summary>
    private void Start()
    {
        if (infantry != null) Try("soldiers don't react to near misses", () => NearMisses.PutBack(harmony, infantry));
    }

    /// <summary>A later version of the mod may lack what a part needs. That part is then left out and the rest still works.</summary>
    private void Try(string effect, Action install)
    {
        try
        {
            install();
        }
        catch (Exception e)
        {
            Logger.LogWarning($"This version of NO Infantry is different, so {effect}: {e.Message}");
        }
    }
}
