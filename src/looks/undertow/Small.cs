using System;
using System.Reflection;
using HarmonyLib;
using MaximumYield.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace Looks.Undertow;

/// <summary>The torpedoes' parachute and the sonobuoys with their drogue, from small.bin.</summary>
internal static class Small
{
    private static readonly string[] BuoyParts = { "Canister", "Collar", "Cap", "Aerial", "Transducer" };

    private static UndertowLook look;
    private static ModelFile file;
    private static FieldInfo canopy, lines, chutePaint;
    private static Mesh drogue;
    private static Material drogueCloth, buoyPaint;
    private static readonly Mesh[] buoy = new Mesh[BuoyParts.Length];
    private static bool buoysOff;

    internal static void Install(Harmony harmony, Assembly undertow, UndertowLook owner)
    {
        look = owner;
        Type chute = Find.Type(undertow, "Undertow.Content.TorpedoParachute"), visual = Find.Type(undertow, "Undertow.Content.SonobuoyVisual");
        canopy = Find.Field(chute, "canopyMesh");
        lines = Find.Field(chute, "linesMesh");
        chutePaint = Find.Field(chute, "material");
        MethodInfo shared = Find.Method(chute, "EnsureShared"), body = Find.Method(visual, "MakeBody");
        file = ModelFile.Read(new Reader(NativeBytes.Unpack(Assembly.GetExecutingAssembly().GetManifestResourceStream("small.bin"), "small.bin"), "small.bin"));
        harmony.Patch(shared, prefix: Find.Own(typeof(Small), nameof(Parachute)));
        harmony.Patch(body, postfix: Find.Own(typeof(Small), nameof(Buoy)));
    }

    /// <summary>Undertow makes its shared parachute when these are empty, so filling them first is enough.</summary>
    private static void Parachute()
    {
        if ((Material)chutePaint.GetValue(null) != null) return;
        try
        {
            Mesh top = file.Mesh("Canopy"), cords = file.Mesh("Lines");
            Material paint = file.Material("chute");
            canopy.SetValue(null, top);
            lines.SetValue(null, cords);
            chutePaint.SetValue(null, paint);
        }
        catch (Exception e)
        {
            look.Once("Undertow's own parachute stays: " + e);
        }
    }

    /// <summary>Puts our shapes on the objects that Undertow made and moves, so its floating, sinking and unfolding go on as before.</summary>
    private static void Buoy(Transform parent, string name)
    {
        if (buoysOff) return;
        try
        {
            Transform root = null;
            for (int i = parent.childCount - 1; i >= 0 && root == null; i--)
                if (parent.GetChild(i).name == name) root = parent.GetChild(i);
            if (root == null) return;
            if (buoyPaint == null) Load();
            for (int i = 0; i < BuoyParts.Length; i++) Wear(root.Find(BuoyParts[i]), buoy[i], buoyPaint);
            Transform chute = root.Find("Drogue");
            if (chute == null) return;                      // the encyclopedia shows a floating buoy without it
            foreach (Transform part in chute)
                if (part.name == "Shroud") part.GetComponent<Renderer>().forceRenderingOff = true;
            Transform cloth = chute.Find("Canopy");
            Wear(cloth, drogue, drogueCloth);
            cloth.localPosition = Vector3.zero;
        }
        catch (Exception e)
        {
            buoysOff = true;
            look.Once("Undertow's own sonobuoys stay: " + e);
        }
    }

    private static void Load()
    {
        for (int i = 0; i < BuoyParts.Length; i++) buoy[i] = file.Mesh("Buoy " + BuoyParts[i]);
        drogue = file.Mesh("Drogue");
        drogueCloth = file.Material("drogue");
        buoyPaint = file.Material("buoy");
    }

    private static void Wear(Transform part, Mesh mesh, Material paint)
    {
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.localScale = Vector3.one;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = ShadowCastingMode.On;
    }
}
