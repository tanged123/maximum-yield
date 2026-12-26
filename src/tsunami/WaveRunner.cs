using System;
using System.Collections.Generic;
using System.Diagnostics;
using NuclearOption.Networking;
using UnityEngine;

namespace Tsunami;

/// <summary>
/// Runs one wave in the game. Every frame it moves the ring and looks at the ground in a few directions; four times a second it
/// lists the units the front has reached, and it breaks at most a few of those per frame.
/// </summary>
internal sealed class WaveRunner : MonoBehaviour
{
    private const int ProbesPerFrame = 24;
    private const int VictimsPerFrame = 3;
    private const float UnitCheck = 0.25f;
    private const float Submerged = -4f;

    internal static int Running { get; private set; }

    private readonly Vector3[] points = new Vector3[WaveLook.PointCount], normals = new Vector3[WaveLook.PointCount];
    private readonly HashSet<Unit> passed = new();
    private readonly List<Unit> near = new();
    private readonly Queue<(Unit unit, float share)> victims = new();
    private Swell swell;
    private Mesh mesh;
    private PersistentID owner;
    private float untilUnits;
    private int frames, broken;
    private double total, worst;

    /// <param name="at">The blast, in world coordinates.</param>
    internal static void Start(Vector3 at, float kilotons, float heightFactor, PersistentID owner)
    {
        Material look = WaveLook.Material;
        var holder = new GameObject("Tsunami");
        // Below the datum it moves along when the game shifts the world's origin.
        holder.transform.SetParent(Datum.origin, false);
        holder.transform.position = new Vector3(at.x, Datum.LocalSeaY, at.z);
        var runner = holder.AddComponent<WaveRunner>();
        runner.swell = new Swell(kilotons, heightFactor);
        runner.owner = owner;
        runner.mesh = WaveLook.NewMesh();
        holder.AddComponent<MeshFilter>().sharedMesh = runner.mesh;
        var renderer = holder.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = look;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Plugin.Log.LogInfo($"Tsunami: {kilotons:0.##} kt, {runner.swell.FirstHeight:0} m high at first, runs {runner.swell.Range / 1000f:0.0} km");
    }

    private void Awake() => Running++;

    private void OnDestroy()
    {
        Running--;
        if (mesh != null) Destroy(mesh);
        if (frames > 0) Plugin.Log.LogInfo($"Tsunami over: {broken} units hit, {total / frames:0.00} ms a frame on average, {worst:0.0} ms at worst");
    }

    private void Update()
    {
        long start = Stopwatch.GetTimestamp();
        swell.Advance(Time.deltaTime);
        if (swell.Over)
        {
            Destroy(gameObject);
            return;
        }
        LookAtGround();
        swell.Shape(points, normals);
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f * swell.Front, 200f, 2f * swell.Front));
        // Only the host decides about damage; everyone else gets it from there.
        if (NetworkManagerNuclearOption.i.Server.Active)
        {
            untilUnits -= Time.deltaTime;
            if (untilUnits <= 0f)
            {
                untilUnits = UnitCheck;
                FindUnits();
            }
            for (int i = 0; i < VictimsPerFrame && victims.Count > 0; i++)
            {
                (Unit unit, float share) = victims.Dequeue();
                Hit(unit, share);
            }
        }
        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        frames++;
        total += ms;
        worst = Math.Max(worst, ms);
    }

    private void LookAtGround()
    {
        Vector3 centre = transform.position;
        for (int i = 0; i < ProbesPerFrame; i++)
        {
            int direction = swell.NextProbe(out float east, out float north);
            swell.Ground(direction, GroundHeight(new Vector3(centre.x + east, centre.y, centre.z + north)));
        }
    }

    /// <summary>Height of the ground or a building above the sea there; 0 for open water.</summary>
    internal static float GroundHeight(Vector3 at)
    {
        // From above the highest mountain: a ray that starts inside one doesn't hit it.
        const float top = 5000f;
        return Physics.Raycast(new Vector3(at.x, Datum.LocalSeaY + top, at.z), Vector3.down, out RaycastHit hit, top, PhysicsLayers.StaticsMask) ? top - hit.distance : 0f;
    }

    private void FindUnits()
    {
        Vector3 centre = transform.position;
        BattlefieldGrid.GetUnitsInRangeNonAlloc(centre.ToGlobalPosition(), swell.Front, near);
        foreach (Unit unit in near)
        {
            if (unit == null || unit.disabled || passed.Contains(unit)) continue;
            Vector3 away = unit.transform.position - centre;
            float distance = Mathf.Sqrt(away.x * away.x + away.z * away.z);
            if (distance > swell.Front || distance < swell.Front - 0.5f * swell.Length) continue;
            float share = Share(swell.HeightTowards(away.x, away.z), away.y);
            if (share <= 0f || Spared(unit, away.y)) continue;
            passed.Add(unit);
            victims.Enqueue((unit, share));
        }
    }

    /// <summary>How hard the wave hits something that stands this high above the sea: 1 where it is at least 4 m under water.</summary>
    internal static float Share(float waveHeight, float height) => Mathf.Clamp01((waveHeight - Mathf.Max(0f, height)) / 4f);

    /// <summary>Ships and submarines ride it out. The Submarine Pack's submarines count as aircraft in the game; their keys start with LVT_.</summary>
    private static bool Spared(Unit unit, float height) =>
        unit is Ship || unit is Missile || unit is PilotDismounted || height < Submerged
        || (unit.definition != null && unit.definition.jsonKey != null && unit.definition.jsonKey.StartsWith("LVT_", StringComparison.Ordinal));

    private void Hit(Unit unit, float share)
    {
        if (unit == null || unit.disabled) return;
        broken++;
        // From the end, because a part can drop out of the list when it breaks.
        for (int i = unit.partLookup.Count - 1; i >= 0; i--)
        {
            if (i >= unit.partLookup.Count) continue;
            UnitPart part = unit.partLookup[i];
            if (part != null && part.hitPoints > 0f) part.TakeDamage(0f, 0f, 1f, 0f, part.hitPoints * 1.1f * share, owner);
        }
    }
}
