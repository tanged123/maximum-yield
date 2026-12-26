using UnityEngine;

namespace CarrierFixes;

/// <summary>
/// The F-35A takes itself to be seen from its cockpit while any interior part of the FS-12 it is made from is switched
/// on, and then hides its canopy glass and leaves the parts near the pilot, such as the nose gear, to the cockpit camera.
/// The FS-12's inner canopy glass is on from the start, and the game switches the interior off only when the camera
/// leaves that cockpit. So an F-35A nobody has sat in, in the encyclopedia or flown by the AI, has no nose gear or
/// canopy glass. This switches the interior off at its start, unless the camera is in it.
/// </summary>
internal static class CockpitView
{
    internal static void AfterStart(Aircraft ___ac, Renderer[] ___inside)
    {
        if (!Plugin.WholeF35Outside.Value || ___inside == null || IsSeenFromInside(___ac))
            return;
        foreach (Renderer part in ___inside)
            if (part != null)
                part.enabled = false;
    }

    private static bool IsSeenFromInside(Aircraft aircraft)
    {
        CameraStateManager cameras = SceneSingleton<CameraStateManager>.i;
        return cameras != null && cameras.currentState == cameras.cockpitState && cameras.followingUnit == aircraft;
    }
}
