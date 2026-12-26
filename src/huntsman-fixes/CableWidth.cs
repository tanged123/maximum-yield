using UnityEngine;

namespace HuntsmanFixes;

/// <summary>
/// The ECHO decoy's tow cable is drawn at its real 3-4 mm width. Past a few metres that is narrower than a pixel,
/// so only scattered pixels of it get drawn and it looks like a dashed line. This widens each part of the cable
/// just enough for its distance from the camera to stay a solid thin line.
/// </summary>
internal static class CableWidth
{
    private const int Samples = 16;
    private const float RealWidthM = 0.004f;

    private static readonly Keyframe[] Keys = new Keyframe[Samples];

    internal static void Widen(LineRenderer cable, Vector3[] points)
    {
        float pixels = Plugin.MinCablePixels.Value;
        Camera camera = Camera.main;
        if (pixels <= 0f || camera == null)
            return;

        Vector3 eye = camera.transform.position;
        float perMetre = WidthPerMetre(camera.fieldOfView, camera.pixelHeight, pixels);
        int last = points.Length - 1;
        for (int i = 0; i < Samples; i++)
        {
            float t = i / (float)(Samples - 1);
            float at = t * last;
            int a = Mathf.Min((int)at, last - 1);
            Vector3 point = Vector3.LerpUnclamped(points[a], points[a + 1], at - a);
            Keys[i] = new Keyframe(t, Mathf.Max(RealWidthM, Vector3.Distance(eye, point) * perMetre));
        }
        cable.widthCurve = new AnimationCurve(Keys);
    }

    /// <summary>World width that covers <paramref name="pixels"/> screen pixels, per metre of distance.</summary>
    internal static float WidthPerMetre(float verticalFovDeg, int screenHeight, float pixels) =>
        2f * Mathf.Tan(verticalFovDeg * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, screenHeight) * pixels;
}
