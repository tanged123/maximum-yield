using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace StonehengeDuel;

/// <summary>
/// Lets a mission use Gunmageddon's Stonehenge as a gun that pilots can survive: slow, announced, and blind to aircraft
/// that fly low. It only touches a gun whose name in the mission ends in <see cref="Duel.Mark"/>.
/// </summary>
[BepInPlugin("tanged123.stonehengeduel", "Stonehenge Duel", "1.0.0")]
[BepInDependency("gunmageddon.203mm.audio", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("gunmageddon.r230n.x5.compat", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        Type controller = AccessTools.TypeByName("GunmageddonAudio.R230Controller");
        if (controller == null)
        {
            Logger.LogInfo("Gunmageddon is not installed; nothing to do");
            return;
        }
        string problem = Duel.Install(new Harmony(Info.Metadata.GUID), controller);
        if (problem == null) Logger.LogInfo("Ready for missions with a marked Stonehenge");
        else Logger.LogWarning($"This version of Gunmageddon is different ({problem}), so a marked Stonehenge holds no fire back");
    }
}
