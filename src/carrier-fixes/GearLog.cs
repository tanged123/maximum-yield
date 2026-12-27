using UnityEngine;

namespace CarrierFixes;

/// <summary>Says why a wheel broke on the player's aircraft, on any with the stronger gear and on AI jets on their way to a catapult, which the game itself does not log.</summary>
internal static class GearLog
{
    internal static void BeforeBreak(LandingGear __instance, Aircraft ___aircraft, Collider ___contactCollider,
        float ___compressionDistance, float ___maxCompression)
    {
        if (!Plugin.LogGearBreaks.Value || ___aircraft == null || !GameManager.IsLocalAircraft(___aircraft)
            && !GearLimit.IsSturdy(___aircraft) && !CatapultPilot.IsLaunching(___aircraft))
            return;
        string ground = ___contactCollider == null
            ? "nothing"
            : $"'{___contactCollider.name}' of '{___contactCollider.transform.root.name}'{(___contactCollider.isTrigger ? " (trigger)" : "")}";
        Plugin.Log.LogInfo($"Gear broke: {___aircraft.definition.unitName}, {__instance.name}, compressed {___compressionDistance:F2} m of {___maxCompression:F2} m, "
            + $"{___aircraft.speed * 3.6f:F0} km/h, on {ground}");
    }
}
