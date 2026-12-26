using UnityEngine;

namespace SubmarineFixes;

/// <summary>
/// What a crew knows about its leaks. The numbers are those of the pack's SubDamage: a leak lets in more water the deeper the
/// boat is, and the pumps are strong only near the surface and with one or two leaks. Deep down, almost any leak sinks it.
/// </summary>
internal sealed class DamageControl : MonoBehaviour
{
    /// <summary>How long, in seconds, a crew runs from a new hit before it goes back to work. The pack's own evasion takes as long.</summary>
    internal const float RunTime = 22f;

    private const float Inflow = 0.0085f, DepthFactor = 80f, WeakPumps = 0.006f, StrongPumps = 0.022f, ShallowDepth = 15f, PatrolDepth = 52f;

    private int known;
    private float hitAt;
    private bool surfacing;

    /// <summary>Notices new leaks.</summary>
    internal void Look(int breaches, float now)
    {
        if (breaches <= known) return;
        known = breaches;
        hitAt = now;
        surfacing = false;
    }

    internal bool HasRunFrom(float now) => known > 0 && now - hitAt > RunTime;

    /// <summary>True once after each hit, for the log.</summary>
    internal bool FirstOrderToSurface()
    {
        if (surfacing) return false;
        return surfacing = true;
    }

    /// <summary>The size of all leaks together, worked out from how fast the water is rising.</summary>
    internal static float Severity(float floodRate, int breaches, float depth) =>
        (floodRate + Pumps(breaches, depth)) / (Inflow * (1f + depth / DepthFactor));

    /// <summary>Whether the boat fills up at its patrol depth but can be emptied on the surface.</summary>
    internal static bool PumpsWinOnlyOnTop(float severity, int breaches) =>
        FloodRate(severity, breaches, PatrolDepth) > 0f && FloodRate(severity, breaches, 0f) < 0f;

    internal static float FloodRate(float severity, int breaches, float depth) =>
        severity * Inflow * (1f + depth / DepthFactor) - Pumps(breaches, depth);

    private static float Pumps(int breaches, float depth) => breaches <= 2 && depth < ShallowDepth ? StrongPumps : WeakPumps;
}
