using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Bustard;

/// <summary>
/// Makes two propellers and two engines out of the CI-22's one propeller and one engine. All of them hang on the CI-22's gearbox, so
/// either engine drives both propellers. The game works out their push, sound and damage as it does for the CI-22.
/// </summary>
internal sealed class Propellers
{
    /// <summary>The middle of the right propeller, and where its engine's hot air leaves, in the model's places.</summary>
    internal static readonly Vector3 Place = new Vector3(2.66f, .41f, 2.54f);
    private static readonly Vector3 HotPlace = new Vector3(2.66f, .3f, .55f);
    private const int Blades = 4;
    /// <summary>From the hub to a blade's end on the model, and on the CI-22 (m).</summary>
    private const float Radius = 1.36f, TheirReach = 1.27f;
    private const string BladeHolder = "blade_", FirstBlade = "blade_R_1";

    private static readonly AccessTools.FieldRef<ConstantSpeedProp, List<ConstantSpeedProp.PropBlade>> BladesOf = AccessTools.FieldRefAccess<ConstantSpeedProp, List<ConstantSpeedProp.PropBlade>>("blades");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, MeshFilter> DiscOf = AccessTools.FieldRefAccess<ConstantSpeedProp, MeshFilter>("propDisc");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, Collider> DiscShape = AccessTools.FieldRefAccess<ConstantSpeedProp, Collider>("propDiscCollider");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, GameObject> HubVisible = AccessTools.FieldRefAccess<ConstantSpeedProp, GameObject>("hubVisible");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp, Mesh[]> BrokenBlades = AccessTools.FieldRefAccess<ConstantSpeedProp, Mesh[]>("bladeDamageMeshes");
    private static readonly AccessTools.FieldRef<ConstantSpeedProp.PropBlade, Transform> BladeRoot = AccessTools.FieldRefAccess<ConstantSpeedProp.PropBlade, Transform>("transform"),
        BladeEnd = AccessTools.FieldRefAccess<ConstantSpeedProp.PropBlade, Transform>("liftTransform");

    private readonly Aircraft aircraft;
    private readonly Transform root;
    /// <summary>Left before right.</summary>
    private readonly ConstantSpeedProp[] hubs;

    /// <summary>What a fast propeller looks like. The game puts the shape on and takes it off.</summary>
    internal Renderer[] Discs { get; }

    internal Propellers(Aircraft aircraft)
    {
        this.aircraft = aircraft;
        root = aircraft.transform;
        ConstantSpeedProp right = aircraft.GetComponentsInChildren<ConstantSpeedProp>(true).Single();
        if (BladesOf(right).Count < Blades) throw new InvalidOperationException("the CI-22's propeller has too few blades");
        GameObject copy = UnityEngine.Object.Instantiate(right.gameObject, right.transform.parent, false);
        copy.name = "propHub_L";
        right.name = "propHub_R";
        hubs = new[] { copy.GetComponent<ConstantSpeedProp>(), right };
        Discs = hubs.Select(hub => (Renderer)DiscOf(hub).GetComponent<MeshRenderer>()).ToArray();
    }

    internal static bool IsBlade(string holder) => holder.StartsWith(BladeHolder, StringComparison.Ordinal);

    internal bool IsHub(AeroPart part) => hubs.Any(hub => hub.gameObject == part.gameObject);

    /// <summary>What turns with a propeller.</summary>
    internal Transform Spinner(AeroPart hub) => HubVisible(hub.GetComponent<ConstantSpeedProp>()).transform;

    /// <summary>Sets four of the CI-22's blades where the model has its own, and makes the blurred disc and its shape as wide.</summary>
    internal void Fit(Func<Vector3, Vector3> at)
    {
        for (int side = 0; side < 2; side++)
        {
            ConstantSpeedProp hub = hubs[side];
            Vector3 middle = at(new Vector3(side == 0 ? -Place.x : Place.x, Place.y, Place.z)), ahead = root.forward;
            Transform spinner = HubVisible(hub).transform;
            spinner.position = middle;
            List<ConstantSpeedProp.PropBlade> blades = BladesOf(hub);
            blades.RemoveRange(Blades, blades.Count - Blades);
            for (int i = 0; i < Blades; i++)
            {
                Transform blade = BladeRoot(blades[i]);
                Vector3 outwards = root.rotation * (Turned(i) * new Vector3(1f, 1f, 0f).normalized);
                blade.SetPositionAndRotation(middle, Quaternion.AngleAxis(Vector3.SignedAngle(blade.forward, outwards, ahead), ahead) * blade.rotation);
                BladeEnd(blades[i]).localPosition = new Vector3(0f, 0f, PartRules.Reach);
            }
            // The game sets the size of both by itself, so what makes them wider is an object above them.
            Widen(DiscOf(hub).transform, spinner, Radius / TheirReach);
            Widen(DiscShape(hub).transform, hub.transform, PartRules.Reach / TheirReach);

            void Widen(Transform thing, Transform parent, float by)
            {
                Transform size = new GameObject("UC48_size").transform;
                size.SetParent(parent, false);
                size.position = middle;
                size.localScale = new Vector3(by, by, 1f);
                thing.SetParent(size, false);
                thing.localPosition = Vector3.zero;
            }
        }
    }

