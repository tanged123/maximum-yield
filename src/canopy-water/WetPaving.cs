using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace CanopyWater;

/// <summary>
/// Lays Dawn's wet ground over runways, taxiways and roads. Dawn made it for the terrain, but looks for a terrain shader that
/// game 0.35 has renamed, so it never shows. The terrain itself stays dry: its pieces have up to 1.5 million triangles each and
/// would be drawn a second time, while the paving of a whole airbase has a few thousand.
/// </summary>
internal sealed class WetPaving
{
    /// <summary>Concrete is also on walls and hangars, so it only counts on an object that has one of the others.</summary>
    private const string Concrete = "runway1";
    private static readonly HashSet<string> Paving = new() { "asphalt", "road_2lane", "road_2lane_b", "road_4lane", "roads1", "concrete_paving" };

    /// <summary>Seconds of full rain until the ground is wet, and dry seconds until it is dry again. Dawn's own numbers.</summary>
    private const float Soaks = 35f, Dries = 180f;

    /// <summary>After the painted lines and dirt (2450 at most), before the sky.</summary>
    private const int Queue = 2460;

    private static readonly int WetnessId = Shader.PropertyToID("_Wetness"), RainId = Shader.PropertyToID("_Rain"),
        SunDirId = Shader.PropertyToID("_SunDir"), SunColorId = Shader.PropertyToID("_SunColor"), SkyColorId = Shader.PropertyToID("_SkyColor"),
        FogId = Shader.PropertyToID("_FogDensity"), TimeId = Shader.PropertyToID("_RippleTime"), FadeId = Shader.PropertyToID("_WetFade");

    private static WetPaving active;

    private readonly struct Slab
    {
        internal readonly MeshRenderer Renderer;
        internal readonly Mesh Mesh;
        internal readonly int[] Slots;
        internal Slab(MeshRenderer renderer, Mesh mesh, int[] slots) { Renderer = renderer; Mesh = mesh; Slots = slots; }
    }

    private readonly ManualLogSource log;
    private readonly MethodInfo light, update;
    private readonly Func<Shader> shader;
    private readonly List<Slab> slabs = new();
    private MaterialPropertyBlock look;
    private Material water;
    private Transform map;
    private float wet;
    private bool failed;

    internal WetPaving(Assembly[] loaded, ManualLogSource log)
    {
        this.log = log;
        Assembly core = loaded.First(a => a.GetName().Name == "DawnVisualPack.Core");
        const string visuals = "BoscaliSummer.Features.Weather.Visuals.";
        Type ground = core.GetType(visuals + "TerrainRainDressing", true);
        light = RainOnly.Method(ground, "SetLighting");
        update = RainOnly.Method(ground, "Update");
        shader = (Func<Shader>)Delegate.CreateDelegate(typeof(Func<Shader>), RainOnly.Method(core.GetType(visuals + "CanopyShaderBundle", true), "GetTerrainShader"));
    }

    /// <summary>Dawn calls both methods once a frame while its "wet ground" setting is on and a mission runs.</summary>
    internal void Install(Harmony harmony)
    {
        active = this;
        harmony.Patch(light, postfix: new HarmonyMethod(typeof(WetPaving), nameof(Light)));
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(WetPaving), nameof(AfterDawn)));
    }

    private static void Light(Vector3 sunDirWorld, Color sun, Color sky, float fog, float time)
    {
        MaterialPropertyBlock look = active.look ??= new MaterialPropertyBlock();
        Vector3 toSun = sunDirWorld.normalized;
        look.SetVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, 0f));
        look.SetColor(SunColorId, sun);
        look.SetColor(SkyColorId, sky);
        look.SetFloat(FogId, Mathf.Max(0f, fog));
        look.SetFloat(TimeId, time);
    }

    private static void AfterDawn(Transform mapRoot, Camera camera, float rain, float deltaTime, bool wetEnabled)
    {
        WetPaving paving = active;
        if (paving.failed) return;
        try
        {
            paving.Draw(mapRoot, camera, wetEnabled ? Mathf.Clamp01(rain) : 0f, deltaTime);
        }
        catch (Exception e)
        {
            paving.failed = true;
            paving.log.LogError($"Runways and roads stay dry. {e}");
        }
    }

    private void Draw(Transform mapRoot, Camera camera, float rain, float seconds)
    {
        if (mapRoot == null || camera == null || look == null) return;
        if (map != mapRoot)
        {
            map = mapRoot;
            wet = rain;
            Find();
        }
        wet = Wetter(wet, rain, seconds);
        if (wet <= 0.001f || slabs.Count == 0) return;
        if (water == null)
        {
            Shader wetGround = shader();
            if (wetGround == null || !wetGround.isSupported) throw new InvalidOperationException("Dawn's wet ground can't be drawn on this graphics card");
            water = new Material(wetGround) { name = "Wet paving", hideFlags = HideFlags.HideAndDontSave, renderQueue = Queue };
        }

        Vector3 eye = camera.transform.position;
        float reach = Reach(eye.y - map.position.y);
        look.SetFloat(WetnessId, wet);
        look.SetFloat(RainId, rain);
        look.SetVector(FadeId, new Vector4(reach * 0.65f, reach, 0f, 0f));
        foreach (Slab slab in slabs)
        {
            // isVisible leaves out what the camera doesn't see, and also what has been destroyed or swapped for a simpler model.
            MeshRenderer renderer = slab.Renderer;
            if (renderer == null || !renderer.enabled || renderer.forceRenderingOff || !renderer.isVisible || renderer.bounds.SqrDistance(eye) >= reach * reach) continue;
            Matrix4x4 place = renderer.localToWorldMatrix;
            foreach (int slot in slab.Slots)
                Graphics.DrawMesh(slab.Mesh, place, water, renderer.gameObject.layer, camera, slot, look, ShadowCastingMode.Off, false);
        }
    }

    internal static float Wetter(float wet, float rain, float seconds) => Mathf.MoveTowards(wet, rain, seconds / (rain > wet ? Soaks : Dries));

    /// <summary>How far out the ground looks wet, in metres, by the height of the camera.</summary>
    internal static float Reach(float height) => Mathf.Min(26000f, 3500f + 2f * Mathf.Max(0f, height));

    private void Find()
    {
        slabs.Clear();
        var materials = new List<Material>();
        foreach (MeshRenderer renderer in map.GetComponentsInChildren<MeshRenderer>())
        {
            renderer.GetSharedMaterials(materials);
            int[] slots = PavedSlots(materials.ConvertAll(m => m == null ? "" : m.name));
            if (slots.Length == 0 || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
            Mesh mesh = filter.sharedMesh;
            slots = Array.FindAll(slots, slot => slot < mesh.subMeshCount);
            slabs.Add(new Slab(renderer, mesh, slots));
        }
        log.LogInfo($"Runways and roads that get wet on this map: {slabs.Count} pieces");
    }

    /// <summary>Which of an object's materials lie on the ground. None on buildings.</summary>
    internal static int[] PavedSlots(IReadOnlyList<string> materials)
    {
        if (!materials.Any(Paving.Contains)) return Array.Empty<int>();
        return Enumerable.Range(0, materials.Count).Where(i => Paving.Contains(materials[i]) || materials[i] == Concrete).ToArray();
    }
}
