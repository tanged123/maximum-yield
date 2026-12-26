using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The game's tail hook rests once it is all the way up. While it goes up, or right after its aircraft appears, it is also
/// pushed up by whatever it touches. That push can take it past "all the way up", and then it never rests: it throws
/// sparks for as long as the aircraft taxis. This lets it rest there too.
/// </summary>
internal static class StowedHook
{
    internal static void AfterStep(TailHook __instance, bool ___deployed, ref float ___deployedAmount)
    {
        if (!Plugin.RestStowedHook.Value || !IsPastStowed(___deployed, ___deployedAmount))
            return;
        ___deployedAmount = 0f;
        __instance.enabled = false;
    }

    internal static bool IsPastStowed(bool deployed, float amount) => !deployed && amount < 0f;
}