    /// <summary>How far a blade is turned from the first one.</summary>
    private static Quaternion Turned(int blade) => Quaternion.AngleAxis(360f / Blades * blade, Vector3.forward);

    /// <summary>All blades are the model's first one, turned, so that the shapes of broken blades fit all of them.</summary>
    internal Renderer[] AddBlades(Kit kit, int layer)
    {
        (Model.Piece piece, Mesh[] meshes) = kit.Pieces.Single(entry => entry.Piece.Holder == FirstBlade);
        float[] at = kit.Model.Movers[FirstBlade].At;
        var modelled = new Vector3(at[0], at[1], at[2]);
        Model.Shape shape = piece.Shapes[0];
        Mesh whole = meshes[0];
        // The CI-22 has one shape for each fifth of a blade that is left, the last one whole.
        int steps = BrokenBlades(hubs[0]).Length;
        Mesh[] broken = Enumerable.Range(1, steps).Select(left => left == steps ? whole : Meshes.Cut(shape, modelled, new Vector3(1f, 1f, 0f).normalized, Radius * left / steps, $"UC-48 blade {left}")).ToArray();
        var made = new List<Renderer>();
        foreach (ConstantSpeedProp hub in hubs)
        {
            BrokenBlades(hub) = broken;
            for (int i = 0; i < Blades; i++)
            {
                ConstantSpeedProp.PropBlade blade = BladesOf(hub)[i];
                Transform holder = BladeRoot(blade);
                var thing = new GameObject("UC48_blade") { layer = layer };
                thing.transform.SetParent(holder, false);
                Quaternion turned = root.rotation * Turned(i);
                thing.transform.SetPositionAndRotation(holder.position - turned * modelled, turned);
                blade.bladeMeshFilter = thing.AddComponent<MeshFilter>();
                blade.bladeMeshFilter.sharedMesh = whole;
                MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = kit.For(piece.Sheet);
                blade.renderer = renderer;
                made.Add(renderer);
            }
        }
        return made.ToArray();
    }

    /// <summary>The CI-22's engine becomes the right one, and a copy of it the left one.</summary>
    internal void MoveEngines(Func<Vector3, Vector3> at)
    {
        TurbineEngine right = root.GetComponent<TurbineEngine>() ?? throw new InvalidOperationException("the CI-22's engine is somewhere else now");
        var second = new GameObject("UC48_engine_L") { layer = root.gameObject.layer };
        second.transform.SetParent(root, false);
        CopySound(root.GetComponent<AudioSource>(), second.AddComponent<AudioSource>());
        TurbineEngine left = second.AddComponent<TurbineEngine>();
        foreach (System.Reflection.FieldInfo field in AccessTools.GetDeclaredFields(typeof(TurbineEngine)))
            if (!field.IsStatic && (field.IsPublic || field.IsDefined(typeof(SerializeField), false))) field.SetValue(left, field.GetValue(right));
        // Both engines would start the one sound of an engine starting.
        Handling.Field(typeof(TurbineEngine), "startupAudio").SetValue(left, null);
        TurbineEngine[] engines = { left, right };
        ParticleSystem[] haze = { Airframe.Find(root, "HeatBlur_L").GetComponent<ParticleSystem>(), Airframe.Find(root, "HeatBlur_R").GetComponent<ParticleSystem>() };
        for (int side = 0; side < 2; side++)
        {
            Vector3 hot = at(new Vector3(side == 0 ? -HotPlace.x : HotPlace.x, HotPlace.y, HotPlace.z));
            haze[side].transform.position = hot;
            Transform mark = new GameObject("UC48_heat").transform;
            mark.SetParent(hubs[side].transform, false);
            mark.position = hot;
            Handling.Field(typeof(TurbineEngine), "IRSourceTransform").SetValue(engines[side], mark);
            Handling.Field(typeof(TurbineEngine), "heatHazeParticles").SetValue(engines[side], new[] { haze[side] });
            // The model's nacelle belongs to the hub.
            Handling.Field(typeof(TurbineEngine), "criticalParts").SetValue(engines[side], new UnitPart[] { hubs[side].GetComponent<AeroPart>() });
        }
        Handling.Field(typeof(Transmission), "powerSources").SetValue(aircraft.GetComponentInChildren<Transmission>(true), engines.Select(engine => engine.gameObject).ToArray());
        var sounds = (List<AudioSource>)Handling.Field(typeof(Aircraft), "dopplerSounds").GetValue(aircraft);
        sounds.Add(hubs[0].GetComponent<AudioSource>());
        sounds.Add(second.GetComponent<AudioSource>());
    }

    private static void CopySound(AudioSource from, AudioSource to)
    {
        to.clip = from.clip;
        to.outputAudioMixerGroup = from.outputAudioMixerGroup;
        to.minDistance = from.minDistance;
        to.maxDistance = from.maxDistance;
        to.rolloffMode = from.rolloffMode;
        to.dopplerLevel = from.dopplerLevel;
        to.spatialBlend = from.spatialBlend;
        to.loop = from.loop;
        to.playOnAwake = from.playOnAwake;
        to.volume = from.volume;
    }
}
