using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Looks;

/// <summary>
/// The picture on an aircraft's added shapes, where each panel has its own place. It goes on a copy of the hull's material, so that the
/// shapes look like the hull in every light. What the hull's material has for other places of its own picture is taken off.
/// </summary>
internal sealed class ShapeSheet
{
    private static readonly string[] colours = { "_Basecolor", "_BasecolorDmg", "_Livery", "_BaseMap" }, reliefs = { "_Normal", "_BumpMap" }, shines = { "_Metallic", "_MetallicGlossMap" }, others = { "_OcclusionMap", "_EmissionMap" };

    private readonly string aircraft, picture, bumps;
    private readonly float metal, smooth;
    private readonly Action<Exception> otherwise;
    private Material material;

    /// <param name="aircraft">For the names of what is made.</param>
    /// <param name="bumps">The file with its relief, or null if it is flat.</param>
    /// <param name="otherwise">Called if a file can't be read.</param>
    internal ShapeSheet(string aircraft, string picture, string bumps, float metal, float smooth, Action<Exception> otherwise)
    {
        this.aircraft = aircraft;
        this.picture = picture;
        this.bumps = bumps;
        this.metal = metal;
        this.smooth = smooth;
        this.otherwise = otherwise;
    }

    /// <summary>The material, made from the first hull that needs it. The picture comes a moment later.</summary>
    internal Material On(Renderer hull)
    {
        if (material != null) return material;
        material = new Material(hull.sharedMaterial) { name = $"Looks {aircraft} sheet" };
        var shine = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = $"Looks {aircraft} shine" };
        shine.SetPixels32(new Color32[] { new Color(metal, metal, metal, smooth) });
        shine.Apply(false, true);
        Put(shines, shine);
        Put(reliefs, null);
        Put(others, null);
        var sources = new List<Pictures.Source> { new Pictures.Source(picture, linear: false) };
        if (bumps != null) sources.Add(new Pictures.Source(bumps, linear: true));
        Pictures.Want(this, sources.ToArray(), () =>
        {
            Put(colours, Pictures.Get(picture));
            if (bumps != null) Put(reliefs, Pictures.Get(bumps));
        }, otherwise);
        return material;
    }

    private void Put(string[] slots, Texture2D texture)
    {
        foreach (string slot in slots.Where(material.HasTexture)) material.SetTexture(slot, texture);
    }
}
