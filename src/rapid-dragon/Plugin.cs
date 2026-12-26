using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace RapidDragon
{
    /// <summary>
    /// Pallets of cruise missiles as cargo: the American Rapid Dragon, our own boxes of JASSM-ER or LRASM, and Eroge Weapon Pack's Rapid
    /// Loong. They are loaded on the game's cargo screen beside vehicles and containers, leave by the ramp and drop their
    /// missiles under a parachute. The drop itself is Eroge Weapon Pack's, the JASSM-ER and LRASM are the B-52J mod's, and neither mod's
    /// files are touched. Without the weapon pack the plugin does nothing, and without the B-52J there are no Rapid Dragons.
    /// </summary>
    [BepInPlugin(Guid, "Rapid Dragon", "1.1.1")]
    [BepInDependency(DropSystem.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Missiles.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Sight.Guid, BepInDependency.DependencyFlags.SoftDependency)]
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
