using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.P220;

/// <summary>
/// Four repainted liveries for the P220 Primrose, with relief and gloss, and finer shapes for its coarsest parts. The wheels' hubs are painted
/// on a free corner of our livery sheets.
/// </summary>
internal sealed class PrimroseLook : Look
{
    internal const string Before = "tanged123.p220fixes";

    /// <summary>The aircraft's key in the game's encyclopedia, which its model is named after too.</summary>
    internal const string Key = "P220Primrose";

    private const string Skin = "P220_skin", Relief = "relief.bin", Gloss = "gloss.bin";

    private static readonly Dictionary<string, string> liveries = new Dictionary<string, string>
    {
        ["P220_livery_plink"] = "plink.bin", ["P220_livery_civil"] = "civil.bin", ["P220_livery_pala"] = "pala.bin", ["P220_livery_royal"] = "royal.bin",
    };

    internal override string Name => "P220";
    internal override string Folder => "p220";
    internal override IEnumerable<string> Files => liveries.Values.Append(Relief).Append(Gloss).Concat(Shapes.Files);

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "P220 Primrose", "Four new liveries with panels, rivets and wear, round tyres, rounder engines with new fans, detailed landing gear with covers, and wheel wells that fit the wheels.",
            new Earlier(Before, "Looks", "New paint"), new Earlier(Before, "Looks", "New wheels"), new Earlier(Before, "Looks", "New shapes")),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        Shapes.Install(harmony, this);
        new LiveryPaint(this, material => material.StartsWith(Skin, StringComparison.Ordinal), liveries, Relief, Gloss).Install();
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : Shapes.Steps();
}
