using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CourierFixes;

/// <summary>The livery an aircraft wears now, as the mod's own painter keeps it, to put on the painted parts of our models.</summary>
internal sealed class LiveryPaint
{
    private static Type painter;
    private static FieldInfo current, channel;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

    /// <summary>The mod's method that paints an aircraft again.</summary>
    internal static MethodInfo Refresh { get; private set; }

    /// <summary>Returns what went wrong, or null.</summary>
    internal static string Find()
    {
        painter = AccessTools.TypeByName("Japensou.NuclearOption.CurrentDamage.OwnedAirframePaint");
        if (painter == null) return "the Courier mod is built differently";
        Refresh = AccessTools.DeclaredMethod(painter, "Refresh");
        current = AccessTools.DeclaredField(painter, "Current");
        channel = AccessTools.DeclaredField(painter, "Channel");
        return Refresh == null || current == null || channel == null ? "the Courier mod paints its aircraft differently" : null;
    }

    /// <summary>Null before the aircraft is painted. Plain is true for the two liveries that paint gear and doors in one colour.</summary>
    internal static LiveryPaint On(Aircraft aircraft, out bool plain)
    {
        plain = false;
        Component paint = aircraft.GetComponent(painter);
        var livery = paint == null ? null : (LiveryData)current.GetValue(paint);
        if (livery == null) return null;
        plain = (int)channel.GetValue(paint) == 1;
        var result = new LiveryPaint();
        result.block.SetTexture("_BaseMap", livery.Texture);
        result.block.SetColor("_BaseColor", Color.white);
        result.block.SetFloat("_Smoothness", livery.Glossiness);
        return result;
    }

    /// <summary>Paints the second material of one of our parts, which is always the painted skin.</summary>
    internal void Put(MeshRenderer renderer, Vector4 place, Vector4 detail)
    {
        if (renderer == null) return;
        block.SetVector("_BaseMap_ST", place);
        block.SetVector("_DetailAlbedoMap_ST", detail);
        renderer.SetPropertyBlock(block, 1);
    }
}
