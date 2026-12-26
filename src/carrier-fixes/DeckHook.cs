namespace CarrierFixes;

/// <summary>
/// The F-35A lowers its hook on its first frame whenever its gear is down, then raises it after five seconds on the
/// ground. On a deck the hook drags and sparks until then. Marking that first step as done leaves the hook up. Its later
/// steps still lower the hook in flight with the gear down.
/// </summary>
internal static class DeckHook
{
    // The mod's own limits for "flying": above 5 m and faster than 40 m/s.
    private const float FlyingHeightM = 5f;
    private const float FlyingSpeedMps = 40f;

    internal static void BeforeMoveHook(ref bool ___hookStarted, Aircraft ___ac)
    {
        if (!___hookStarted && Plugin.HookUpOnDeck.Value && !IsFlying(___ac.radarAlt, ___ac.speed))
            ___hookStarted = true;
    }

    internal static bool IsFlying(float heightM, float speedMps) => heightM > FlyingHeightM && speedMps > FlyingSpeedMps;
}
