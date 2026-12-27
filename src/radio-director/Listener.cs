namespace RadioDirector;

/// <summary>Whose radio the player hears: their own side's, or while only watching, that of the unit they follow.</summary>
internal static class Listener
{
    private static FactionHQ watched;

    public static void Reset() => watched = null;

    /// <summary>The side that the listener is on; false for a spectator who hasn't followed a unit yet.</summary>
    public static bool Side(out FactionHQ side)
    {
        if (GameManager.GetLocalHQ(out side) && side != null) return true;
        CameraStateManager camera = SceneSingleton<CameraStateManager>.i;
        Unit followed = camera != null ? camera.followingUnit : null;
        if (followed != null && followed.NetworkHQ != null) watched = followed.NetworkHQ; // kept while the camera is free
        side = watched;
        return side != null;
    }
}
