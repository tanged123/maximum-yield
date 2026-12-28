namespace Bustard;

/// <summary>
/// The Bustard's wheels always stay down. Whoever asks for its gear to go up, the pilot, the computer or the game when an aircraft
/// starts in the air, gets it down instead.
/// </summary>
internal static class FixedGear
{
    /// <summary>In front of the game's Aircraft.SetGear and GearStateChanged, which both only ask whether the gear should be down.</summary>
    internal static void StayDown(Aircraft __instance, ref bool __0)
    {
        if (!__0 && ((Unit)__instance).definition?.jsonKey == Transport.Key) __0 = true;
    }
}
