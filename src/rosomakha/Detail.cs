using System;
using UnityEngine;

namespace Rosomakha;

/// <summary>Shows simpler shapes from further away: about 75,000 triangles close up, then 32,000, then 14,000.</summary>
public sealed class Detail : MonoBehaviour
{
    private static readonly float[] Limits = { 60f, 280f };

    /// <summary>Goes back to more detail a little closer than it left it, so that it doesn't flicker at the limit.</summary>
    private const float Margin = .9f;

    private const float Interval = .25f;

    [SerializeField] private MeshFilter[] pieces = Array.Empty<MeshFilter>();

    /// <summary>All levels of the first piece, then of the second, and so on.</summary>
    [SerializeField] private Mesh[] shapes = Array.Empty<Mesh>();

    private float next;
    private int level;

    /// <summary>Too far away to see a flap move.</summary>
    internal bool Far => level == Limits.Length;

    internal void Set(MeshFilter[] all, Mesh[] levels)
    {
        pieces = all;
        shapes = levels;
    }

    private void OnEnable() => next = Time.unscaledTime + UnityEngine.Random.value * Interval;

    private void LateUpdate()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + Interval;
        Camera eye = SceneSingleton<CameraStateManager>.i != null ? SceneSingleton<CameraStateManager>.i.mainCamera : Camera.main;
        if (eye == null) return;
        // A zoomed view brings it closer.
        float distance = Vector3.Distance(eye.transform.position, transform.position) * Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad) / .577f;
        int wanted = Choose(level, distance);
        if (wanted == level) return;
        level = wanted;
        for (int i = 0; i < pieces.Length; i++)
            if (pieces[i] != null) pieces[i].sharedMesh = shapes[i * Model.Levels + wanted];
    }

    internal static int Choose(int now, float distance)
    {
        int level = 0;
        while (level < Limits.Length && distance > Limits[level] * (now > level ? Margin : 1f)) level++;
        return level;
    }
}
