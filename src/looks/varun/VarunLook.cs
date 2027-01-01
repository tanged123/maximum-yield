using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using Looks.Models;

namespace Looks.Varun;

/// <summary>
/// New shapes for the HF-30 Varun, and new paint for its six liveries, with relief and gloss. The two parts don't need each other:
/// if one can't be used, the other still goes in.
/// </summary>
internal sealed class VarunLook : Look
{
    private static readonly Switch wanted = new Switch(Switch.Aircraft, "HF-30 Varun",
        "Panels, hatches and wear in all six liveries, a longer nose, a landing gear with braces and brakes, equipment behind the seat, and aerials.");

    private const string Skin = "varun_Skin", Shapes = "shapes.looks", Relief = "relief.bin", Gloss = "gloss.bin";

    /// <summary>By the name of the mod's livery.</summary>
    internal static readonly string[] Liveries = { "bdf", "pala", "navy", "sea_mist", "blue_reef", "flight_test" };

    private Task<LooksFile> shapes;

    internal override string Name => "Varun";
    internal override string Folder => "varun";
    internal override IEnumerable<string> Files => Liveries.Select(name => name + ".bin").Append(Relief).Append(Gloss).Append(Shapes);
    internal override IReadOnlyList<Switch> Switches { get; } = new[] { wanted };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        string path = At(Shapes);
        shapes = Task.Run(() => LooksFile.Read(Reader.Open(path)));
        new LiveryPaint(this, material => material.StartsWith(Skin, StringComparison.Ordinal), Liveries.ToDictionary(name => $"varun_livery_{name}_data", name => name + ".bin"), Relief, Gloss).Install();
    }

    internal override void ModsPainted() => new Part(this, "shapes").Do(() =>
    {
        Say("has " + Dresser.Dress(shapes.GetAwaiter().GetResult()).Line);
        shapes = null;     // the unpacked file would stay in memory
    });
}
