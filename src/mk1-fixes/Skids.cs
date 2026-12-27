using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mk1Fixes;

/// <summary>
/// The three legs. The author built each from four plain cylinders in one light grey, which looks unfinished beside the rest of the
/// aircraft. They get a proper strut, a polished piston, an axle and a bolted foot in their place, and four finishes. Only
/// the meshes and materials change: the animation, the painted covers and the parts that touch the ground stay.
/// </summary>
internal static class Skids
{
    private const string Root = "PWMK1_VTOL_Supports", Ours = "Mk.1 skid, ";

    internal enum Finish { Painted, Polished, Steel, Inside }

    /// <summary>Colour, metal and gloss of each finish.</summary>
    internal static readonly Dictionary<Finish, (Color Colour, float Metal, float Gloss)> Finishes = new()
    {
        [Finish.Painted] = (new Color(0.30f, 0.31f, 0.33f), 0.35f, 0.45f),
        [Finish.Polished] = (new Color(0.78f, 0.79f, 0.80f), 1f, 0.86f),
        [Finish.Steel] = (new Color(0.42f, 0.41f, 0.40f), 0.85f, 0.55f),
        [Finish.Inside] = (new Color(0.33f, 0.34f, 0.33f), 0f, 0.25f),
    };

    /// <summary>Parts that are dressed: four of each leg, and the inner side of its two covers.</summary>
    internal const int Parts = 18;

    /// <summary>The new shape and finish for a part by its name, or no shape for one that only gets another finish.</summary>
    internal static (Shape Shape, Finish Finish)? For(string part)
    {
        bool front = part.EndsWith("_F") || part.EndsWith("_F_Inner");
        if (part.StartsWith("VTOL_Cylinder_")) return (Strut(), Finish.Painted);
        if (part.StartsWith("VTOL_Piston_")) return (Piston(), Finish.Polished);
        if (part.StartsWith("VTOL_PadAxle_")) return (Axle(), Finish.Steel);
        if (part.StartsWith("VTOL_PadCarrier_")) return (front ? Foot(0.115f, 0.125f, 0.15f).Box(new Vector3(0f, 0f, -0.145f), 0.05f, 0.30f, 0.05f) : Foot(0.275f, 0.43f, 0.21f), Finish.Painted);
        if (part.StartsWith("VTOL_Skin") && part.EndsWith("_Inner")) return (null, Finish.Inside);
        return null;
    }

