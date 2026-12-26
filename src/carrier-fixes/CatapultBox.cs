using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// Aryx's catapults find a waiting jet by the position and size of a box around the start of the track. The box's
/// collider is off on Aryx's own carriers. The Type 004 and the Charles de Gaulle switch it on, as a trigger. The game's
/// landing gear also counts triggers as ground, so a wheel that rolls in is suddenly on a "deck" half a metre higher, and
/// gear that can compress only 0.5 to 0.7 m breaks.
/// </summary>
internal static class CatapultBox
{
    internal static void AfterStart(MonoBehaviour __instance, Collider ___sledgeCollider)
    {
        if (!Plugin.SolidCatapultBoxes.Value || !ShouldSwitchOff(___sledgeCollider))
            return;
        ___sledgeCollider.enabled = false;
        Plugin.Log.LogInfo($"Switched off the solid box of catapult '{__instance.name}' on '{__instance.transform.root.name}'");
    }

    /// <summary>
    /// Only a box can be off: Aryx reads any other shape through its bounds, which are empty while it is off. A solid
    /// (non-trigger) box would be there on purpose.
    /// </summary>
    internal static bool ShouldSwitchOff(Collider box) => box is BoxCollider && box.enabled && box.isTrigger;
}
