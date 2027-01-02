using System;
using System.Collections.Generic;
using System.Linq;
using Mantis.Family;
using UnityEngine;

namespace Mantis.Look;

/// <summary>Puts the new nozzle on the Mantis and calms its hot air. The variants are copied from it afterwards and have both too.</summary>
internal static class Exhaust
{
    internal const string Old = "MQ53 | Circular exhaust";

    internal static void Put(Aircraft mantis)
    {
        Transform prefab = mantis.transform;
        OpenHull(Skins.Body(prefab));
        // In the old one's place: nothing can be added to an aircraft that lies in the mod's file, only changed.
        MeshRenderer piece = Skins.Named(prefab, Old);
        Material steel = new Material(Skins.Paint(prefab, "Exhaust")) { name = "MQ53 Nozzle" };
        steel.SetTexture("_BaseMap", Picture(Nozzle.Picture(), Nozzle.Width, Nozzle.Rows, "MQ53_Nozzle"));
        steel.SetColor("_BaseColor", Color.white);
        steel.SetFloat("_Metallic", 0.45f);
        steel.SetFloat("_Smoothness", 0.38f);
        piece.GetComponent<MeshFilter>().sharedMesh = Skins.Make(Nozzle.Shape().Through(Skins.Flat(piece.transform.worldToLocalMatrix * prefab.localToWorldMatrix)), "MQ53_Nozzle");
        piece.sharedMaterials = new[] { steel };

        JetNozzle nozzle = prefab.GetComponentInChildren<JetNozzle>(true) ?? throw new InvalidOperationException("it has no jet nozzle");
        // A small engine without an afterburner. It had the Q-4D's numbers, whose puffs are wider than this nozzle.
        Haze(nozzle, 0.45f, 0.7f, 0.22f, 0.16f).transform.position += Vector3.back * Nozzle.HazeBehind;
    }

    internal static Texture2D Picture(System.Numerics.Vector3[] points, int width, int rows, string name)
    {
        var picture = new Texture2D(width, rows, TextureFormat.RGBA32, true) { name = name, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat };
        picture.SetPixels(points.Select(one => new Color(one.X, one.Y, one.Z, 1f)).ToArray());
        picture.Apply(true, true);
        return picture;
    }

    /// <summary>Takes the lid off the hull's end. The hull stays readable, because the variants are cut from it.</summary>
    private static void OpenHull(MeshFilter body)
    {
        Mesh mesh = UnityEngine.Object.Instantiate(body.sharedMesh);
        mesh.name = "MQ53_Body";
        Vector3[] at = mesh.vertices;
        bool IsLid(int i) => Mathf.Abs(at[i].z - Nozzle.Lid) < 0.03f && new Vector2(at[i].x, at[i].y - Nozzle.Height).magnitude < Nozzle.LidRadius;
        int[] faces = mesh.GetTriangles(0);
        var kept = new List<int>(faces.Length);
        for (int i = 0; i < faces.Length; i += 3)
            if (!(IsLid(faces[i]) && IsLid(faces[i + 1]) && IsLid(faces[i + 2]))) kept.AddRange(new[] { faces[i], faces[i + 1], faces[i + 2] });
        if (kept.Count == faces.Length) throw new InvalidOperationException("the hull's end isn't where it was");
        mesh.SetTriangles(kept, 0, false);
        body.sharedMesh = mesh;
    }

    /// <summary>Sets how large and how strong the shimmer is, at idle and at full power. Exhaust Overhaul reads the same numbers.</summary>
    internal static ParticleSystem Haze(JetNozzle nozzle, float smallest, float largest, float idle, float full)
    {
        System.Reflection.FieldInfo field = Methods.Field(typeof(JetNozzle), "heatHaze");
        object haze = field.GetValue(nozzle);
        foreach ((string name, float value) in new[] { ("sizeMin", smallest), ("sizeMax", largest), ("opacityMin", idle), ("opacityMax", full) })
            Methods.Field(haze.GetType(), name).SetValue(haze, value);
        field.SetValue(nozzle, haze);
        return Air(nozzle);
    }

    internal static ParticleSystem Air(JetNozzle nozzle)
    {
        object haze = Methods.Field(typeof(JetNozzle), "heatHaze").GetValue(nozzle);
        return (ParticleSystem)Methods.Field(haze.GetType(), "system").GetValue(haze);
    }
}
