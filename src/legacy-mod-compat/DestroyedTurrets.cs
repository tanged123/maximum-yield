using HarmonyLib;

namespace LegacyModCompat
{
    /// <summary>
    /// Keeps turrets that were destroyed from looking for a new target.
    ///
    /// A turret listens for the loss of its target and then picks another one. The game never cancels that when the turret
    /// itself is destroyed. It is harmless there, but a mod that adds its own step to the choice (the Cold War Naval Pack
    /// does) asks the missing turret for its parts and fails. The error then ends the target's own shutdown early: a
    /// missile that was shot down, for example, never finishes its detonation.
    /// </summary>
    [HarmonyPatch(typeof(Turret), "Turret_OnTargetDisabled")]
    internal static class DestroyedTurrets
    {
        // Unity's own comparison: true only while the turret still exists.
        private static bool Prefix(Turret __instance) => __instance != null;
    }
}
