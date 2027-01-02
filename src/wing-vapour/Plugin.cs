using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace WingVapour;

/// <summary>Gives every aircraft, the game's and the mods', the same vapour over its wings and the same shock cone near Mach 1.</summary>
[BepInPlugin(Id, "Wing Vapour", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Id = "tanged123.wingvapour";

    internal static ManualLogSource Log;

    private Fleet fleet;
    private Others others;

    private void Awake()
    {
        Log = Logger;
        bool on = Config.Bind("Vapour", "Enabled", true,
            "Every aircraft gets the same vapour over its wings and the same shock cone. " +
            "Off: each aircraft keeps what the game or its mod gives it. Needs a restart.").Value;
        if (!on) enabled = false;
    }

    // After every plugin's Awake, so that the mods whose vapour is replaced are there.
    private void Start()
    {
        others = new Others(new Harmony(Id));
        fleet = new Fleet(others);
        Logger.LogInfo("On: one vapour for the wings of all aircraft");
    }

    private void Update() => Guard(() => { others.Look(); fleet.Update(); });

    private void FixedUpdate() => Guard(() => fleet.Measure());

    private void LateUpdate() => Guard(() => fleet.Draw());

    private void OnDestroy()
    {
        fleet?.Clear();
        others?.Dispose();
    }

    private void Guard(Action step)
    {
        if (fleet == null) return;
        try
        {
            step();
        }
        catch (Exception problem)
        {
            Logger.LogError($"Off until the next start: {problem}");
            fleet.Clear();
            enabled = false;
        }
    }
}
