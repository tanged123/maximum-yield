using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HuntsmanFixes;

/// <summary>Small fixes for the FR-80 Huntsman (nukeops.huntsmen) that leave its author's file untouched.</summary>
[BepInPlugin("compat.huntsmanfixes", "Huntsman Fixes", "1.3.0")]
[BepInDependency("nukeops.huntsmen", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ConfigEntry<bool> WriteTelemetry;
    internal static ConfigEntry<float> MinCablePixels;
    internal static ConfigEntry<bool> FancyDecoy;
    internal static ConfigEntry<bool> PressAgainCuts;
    private static ManualLogSource log;

    private void Awake()
    {
        WriteTelemetry = Config.Bind("Log", "Write Huntsman telemetry", false,
            "Turn on to get the FR-80's SYS056 flight and missile lines back, for example to send a log to its author. Applies at once.");
        MinCablePixels = Config.Bind("ECHO Towed Decoy", "Minimum cable width", 1.5f,
            new ConfigDescription("Thinnest the decoy's tow cable is drawn, in screen pixels, so it shows as a solid line and not as dashes. 0 is the mod's own look.",
                new AcceptableValueRange<float>(0f, 5f)));
        FancyDecoy = Config.Bind("ECHO Towed Decoy", "Cooler decoy look", true,
            "Swaying steel cable and a flashing red light on the towed decoy. Looks only; the decoy works the same. Turn off for the mod's own look. Applies at once.");

        PressAgainCuts = Config.Bind("ECHO Towed Decoy", "Press again to cut", true,
            "With TOW selected, pressing the countermeasures key while the decoy is out cuts the line. Off: only Shift + the mod's own deploy key (Insert) cuts it. Applies at once.");

        log = Logger;
        Apply(new Harmony("compat.huntsmanfixes"), Logger);
    }

    internal static void Apply(Harmony harmony, ManualLogSource log)
    {
        // The telemetry methods only read state and write log lines, so skipping them changes nothing in flight.
        Patch("NukeOps.NX.Systems056", "Flight", prefix: nameof(ShouldWriteTelemetry));
        Patch("NukeOps.NX.Systems056", "Event", prefix: nameof(ShouldWriteTelemetry));
        Patch("NukeOps.NX.EchoDecoyDriver", "DrawLine", postfix: nameof(AfterDrawLine));
        Patch("NukeOps.NX.EchoStation", "Fire", prefix: nameof(TowCut.BeforeFire), owner: typeof(TowCut), prepare: TowCut.Prepare);

        void Patch(string typeName, string method, string prefix = null, string postfix = null, Type owner = null, Action prepare = null)
        {
            try
            {
                Type type = AccessTools.TypeByName(typeName);
                MethodInfo target = type == null ? null : AccessTools.DeclaredMethod(type, method);
                if (target == null)
                {
                    log.LogWarning($"{typeName}.{method} not found in this Huntsman version; that fix is off.");
                    return;
                }
                prepare?.Invoke();
                owner ??= typeof(Plugin);
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(owner, prefix),
                    postfix == null ? null : new HarmonyMethod(owner, postfix));
                log.LogInfo($"Patched {method}");
            }
            catch (Exception e)
            {
                log.LogWarning($"{typeName}.{method} could not be patched; that fix is off: {e.Message}");
            }
        }
    }

    private static bool ShouldWriteTelemetry() => WriteTelemetry.Value;

    private static void AfterDrawLine(LineRenderer ___cableLine, Vector3[] ___cablePts)
    {
        if (___cableLine == null || !___cableLine.enabled || ___cablePts == null || ___cablePts.Length < 2)
            return;
        CableWidth.Widen(___cableLine, DecoyLook.Update(___cableLine, ___cablePts));
    }

    internal static void Warn(string message) => log?.LogWarning(message);
}
