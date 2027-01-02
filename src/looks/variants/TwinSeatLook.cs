using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Variants;

/// <summary>
/// The J-20S, which our plugin Plane Variants makes from the J-20A: a canopy long enough for two seats and a higher back, in the J-20A's paint.
/// The J-20A's mod compares its model with a list of names and numbers of faces, so ours have the same and only their points lie elsewhere.
/// </summary>
internal sealed class TwinSeatLook : Look
{
    internal const string ModId = "reasonix.j20.single-dll";
    private const string Key = "MY_J20S", Hull = "hull.bin", Arch = "arch.bin";

    private static readonly Dictionary<string, (Color Colour, float Smooth)> paints = new Dictionary<string, (Color, float)> { ["frame"] = (new Color(.50f, .51f, .52f), .3f) };

    private static TwinSeatLook look;
    private readonly Part shape;
    private ReshapedHull hull;
    private Extras arch;
    private bool said;

    internal TwinSeatLook() => shape = new Part(this, "shape");

    internal override string Name => "J-20S";
    internal override string Folder => "j20s";
    internal override string Mod => ModId;
    internal override IEnumerable<string> Files => new[] { Hull, Arch };

    internal override IReadOnlyList<Switch> Switches { get; } = new[]
    {
        new Switch(Switch.Aircraft, "J-20S Weilong", "A longer canopy for two seats and a higher back."),
    };

    internal override void Start(Harmony harmony, Assembly mod)
    {
        look = this;
        hull = new ReshapedHull(At(Hull));
        arch = new Extras(At(Arch), Name, paints, Extras.On.Shapes);
        // Before the mod looks at the aircraft, because from then on it insists on the meshes that it found.
        harmony.Patch(Find.Method(typeof(Aircraft), nameof(Aircraft.Awake)), prefix: Find.Own(typeof(TwinSeatLook), nameof(BeforeAwake)));
    }

    internal override IEnumerable<bool> Steps() => Find.Aircraft(Key) == null ? base.Steps() : hull.Steps().Concat(arch.Steps());

    private static void BeforeAwake(Aircraft __instance)
    {
        if (__instance.definition == null || __instance.definition.jsonKey != Key) return;
        look.shape.Do(() => look.Wear(__instance));
    }

    private void Wear(Aircraft aircraft)
    {
        (MeshFilter Filter, Mesh Ours)[] found = hull.Find(aircraft, out string missing);
        missing ??= arch.Attach(aircraft, found[0].Filter.GetComponent<Renderer>(), new List<Renderer>());
        if (missing == null)
            foreach ((MeshFilter filter, Mesh ours) in found) filter.sharedMesh = ours;
        if (!said) Say(missing != null ? $"shape: {missing} changed in a new version of the mod, so it looks like a J-20A" : $"shape: {found.Length} longer pieces");
        said = true;
    }
}
