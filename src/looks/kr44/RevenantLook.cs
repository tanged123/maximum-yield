using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Kr44;

/// <summary>A slimmer nose, a rounder hull and sharper paint for the KR-44 Revenant.</summary>
internal sealed class RevenantLook : Look
{
    internal const string ModId = "phantasm.kr44.revenant", Before = "tanged123.kr44looks";

    private static RevenantLook look;

    private readonly Part shapes, paint;

    internal RevenantLook()
    {
        shapes = new Part(this, "shapes");
        paint = new Part(this, "paint");
    }

    internal override string Name => "KR-44";
    internal override string Folder => "kr44";
    internal override string Mod => ModId;

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "KR-44 Revenant", "A slimmer nose, a rounder hull, and sharp panels, rivets and wear on all of its liveries.",
            new Earlier(Before, "Looks", "New shapes"), new Earlier(Before, "Looks", "New paint")),
    };

    /// <summary>What every KR-44 needs. The other liveries wait until one is worn.</summary>
    private static IEnumerable<string> Always => new[] { Paint.Colour, Paint.Relief, Paint.Gloss }.SelectMany(kind => Paint.Sheets.Select(sheet => Paint.File(kind, sheet))).Append(Shapes.File);

    internal override IEnumerable<string> Files => Always.Concat(Liveries.Names.Skip(1).SelectMany(livery => Paint.Sheets.Select(sheet => Paint.File(livery, sheet))));

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        harmony.Patch(AccessTools.Constructor(Find.Type(mod, "Pala144.Model")) ?? throw new MissingMethodException("Pala144.Model", ".ctor"), postfix: Find.Own(typeof(RevenantLook), nameof(AfterModel)));
        Liveries.Install(harmony, mod, this);
        Shapes.Install(harmony, mod, this);
        // Unpacked on other threads from now on, so that the game waits as little as possible when the mod builds its model.
        foreach (string file in Always) Looks.Files.Ahead(At(file));
    }

    /// <summary>The mod builds its model once. Every KR-44, in the hangar and in flight, is a copy of it.</summary>
    private static void AfterModel(object __instance)
    {
        look.shapes.Do(() => look.Say("shapes: " + Shapes.Change(Traverse.Create(__instance).Field<GameObject>("Prototype").Value.transform)));
        look.paint.Do(() => look.Say("paint: " + Paint.Change(__instance, look)));
    }
}
