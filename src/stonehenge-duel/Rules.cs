namespace StonehengeDuel;

/// <summary>The numbers of the duel, in metres and seconds.</summary>
internal static class Rules
{
    /// <summary>Below this height above the sea, the gun doesn't see an aircraft.</summary>
    internal const float SafeHeight = 600f;

    /// <summary>The gun leaves aircraft alone this close to one of their side's airbases. A burst reaches about 1.5 km.</summary>
    internal const float BaseRadius = 12000f;

    /// <summary>From the moment the gun fixes its aim until it fires. The mod's own value is 3.</summary>
    internal const double Charge = 5;

    /// <summary>
    /// After a shot, the gun looks for no new target for this long. Then it needs about 16 seconds more: 5 to react,
    /// 1 to line up, 5 to track and <see cref="Charge"/>.
    /// </summary>
    internal const float Rest = 35f, RestWithoutFireControl = 80f;

    /// <summary>The first radio warning is repeated at most this often, for a pilot who bobs around the safe height.</summary>
    internal const float WarningGap = 15f;

    internal static bool MayAim(bool playerFlies, float height, float baseDistance, float now, float restUntil) =>
        playerFlies && height >= SafeHeight && baseDistance >= BaseRadius && now >= restUntil;

    internal static float RestAfterShot(bool fireControlStands) => fireControlStands ? Rest : RestWithoutFireControl;
}
