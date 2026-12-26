using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ShipDamage;

/// <summary>
/// Shows where a ship was hit. Vanilla ships are 20 to 30 parts that each burn, smoke and shatter on their own. Most
/// ships of the naval mod are five long slices whose smoke always rises from the same five places. Its compartments know
/// where each hit landed, so this starts the game's own smoke, fire and debris there (<see cref="CompartmentFires"/>),
/// and blows the weapons off that stood on top (<see cref="WeaponMounts"/>).
/// It only changes what is seen: it runs on every player's PC from damage the game already shares, deals none itself,
/// and only takes weapons off that the game has put out of action.
/// </summary>
internal static class BattleDamage
{
    private static FieldInfo cellsOf, zoneOf, bandOf, extentOf;

    internal static void Install(Harmony harmony, Assembly naval)
    {
        Type hull = naval.GetType("Teton.Runtime.HullIntegrity", throwOnError: true);
        zoneOf = Reflect.Field(naval.GetType("Teton.Runtime.FleetHullCell", throwOnError: true), "Zone");
        bandOf = Reflect.Field(zoneOf.FieldType, "Band");
        extentOf = Reflect.Field(zoneOf.FieldType, "Extent");
        cellsOf = Reflect.Field(hull, "cells");
        harmony.Patch(
            AccessTools.DeclaredMethod(hull, "Bind") ?? throw new MissingMethodException("HullIntegrity.Bind"),
            postfix: new HarmonyMethod(typeof(BattleDamage), nameof(AfterBind)));
    }

    // The mod has just divided a new ship into compartments.
    private static void AfterBind(object __instance, Ship ship)
    {
        if (GameManager.IsHeadless) return;
        try
        {
            List<Compartment> compartments = AboveWater((IEnumerable)cellsOf.GetValue(__instance));
            if (compartments.Count == 0) return;
            var fires = new ShipFires(ship);
            CompartmentFires.Watch(compartments, fires);
            WeaponMounts.Watch(ship, compartments, fires);
        }
        catch (Exception e)
        {
            Plugin.Log?.LogError($"No fires or lost weapons on {ship.definition?.jsonKey}: {e}");
        }
    }

    /// <summary>
    /// Runs a visual reaction to damage. An error in one must never reach the game's own damage code, which would then
    /// skip the rest of the hit, so the first one is logged and ends that reaction.
    /// </summary>
    internal static Action Safely(Action react)
    {
        bool failed = false;
        return () =>
        {
            if (failed) return;
            try
            {
                react();
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log?.LogError($"Stopped showing some battle damage: {e}");
            }
        };
    }

    internal static List<Compartment> AboveWater(IEnumerable cells)
    {
        var result = new List<Compartment>();
        foreach (UnitPart cell in cells)
        {
            object zone = zoneOf.GetValue(cell);
            bool atTheWaterline = (int)bandOf.GetValue(zone) == 0;
            if (!atTheWaterline) result.Add(new Compartment(cell, (Vector3)extentOf.GetValue(zone)));
        }
        return result;
    }
}

/// <summary>One of the naval mod's compartments: a box around <see cref="Part"/>'s position.</summary>
internal sealed class Compartment
{
    internal readonly UnitPart Part;
    internal readonly Vector3 HalfSize;

    internal Compartment(UnitPart part, Vector3 halfSize)
    {
        Part = part;
        HalfSize = halfSize;
    }

    internal bool Destroyed => Part.hitPoints <= 0f;

    /// <summary>How far a point, given relative to the compartment's centre, is from its box.</summary>
    internal float Distance(Vector3 point) => new Vector3(
        Mathf.Max(0f, Mathf.Abs(point.x) - HalfSize.x),
        Mathf.Max(0f, Mathf.Abs(point.y) - HalfSize.y),
        Mathf.Max(0f, Mathf.Abs(point.z) - HalfSize.z)).magnitude;

    /// <summary>
    /// A place at deck height on the ship's side, where a fire can be seen. <paramref name="along"/> runs from -1 at the
    /// compartment's after end to 1 at its forward end.
    /// </summary>
    internal static Vector3 DeckEdge(Vector3 halfSize, float centreX, float along)
    {
        float outward = Mathf.Abs(centreX) < 0.5f ? 0f : Mathf.Sign(centreX);
        return new Vector3(outward * halfSize.x * 0.9f, halfSize.y, along * halfSize.z * 0.8f);
    }
}