    /// <summary>The outer tube, 92 cm long. Down is +z and forwards +y. Two braces lead back to the cover behind it.</summary>
    private static Shape Strut()
    {
        var shape = new Shape().Turned(new Vector3(0f, 0f, -0.46f), Vector3.zero, 20,
            0f, 0.05f, 0.02f, 0.084f, 0.10f, 0.084f, 0.115f, 0.068f, 0.38f, 0.068f, 0.39f, 0.078f, 0.43f, 0.078f, 0.44f, 0.068f,
            0.78f, 0.068f, 0.80f, 0.09f, 0.89f, 0.09f, 0.92f, 0.062f);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 low = new(side * 0.06f, -0.05f, 0.30f), high = new(side * 0.19f, -0.19f, -0.36f);
            shape.Rod(low, high, 0.021f).Turned(high, low, 10, 0f, 0.031f, 0.07f, 0.031f, 0.09f, 0.021f);
            shape.Box(new Vector3(side * 0.06f, -0.03f, 0.31f), 0.05f, 0.09f, 0.07f);
            // A hydraulic line down the front, with its clips.
            shape.Rod(new Vector3(side * 0.03f, 0.075f, -0.34f), new Vector3(side * 0.03f, 0.075f, 0.36f), 0.008f, 6);
        }
        foreach (float place in new[] { -0.28f, -0.04f, 0.20f }) shape.Box(new Vector3(0f, 0.073f, place), 0.09f, 0.022f, 0.022f);
        return shape.Box(new Vector3(0f, 0.088f, 0.39f), 0.10f, 0.05f, 0.06f);
    }

    /// <summary>The rod that slides out of it, 126 cm long, with a clamp for the axle at its lower end.</summary>
    private static Shape Piston() => new Shape().Turned(new Vector3(0f, 0f, -0.63f), Vector3.zero, 20,
        0f, 0.044f, 1.06f, 0.044f, 1.07f, 0.056f, 1.10f, 0.056f, 1.11f, 0.048f, 1.15f, 0.048f, 1.16f, 0.064f, 1.24f, 0.064f, 1.26f, 0.05f);

    /// <summary>The axle that the foot turns on, across the leg, with a nut at each end.</summary>
    private static Shape Axle() => new Shape().Turned(new Vector3(0f, 0f, -0.2f), Vector3.zero, 16,
            0f, 0.026f, 0.03f, 0.026f, 0.031f, 0.034f, 0.37f, 0.034f, 0.371f, 0.026f, 0.4f, 0.026f)
        .Turned(new Vector3(0f, 0f, -0.185f), Vector3.zero, 6, 0f, 0.044f, 0.03f, 0.044f)
        .Turned(new Vector3(0f, 0f, 0.185f), Vector3.zero, 6, 0f, 0.044f, 0.03f, 0.044f);

    /// <summary>
    /// The bracket between the axle and the ground cover, whose heights are measured from the old part's middle. Up is +z,
    /// across is x. It stands on the cover: the author's own part ended up to 20 cm above it. The front cover is shaped like
    /// a V, so that foot is narrow and gets a keel; the hind ones are flat and lower.
    /// </summary>
    private static Shape Foot(float top, float depth, float halfWidth)
    {
        float bottom = -depth, height = top + depth;
        var shape = new Shape().Box(new Vector3(0f, 0f, bottom + 0.012f), 2f * halfWidth, 0.30f, 0.024f)
            .Turned(new Vector3(0f, 0f, bottom), Vector3.forward, 16, 0f, 0.09f, 0.05f, 0.09f, 0.07f, 0.052f, height - 0.075f, 0.052f);
        foreach (float side in new[] { -1f, 1f })
        {
            // A cheek on each side of the clamp, wide at the plate and round at the axle.
            shape.Plate(new Vector3(0.011f, 0f, 0f), new Vector3(side * 0.095f, -0.12f, bottom), new Vector3(side * 0.095f, 0.12f, bottom),
                new Vector3(side * 0.095f, 0.06f, top - 0.05f), new Vector3(side * 0.095f, 0.03f, top), new Vector3(side * 0.095f, -0.03f, top), new Vector3(side * 0.095f, -0.06f, top - 0.05f));
            shape.Plate(new Vector3(0f, 0.009f, 0f), new Vector3(side * 0.10f, 0f, bottom + 0.02f), new Vector3(side * (halfWidth - 0.01f), 0f, bottom + 0.02f), new Vector3(side * 0.10f, 0f, bottom + height / 2f));
            foreach (float end in new[] { -0.11f, 0.11f })
                shape.Turned(new Vector3(side * (halfWidth - 0.03f), end, bottom + 0.022f), new Vector3(side * (halfWidth - 0.03f), end, 1f), 6, 0f, 0.021f, 0.02f, 0.021f);
        }
        return shape;
    }

    /// <summary>Dresses the legs of the aircraft's prefab, once. Returns how many parts changed.</summary>
    internal static int Dress(GameObject aircraft)
    {
        Transform legs = aircraft == null ? null : aircraft.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == Root);
        if (legs == null) return 0;
        var finishes = new Dictionary<Finish, Material>();
        int changed = 0;
        foreach (MeshRenderer renderer in legs.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (For(renderer.name) is not { } look || renderer.sharedMaterial == null || renderer.sharedMaterial.name.StartsWith(Ours)) continue;
            if (!finishes.TryGetValue(look.Finish, out Material material))
            {
                var (colour, metal, gloss) = Finishes[look.Finish];
                material = finishes[look.Finish] = new Material(renderer.sharedMaterial) { name = Ours + look.Finish };
                material.SetColor("_BaseColor", colour);
                material.SetFloat("_Metallic", metal);
                material.SetFloat("_Smoothness", gloss);
            }
            if (look.Shape != null && renderer.TryGetComponent(out MeshFilter filter)) filter.sharedMesh = look.Shape.ToMesh(renderer.name);
            renderer.sharedMaterial = material;
            changed++;
        }
        return changed;
    }
}
