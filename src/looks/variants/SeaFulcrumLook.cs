using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Looks.Variants;

/// <summary>The navy paint of the MiG-29K, which our plugin Plane Variants makes from the MiG-29SMT. Its shapes are the MiG-29SMT's.</summary>
internal sealed class SeaFulcrumLook : Look
{
    private const string Key = "MY_MiG29K", Shared = "MiG29_livery_bdf_steel", Paint = "navy.bin";

    internal override string Name => "MiG-29K";
    internal override string Folder => "mig29k";
    internal override IEnumerable<string> Files => new[] { Paint };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "MiG-29K Fulcrum", "A navy blue-grey paint of its own."),
    };

    internal override void Start(Harmony harmony, Assembly mod) =>
        new LiveryPaint(this, material => material.StartsWith("MiG29_skin", StringComparison.Ordinal), new Dictionary<string, string> { [OwnPaint.Install(Key, Shared)] = Paint }, null, null).Install();
}
