using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace RapidDragon
{
    /// <summary>
    /// Adds the American Rapid Dragon to the C-75 and MC-260: closed boxes of JASSM-ER or LRASM that leave by the ramp and drop
    /// their missiles under a parachute. The drop itself is Eroge Weapon Pack's, the missiles are the B-52J mod's, and neither
    /// mod's files are touched. Without one of them the plugin does nothing.
    /// </summary>
    [BepInPlugin(Guid, "Rapid Dragon", "1.0.0")]
    [BepInDependency(DropSystem.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Missiles.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Guid = "tanged123.rapiddragon";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Missiles.NoseFirst = Config.Bind("Missiles", "Nose First", true,
                "The B-52J mod's files hold its JASSM-ER and LRASM with the tail in front. On: turn them round. Takes effect at the next start.").Value;
            string missing = DropSystem.Find();
            if (missing != null)
            {
                Logger.LogWarning($"No Rapid Dragon: {missing} not found. Eroge Weapon Pack is missing or has changed.");
                return;
            }
            Hooks.Patch(new Harmony(Guid));
        }
    }
}
