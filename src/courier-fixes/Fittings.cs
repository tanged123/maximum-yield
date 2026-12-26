using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// Adds what the hull of the Courier and Bastion lacks: a radome over the pinched tip of the nose, window frames, posts and
/// wipers, probes, antennas, sensors and lights, and smooth skin over the gear pods and at the wing roots and strakes beside
/// the ramp, in the aircraft's livery. Nothing of the mod is hidden. Each part comes off with its hull section.
/// </summary>
internal static class Fittings
{
    private static ManualLogSource log;

    /// <summary>Returns what went wrong, or null. Without the Courier mod there is nothing to do.</summary>
    internal static string Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Type visuals = AccessTools.TypeByName("Japensou.NuclearOption.Superheavy.SuperheavyGroundVisuals");
        if (visuals == null) return null;
        MethodInfo attach = AccessTools.DeclaredMethod(visuals, "Attach");
        if (attach == null) return "the Courier mod is built differently";
        string problem = LiveryPaint.Find();
        if (problem != null) return problem;
        LooksView.Hook(harmony, attach, typeof(Fittings), nameof(AfterAttach), nameof(AfterPhysics));
        harmony.Patch(LiveryPaint.Refresh, postfix: new HarmonyMethod(typeof(Fittings), nameof(AfterPaint)));
        PartModel.Prepare("fittings.bin");
        return null;
    }

    private static void AfterAttach(Aircraft aircraft) => LooksView.Attach<FittingsView>(aircraft, "nose and fittings", log);

    private static void AfterPhysics(Aircraft __instance)
    {
        if (LooksView.OnlyShown(__instance)) AfterAttach(__instance);
    }

    private static void AfterPaint(MonoBehaviour __instance) => __instance.GetComponent<FittingsView>()?.Repaint();
}

/// <summary>The fittings of one aircraft.</summary>
internal sealed class FittingsView : LooksView
{
    /// <summary>Each part of the model, the hull section that carries it, and the share of the screen's height at which it goes.
    /// The mod calls the side of growing x left. "Side" parts are modelled for it and mirrored for the other.</summary>
    internal static readonly (string part, string section, float gone)[] Places =
    {
        ("Radome", "Nose_Belly", .002f), ("Windows", "Nose_Crown", .004f), ("Top", "ForwardFuselage_Crown", .01f), ("Belly", "ForwardFuselage_Belly", .02f),
        ("NoseSide", "Nose_Left", .02f), ("NoseSide", "Nose_Right", .02f), ("FrontSide", "ForwardFuselage_Left", .02f), ("FrontSide", "ForwardFuselage_Right", .02f),
        ("RearSide", "RearFuselage_Left", .02f), ("RearSide", "RearFuselage_Right", .02f),
        ("PodSide", "Core_Left", .004f), ("PodSide", "Core_Right", .004f), ("PodTailSide", "RearFuselage_Left", .004f), ("PodTailSide", "RearFuselage_Right", .004f),
        ("WingRootSide", "Core_Left", .004f), ("WingRootSide", "Core_Right", .004f),
        ("TailSide", "TailSpine_Left", .02f), ("TailSide", "TailSpine_Right", .02f), ("TailSkinSide", "TailSpine_Left", .006f), ("TailSkinSide", "TailSpine_Right", .006f),
    };

    private const string Shell = "NATIVE_Shell_";
    private readonly List<(MeshRenderer renderer, bool mirrored)> painted = new List<(MeshRenderer, bool)>();
    private Renderer[] windows;
    private bool inside;

    protected override string Bind()
    {
        PartModel model = PartModel.Get("fittings.bin");
        Transform[] all = AllParts();
        Material skin = all.OrderByDescending(t => t.name.StartsWith(Shell, StringComparison.Ordinal))
            .SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).FirstOrDefault(SkinDetail.IsPaint);
        if (skin == null) throw new InvalidOperationException("the hull's paint was not found");
        foreach ((string part, string section, float gone) in Places)
        {
            Transform carrier = all.FirstOrDefault(t => t.name == Shell + section);
            if (carrier == null) throw new InvalidOperationException("the hull section " + section + " was not found");
            bool mirrored = section.EndsWith("_Right", StringComparison.Ordinal);
            Transform holder = Holder(part, Owner.transform.position, carrier, mirrored);
            MeshRenderer[] versions = Enumerable.Range(0, 3).Select(i => Shape(holder, model, part + "." + i, skin)).ToArray();
            foreach (MeshRenderer version in versions)
                if (version.sharedMaterials.Length == 2) painted.Add((version, mirrored));
            SetVersions(holder.gameObject, versions.Select(r => new Renderer[] { r }).ToArray(), new[] { Math.Max(.15f, gone * 2f), Math.Max(.05f, gone * 1.5f), gone });
            if (part == "Windows") windows = versions;
        }
        Repaint();
        return Places.Length + " groups added";
    }

    /// <summary>Carries the hull's livery on over the painted parts.</summary>
    internal void Repaint()
    {
        if (!(LiveryPaint.On(Owner, out _) is LiveryPaint paint)) return;
        foreach ((MeshRenderer renderer, bool mirrored) in painted) paint.Put(renderer, HullPlace.Of(mirrored), HullPlace.Detail);
    }

    /// <summary>Seen from the pilot's seat, the posts would stand in the view.</summary>
    private void LateUpdate()
    {
        CameraStateManager view = SceneSingleton<CameraStateManager>.i;
        bool now = view != null && view.followingUnit == Owner && view.currentState == view.cockpitState;
        if (now == inside || windows == null) return;
        inside = now;
        foreach (Renderer version in windows)
            if (version != null) version.forceRenderingOff = now;
    }
}

/// <summary>
/// Where the fairings lie on the mod's livery sheets, as scale (x, y) and offset (z, w) for the packed places in the model:
/// metres along the aircraft as (y + 32) / 64 and up its side as (z + 8) / 32. The mod paints each side of the hull by
/// looking at it from the side; below the edge where a fairing begins, the model counts on round its skin.
/// </summary>
internal static class HullPlace
{
    /// <summary>The panels of SkinDetail at their true size.</summary>
    internal static readonly Vector4 Detail = new Vector4(64f / SkinDetail.Tile, 32f / SkinDetail.Tile, 0f, 0f);
    private const float Middle = .25f, Along = .00727f, Up = .01118f, Left = .8208f, Right = .63575f;

    /// <summary>The mirrored side is the one of falling x.</summary>
    internal static Vector4 Of(bool mirrored)
    {
        float along = mirrored ? -Along : Along;
        return new Vector4(64f * along, 32f * Up, Middle - 32f * along, (mirrored ? Right : Left) - 8f * Up);
    }
}
