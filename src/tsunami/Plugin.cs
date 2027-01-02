using System;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Tsunami;

/// <summary>A nuclear blast at sea raises a wave that runs outwards and breaks what it reaches near the shore.</summary>
[BepInPlugin("tanged123.tsunami", "Tsunami", "1.1.0")]
[BepInDependency(SeaBlast.Guid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private const int MostAtOnce = 2;

    internal static ManualLogSource Log;
    private static ConfigEntry<bool> on;
    private static ConfigEntry<float> smallest, height;

    private void Awake()
    {
        Log = Logger;
        on = Config.Bind("Tsunami", "Tsunamis", true, "A nuclear blast in or just above the sea raises a tsunami. In multiplayer the host decides about the damage.");
        smallest = Config.Bind("Tsunami", "Smallest blast", 0.5f, new ConfigDescription("Yield in kilotons from which a blast raises one.", new AcceptableValueRange<float>(0.1f, 100f)));
        height = Config.Bind("Tsunami", "Height", 1f, new ConfigDescription("1 is 8 to 45 m near the blast, depending on its yield.", new AcceptableValueRange<float>(0.3f, 2f)));
        new Harmony("tanged123.tsunami").Patch(AccessTools.Method(typeof(Shockwave), "Start"), postfix: new HarmonyMethod(typeof(Plugin), nameof(Blast)));

        var dry = Config.Bind("Nuke Aftermath", "No fires on the sea", true, "A nuclear blast at sea leaves no burnt ground, dust, fires or black smoke. Only matters with the mod Nuke Aftermath.");
        try
        {
            if (SeaBlast.Connect(new Harmony("tanged123.tsunami.sea"), Chainloader.PluginInfos.TryGetValue(SeaBlast.Guid, out PluginInfo nuke) ? nuke.Instance?.GetType() : null, () => dry.Value))
                Log.LogInfo("Nuke Aftermath's fires stay off the sea.");
        }
        catch (Exception e)
        {
            Log.LogWarning("Nuke Aftermath may light fires on the sea: " + e.Message);
        }
    }

    /// <summary>How high above the sea a blast may be and still raise a wave.</summary>
    internal static float HighestBlast(float kilotons) => Mathf.Clamp(25f * Mathf.Pow(kilotons, 1f / 3f), 20f, 100f);

    private static void Blast(Shockwave __instance, float ___yieldKilotons, PersistentID ___ownerID)
    {
        try
        {
            if (!on.Value || ___yieldKilotons < smallest.Value || WaveRunner.Running >= MostAtOnce || Datum.origin == null) return;
            Vector3 at = __instance.transform.position;
            if (at.y - Datum.LocalSeaY > HighestBlast(___yieldKilotons) || WaveRunner.GroundHeight(at) > 0f) return;
            WaveRunner.Start(at, ___yieldKilotons, height.Value, ___ownerID);
        }
        catch (Exception e)
        {
            Log.LogWarning("No tsunami this time. " + e);
        }
    }
}
