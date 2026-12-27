using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace StartupNotices;

/// <summary>
/// Removes the causes of two Blueprinter messages, "Outdated mods" and "Error flood detected".
/// Both checks stay on, so a mod that is really outdated or really floods the log is still reported.
/// It also makes the HD aircraft exteriors wait for the game's aircraft.
/// </summary>
[BepInPlugin(Guid, "Startup Notices", "1.5.0")]
[BepInDependency("com.nikkorap.blueprinter")]
[BepInDependency(TransportMeshes.ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(SubmarineDirector.ModGuid, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.nuclearoption.vortexhd", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.nuclearoption.chicanehd", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.nuclearoption.brawlerhd", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.nuclearoption.vagranthd", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Guid = "tanged123.startupnotices";

    internal static ManualLogSource Log = null!;

    private void Awake()
    {
        Log = Logger;
        var harmony = new Harmony(Guid);
        Apply("the outdated mods check", () => OutdatedCheck.Install(harmony));
        Apply("the C-31F's meshes", () => TransportMeshes.Install(harmony));
        Apply("the missing recent missions", () => RecentMissions.Install(harmony));
        Apply("the AI submarine manager", () => SubmarineDirector.Install(harmony));
        Apply("the HD aircraft exteriors", () => HdExteriors.Install(harmony));
        Apply("the count of a few errors as a flood", () => FloodCount.Install(harmony));
    }

    private static void Apply(string what, Action install)
    {
        try
        {
            install();
        }
        catch (Exception ex)
        {
            // Without the fix the message appears again, nothing worse.
            Log.LogWarning($"Could not fix {what}: {ex}");
        }
    }
}
