using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// Puts our own engines on the Courier and Bastion in place of the mod's. Only the looks change: the cowl hangs where the
/// mod's hung, so it breaks off with its engine, and the fan sits on the pivot that the mod turns.
/// </summary>
internal static class NewEngines
{
    private static ManualLogSource log;

    /// <summary>Returns what went wrong, or null. Without the Courier mod there is nothing to do.</summary>
    internal static string Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Type visuals = AccessTools.TypeByName("Japensou.NuclearOption.Superheavy.SuperheavyGroundVisuals");
        if (visuals == null) return null;
        MethodInfo attach = AccessTools.DeclaredMethod(visuals, "Attach");
        if (attach == null) return "the Courier mod's engines have changed";
        string problem = LiveryPaint.Find();
        if (problem != null) return problem;
        LooksView.Hook(harmony, attach, typeof(NewEngines), nameof(AfterAttach), nameof(AfterPhysics));
        harmony.Patch(LiveryPaint.Refresh, postfix: new HarmonyMethod(typeof(NewEngines), nameof(AfterPaint)));
        PartModel.Prepare("engine.bin");
        return null;
    }

    private static void AfterAttach(Aircraft aircraft) => LooksView.Attach<EngineView>(aircraft, "engine model", log);

    private static void AfterPhysics(Aircraft __instance)
    {
        if (LooksView.OnlyShown(__instance)) AfterAttach(__instance);
    }

    private static void AfterPaint(MonoBehaviour __instance) => __instance.GetComponent<EngineView>()?.Repaint();
}

/// <summary>The eight new engines of one aircraft.</summary>
internal sealed class EngineView : LooksView
{
    private const string OldCowl = "GE87 Engine ", OldFan = "SHGT_FanPivot_";
    private const int Engines = 8;

    private readonly List<(MeshRenderer renderer, Vector4 place)> painted = new List<(MeshRenderer, Vector4)>();

    protected override string Bind()
    {
        PartModel model = PartModel.Get("engine.bin");
        Transform[] all = AllParts();
        for (int number = 1; number <= Engines; number++)
        {
            string name = "0" + number;
            Transform pivot = all.FirstOrDefault(t => t.name == OldFan + name);
            MeshRenderer[] cowls = all.Where(t => t.name.StartsWith(OldCowl + name + " LOD", StringComparison.Ordinal)).Select(t => t.GetComponent<MeshRenderer>()).Where(r => r != null).ToArray();
            Material skin = cowls.SelectMany(r => r.sharedMaterials).FirstOrDefault(SkinDetail.IsPaint);
            if (pivot == null || skin == null) throw new InvalidOperationException($"engine {number} was not found");

            Vector3 centre = Owner.transform.InverseTransformPoint(pivot.position);
            bool mirrored = EnginePlace.Mirrored(centre.x);
            Transform cowl = Holder("engine " + name, pivot.position, cowls[0].transform.parent, mirrored), fan = Holder("fan " + name, pivot.position, pivot);
            Vector4 place = EnginePlace.Of(centre.x, mirrored);
            var versions = new Renderer[EnginePlace.Shown.Length][];
            for (int i = 0; i < versions.Length; i++)
            {
                MeshRenderer body = Shape(cowl, model, "Cowl." + i, skin), blades = Shape(fan, model, "Fan." + i, skin);
                painted.Add((body, place));
                versions[i] = new Renderer[] { body, blades };
            }
            SetVersions(cowl.gameObject, versions, EnginePlace.Shown);
            Hide(cowls.Concat(pivot.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.transform.IsChildOf(fan))));
        }
        Repaint();
        return $"{Engines} engines, {Hidden.Count} old parts hidden";
    }

    /// <summary>Puts the aircraft's livery on the cowls.</summary>
    internal void Repaint()
    {
        if (!(LiveryPaint.On(Owner, out _) is LiveryPaint paint)) return;
        foreach ((MeshRenderer renderer, Vector4 place) in painted) paint.Put(renderer, place, EnginePlace.Detail);
    }
}

/// <summary>
/// Where the cowls lie on the mod's livery sheets, as scale (x, y) and offset (z, w) for the packed places in the model:
/// round the cowl from its top as 0 to 1, and metres along it as (y + 32) / 64. Measured on the mod's own meshes.
/// </summary>
internal static class EnginePlace
{
    /// <summary>How much of the screen's height an engine fills at least in its near, middle and far version.</summary>
    internal static readonly float[] Shown = { .10f, .03f, .003f };
    /// <summary>The panels of SkinDetail at their true size: 10 m round the cowl, and the 64 m that the packed place spans.</summary>
    internal static readonly Vector4 Detail = new Vector4(10f / SkinDetail.Tile, 64f / SkinDetail.Tile, 0f, 0f);
    private const float Round = .0825f, Top = .2623f, Along = .01587f, Inner = .42885f, Outer = .4007f;

    /// <summary>Engines hang in pairs, 10 and 14 m, and 23 and 27 m from the middle. The outer one of a pair has its strake away
    /// from the body, the inner one towards it; the model has it on the side of growing x.</summary>
    internal static bool Mirrored(float x)
    {
        float far = Math.Abs(x);
        bool outerOfPair = far > 25f || far > 12f && far < 18f;
        return outerOfPair != x > 0f;
    }

    internal static Vector4 Of(float x, bool mirrored)
    {
        float middle = Math.Abs(x) < 18f ? Inner : Outer;
        return new Vector4(mirrored ? -Round : Round, 64f * Along, mirrored ? Top + Round : Top, middle - 32f * Along);
    }
}
