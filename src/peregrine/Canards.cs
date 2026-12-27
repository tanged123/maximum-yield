using UnityEngine;

namespace Peregrine;

/// <summary>Turns the small front wings with the stick. Only for show: the Huntsman's own controls fly the aircraft.</summary>
public sealed class Canards : MonoBehaviour
{
    private const float Most = 6f, DegreesPerSecond = 40f;

    [SerializeField] private Aircraft aircraft;
    [SerializeField] private Transform[] pivots;
    [SerializeField] private Quaternion[] rest;

    private float angle;

    internal void Set(Aircraft on, Transform[] turning)
    {
        aircraft = on;
        pivots = turning;
        rest = System.Array.ConvertAll(turning, pivot => pivot.localRotation);
    }

    private void Update()
    {
        ControlInputs inputs = aircraft.GetInputs();
        if (inputs == null) return;
        // Pulling is negative and lifts the front edges.
        float wanted = Mathf.MoveTowards(angle, Mathf.Clamp(inputs.pitch, -1f, 1f) * Most, DegreesPerSecond * Time.deltaTime);
        if (wanted == angle) return;
        angle = wanted;
        for (int i = 0; i < pivots.Length; i++)
            if (pivots[i] != null) pivots[i].localRotation = rest[i] * Quaternion.Euler(angle, 0f, 0f);
    }
}
