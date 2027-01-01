using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace Mk1Fixes;

/// <summary>
/// Makes Project Wingman's Mk.1 (aircraft.assassin1076.PWMk1) a superplane among the pack's others, without touching its
/// file. Its author made it overpowered on purpose. <see cref="Tuning"/> sets its numbers, <see cref="Railgun"/>,
/// <see cref="BurstMissiles"/>, <see cref="Defence"/> and <see cref="Hover"/> change what numbers can't, <see cref="Pack"/> takes out what
/// other aircraft would notice, <see cref="Model"/> gives it a new shape and paint, <see cref="Undercarriage"/> moves its wheels and doors, <see cref="Jets"/> has its flames, afterburners and lift jets, <see cref="Joints"/> holds
/// its hull together, and <see cref="Looks"/> tames its canopy and engine effects. <see cref="Skids"/> finishes the author's legs
/// for the case that the new model can't be used. The mod was built for game version 0.34: <c>patcher/</c> makes its engines load, and Legacy Mod Compat fills in what
/// its prefabs lack.
/// </summary>
[BepInPlugin(Guid, "Mk.1 Fixes", "1.3.5")]
[BepInDependency(ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.mk1fixes";
    internal const string Key = "PWMK1";
    private const string ModGuid = "aircraft.assassin1076.PWMk1";

    internal static ManualLogSource Log { get; private set; }
    internal static bool OwnDisplays { get; private set; }

    private void Awake()
    {
        Log = Logger;
        Assembly mod = Array.Find(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "PWMk1");
        if (mod == null)
        {
            Logger.LogInfo("The Mk.1 is not installed; nothing to do");
            return;
        }
        OwnDisplays = Config.Bind("HUD", "Own Displays", false,
            "Shows the Mk.1's own throttle, warnings, hover, target camera and radar warning displays on top of the usual HUD. "
            + "Takes effect after a restart.").Value;
        Defence.On = Config.Bind("Weapons", "BML-U Defends By Itself", true,
            "The BML-U fires at missiles that home in on your aircraft without being told to. Each salvo it opens counts as one of yours.").Value;
        string problem = Install(new Harmony(Guid), mod);
        if (problem == null)
        {
            Logger.LogInfo("Ready");
            Model.Prepare(Path.GetDirectoryName(Info.Location));
            Tuning.WaitForPacks();
        }
        else Logger.LogWarning($"This version of the Mk.1 is different ({problem}), so it keeps its own numbers and rules");
    }

    /// <summary>Returns what is missing in the mod, or null when everything was changed. It changes all or nothing.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        if (!EnginesLoad(mod)) return "its engines don't load, is Mk1Patcher.dll in BepInEx/patchers?";
        string problem = Tuning.Find(mod) ?? Railgun.Find(mod) ?? BurstMissiles.Find(mod) ?? Defence.Find(mod) ?? Hover.Find(mod) ?? Jets.Find(mod) ?? Pack.Find(mod) ?? Looks.Find(mod);
        if (problem != null) return problem;
        Tuning.Install(harmony);
        Railgun.Install(harmony);
        Jets.Install(harmony);
        BurstMissiles.Install(harmony);
        Hover.Install(harmony);
        Pack.Install(harmony);
        Looks.Install(harmony);
        Model.Install(harmony);
        Joints.Install(harmony);
        return null;
    }

    /// <summary>Whether .NET accepts the mod's engine class. <c>Mk1Patcher</c> makes it fit game version 0.35.</summary>
    private static bool EnginesLoad(Assembly mod)
    {
        try { return mod.GetType("PWMk1.PWTurbojet") != null; }
        catch (TypeLoadException) { return false; }
    }
}
