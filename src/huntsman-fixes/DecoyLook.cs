using System;
using UnityEngine;

namespace HuntsmanFixes;

/// <summary>
/// Dresses up the ECHO decoy while it is towed: the cable sags and sways, looks like steel, and a red beacon
/// flashes on the decoy's tail. Only what is drawn changes. The decoy's flight, cable simulation and missile
/// handling never read any of it.
/// </summary>
internal static class DecoyLook
{
    private const int DrawnPoints = 97;
    private const float SagPerMetre = 0.015f;
    private const float SwayPerMetre = 0.006f;
    private const float WaveLengthM = 38f;
    private const float WaveSpeedMps = 45f;

    private static readonly Vector3[] Drawn = new Vector3[DrawnPoints];
    private static Material steel;
    private static Material original;
    private static bool failed;

    /// <summary>Applies or removes the look and returns the points the cable is now drawn through.</summary>
    internal static Vector3[] Update(LineRenderer cable, Vector3[] points)
    {
        if (!Plugin.FancyDecoy.Value || failed)
        {
            Remove(cable, points);
            return points;
        }

        try
        {
            if (steel == null)
                steel = MakeSteel();
            if (cable.sharedMaterial != steel)
            {
                original = cable.sharedMaterial;
                cable.sharedMaterial = steel;
                cable.generateLightingData = true;
            }
            if (cable.GetComponent<DecoyBeacon>() == null)
                cable.gameObject.AddComponent<DecoyBeacon>();

            Shape(points, Drawn, Time.time);
            cable.positionCount = DrawnPoints;
            cable.SetPositions(Drawn);
            return Drawn;
        }
        catch (Exception e)
        {
            failed = true;
            Plugin.Warn($"The decoy's new look failed and is off until the next launch: {e}");
            Remove(cable, points);
            return points;
        }
    }

    private static void Remove(LineRenderer cable, Vector3[] points)
    {
        if (steel != null && cable.sharedMaterial == steel)
        {
            cable.sharedMaterial = original;
            cable.generateLightingData = false;
        }
        if (cable.positionCount != points.Length)
        {
            cable.positionCount = points.Length;
            cable.SetPositions(points);
        }
        DecoyBeacon beacon = cable.GetComponent<DecoyBeacon>();
        if (beacon != null)
            UnityEngine.Object.Destroy(beacon);
    }

    /// <summary>
    /// Resamples the simulated cable smoothly and adds sag plus a wave running from the jet to the decoy.
    /// Both fade to nothing at the ends, so the cable stays attached.
    /// </summary>
    internal static void Shape(Vector3[] from, Vector3[] to, float time)
    {
        int last = from.Length - 1;
        Vector3 span = from[last] - from[0];
        float length = span.magnitude;
        Vector3 along = length > 0.01f ? span / length : Vector3.back;
        Vector3 side = Vector3.Cross(Vector3.up, along);
        side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
        Vector3 lift = Vector3.Cross(along, side);

        for (int i = 0; i < to.Length; i++)
        {
            float t = i / (float)(to.Length - 1);
            float ends = Mathf.Sin(Mathf.PI * t);
            float phase = (t * length - time * WaveSpeedMps) * 2f * Mathf.PI / WaveLengthM;
            Vector3 sway = side * Mathf.Sin(phase) + lift * (0.5f * Mathf.Sin(phase * 0.73f + 1.3f));
            to[i] = Smooth(from, t * last) + (sway * SwayPerMetre - Vector3.up * SagPerMetre) * (length * ends);
        }
        to[0] = from[0];
        to[to.Length - 1] = from[last];
    }

    /// <summary>Catmull-Rom curve through the points, at a fractional index.</summary>
    private static Vector3 Smooth(Vector3[] p, float at)
    {
        int last = p.Length - 1;
        int i = Mathf.Clamp((int)at, 0, last - 1);
        float u = at - i;
        Vector3 b = p[i], c = p[i + 1];
        Vector3 a = i > 0 ? p[i - 1] : b * 2f - c;
        Vector3 d = i + 2 <= last ? p[i + 2] : c * 2f - b;
        return 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * (u * u) + (3f * b - a - 3f * c + d) * (u * u * u));
    }

    private static Material MakeSteel()
    {
        var material = new Material(FindShader("Universal Render Pipeline/Lit")) { name = "ECHO steel cable" };
        material.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.67f));
        material.SetFloat("_Metallic", 0.85f);
        material.SetFloat("_Smoothness", 0.6f);
        return material;
    }

    internal static Shader FindShader(string name)
    {
        Shader shader = Shader.Find(name);
        return shader != null ? shader : throw new InvalidOperationException($"shader {name} not found");
    }
}
