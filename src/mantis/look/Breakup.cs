using System;
using System.Collections.Generic;
using System.Linq;
using Mantis.Family;
using UnityEngine;
using static Mantis.Look.TearLines;

namespace Mantis.Look;

/// <summary>Cuts the skin of the Mantis and its variants along torn lines and sorts what one sees to the game's parts (<see cref="Wreckage"/>).</summary>
internal static class Breakup
{
    internal sealed class Shape
    {
        internal MeshFilter Whole;
        internal Mesh Rest;
        internal readonly List<(int Group, Mesh Mesh)> Pieces = new List<(int, Mesh)>();
    }

    /// <summary>What goes into a <see cref="Wreckage"/>.</summary>
    internal sealed class Plan
    {
        internal Aircraft Aircraft;
        internal readonly List<Shape> Cuts = new List<Shape>();
        internal readonly List<(Transform Thing, int Group)> Loose = new List<(Transform, int)>();
        internal readonly List<(UnitPart Part, int Group)> Parts = new List<(UnitPart, int)>();
        internal (Vector3 At, GameObject Fire)[] Stumps;
        internal Material Torn;
        internal int Tail = -1;
        internal AeroPart[] Carriers = Array.Empty<AeroPart>();
        internal GameObject HotAir;
    }

    private static Material torn;

    /// <summary>An aircraft that can't be cut flies all the same, and stays in one piece as the author's did.</summary>
    internal static void Try(string name, Action fit)
    {
        try
        {
            fit();
        }
        catch (Exception problem)
        {
            Plugin.Log.LogError($"The {name} doesn't come apart: {problem}");
        }
    }

    /// <summary>For the full-size ones, when nothing else changes their shape any more.</summary>
    /// <param name="wing">Where the wings break, which is further out on longer ones.</param>
    internal static void Fit(Aircraft aircraft, Aircraft donor, float wing = TearLines.Wing)
    {
        Transform prefab = aircraft.transform;
        Plan plan = Begin(aircraft, donor, prefab, 1f, wing);
        MeshFilter body = Skins.Body(prefab), intake = Skins.Named(prefab, "MQ53 | Dorsal intake").GetComponent<MeshFilter>(), fins = Skins.Named(prefab, "MQ53 | V-tail").GetComponent<MeshFilter>();
        Add(plan, body, prefab, Wings(wing).Append(TailLine));
        Add(plan, intake, prefab, new[] { TailLine });
        Add(plan, fins, prefab, Fins);
        body.sharedMesh.UploadMeshData(true);
        foreach ((MeshRenderer piece, Vector3 middle) in Skins.Pieces(prefab).ToArray())
        {
            Transform its = piece.transform;
            if (its == body.transform || its == intake.transform || its == fins.transform || Skins.IsUnder(its, "Landing Gear")) continue;
            if (piece.GetComponentInParent<UnitPart>(true).transform != prefab) continue; // it is on its part already
            if (plan.Loose.Any(one => its.IsChildOf(one.Thing))) continue;
            Transform hinge = Skins.Above(its, "wing_R", prefab) ?? Skins.Above(its, "wing_L", prefab); // the folding wings as a whole
            int group = GroupOf(middle, wing);
            if (hinge != null) plan.Loose.Add((hinge, hinge.name == "wing_R" ? WingR : WingL));
            else if (group >= 0) plan.Loose.Add((its, group));
        }

        GameObject middling = Fragments(donor, "nose"), small = Fragments(donor, "wing_L");
        foreach (AeroPart part in prefab.GetComponentsInChildren<AeroPart>(true))
        {
            plan.Parts.Add((part, part.name switch { "Wing_R" => WingR, "Wing_L" => WingL, "Ruddervator_R" => FinR, "Ruddervator_L" => FinL, _ => -1 }));
            if (part.transform != prefab) Methods.Field(typeof(UnitPart), "disintegrationEffects").SetValue(part, new[] { part.name.StartsWith("Wing_") ? middling : small });
        }
        plan.Tail = TailEnd;
        plan.Carriers = prefab.GetComponentsInChildren<AeroPart>(true).Where(part => part.name.StartsWith("Ruddervator_")).ToArray();
        if (plan.Carriers.Length != 2 || plan.Parts.Count(one => one.Group >= 0) != 4) throw new InvalidOperationException("its parts have other names now");
        aircraft.gameObject.AddComponent<Wreckage>().Set(plan);
    }

    /// <summary>For the small one, which has the Q-4D's parts under it.</summary>
    internal static void FitSmall(Aircraft aircraft, SmallSkin skin)
    {
        Transform prefab = aircraft.transform, root = skin.Root;
        Plan plan = Begin(aircraft, aircraft, root, Layout.Small, Layout.ShortWings.X(Layout.Carried.At.X));
        var cut = new HashSet<Transform>();
        void Take(string name, params Line[] lines)
        {
            MeshFilter shape = root.Find(name)?.GetComponent<MeshFilter>() ?? throw new InvalidOperationException($"no {name}");
            Add(plan, shape, root, lines);
            if (name.StartsWith("Hull")) shape.sharedMesh.UploadMeshData(true); // the others are the Mantis's too
            cut.Add(shape.transform);
        }
        Take("Hull", TailLine, NoseLine);
        Take("Hull_lod1", TailLine, NoseLine);
        Take("MQ53 | Dorsal intake", TailLine);
        Take("MQ53 | V-tail", Fins);
        plan.Loose.Add((skin.Hinges[0], WingR));
        plan.Loose.Add((skin.Hinges[1], WingL));
        foreach (MeshRenderer piece in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (cut.Contains(piece.transform) || skin.Hinges.Any(hinge => piece.transform.IsChildOf(hinge))) continue;
            Vector3 middle = root.InverseTransformPoint(piece.transform.TransformPoint(piece.GetComponent<MeshFilter>().sharedMesh.bounds.center));
            int group = middle.z > Nose ? NoseEnd : GroupOf(middle, float.MaxValue);
            if (group >= 0) plan.Loose.Add((piece.transform, group));
        }
        foreach (AeroPart part in prefab.GetComponentsInChildren<AeroPart>(true))
            plan.Parts.Add((part, part.name switch
            {
                "wingRoot_R" => WingR, "wing_R" => WingR, "wingRoot_L" => WingL, "wing_L" => WingL, "vstab_R" => FinR, "vstab_L" => FinL, "tail" => TailEnd, "nose" => NoseEnd, _ => -1
            }));
        plan.Tail = TailEnd;
        if (plan.Parts.Count(one => one.Group >= 0) != 8) throw new InvalidOperationException("the Q-4D's parts have other names now");
        aircraft.gameObject.AddComponent<Wreckage>().Set(plan);
    }

    private static Plan Begin(Aircraft aircraft, Aircraft donor, Transform frame, float size, float wing)
    {
        if (torn == null)
        {
            torn = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game has no Lit shader")) { name = "MQ53 torn metal" };
            torn.SetTexture("_BaseMap", Exhaust.Picture(TornMetal.Picture(), TornMetal.Size, TornMetal.Size, "MQ53_Torn"));
            torn.SetFloat("_Metallic", 0.3f);
            torn.SetFloat("_Smoothness", 0.25f);
        }
        FuelTank tank = donor.GetComponentsInChildren<FuelTank>(true).First(one => one.transform != donor.transform);
        var small = (GameObject)Methods.Field(typeof(FuelTank), "fireEffect").GetValue(tank);
        var large = (GameObject)Methods.Field(typeof(FuelTank), "fireEffect").GetValue(donor.GetComponent<FuelTank>());
        Vector3 At(float x, float y, float z) => aircraft.transform.InverseTransformPoint(frame.TransformPoint(new Vector3(x, y, z)));
        return new Plan
        {
            Aircraft = aircraft, Torn = torn, HotAir = Exhaust.Air(aircraft.GetComponentInChildren<JetNozzle>(true)).gameObject,
            Stumps = new[] { (At(wing, 0.05f, -1f), small), (At(-wing, 0.05f, -1f), small), (Vector3.zero, null), (Vector3.zero, null), (At(0f, 0.2f, Tail), large), (Vector3.zero, null) }
        };
    }

    private static GameObject Fragments(Aircraft donor, string part) =>
        ((GameObject[])Methods.Field(typeof(UnitPart), "disintegrationEffects").GetValue(donor.GetComponentsInChildren<UnitPart>(true).First(one => one.name == part))).First();

    /// <summary>Which group a small piece goes with, by its middle.</summary>
    internal static int GroupOf(Vector3 middle, float wing) =>
        middle.z < Tail ? Mathf.Abs(middle.x) < 0.55f ? TailEnd : middle.x > 0f ? FinR : FinL : Mathf.Abs(middle.x) > wing ? middle.x > 0f ? WingR : WingL : -1;

    private static void Add(Plan plan, MeshFilter shape, Transform frame, IEnumerable<Line> lines)
    {
        if (!shape.sharedMesh.isReadable) throw new InvalidOperationException($"{shape.name} can't be read");
        System.Numerics.Matrix4x4 there = Skins.Flat(frame.worldToLocalMatrix * shape.transform.localToWorldMatrix), back = Skins.Flat(shape.transform.worldToLocalMatrix * frame.localToWorldMatrix);
        (Sheet rest, List<(int Group, Sheet Piece)> pieces) = Cut(Skins.Read(shape.sharedMesh).Through(there), lines);
        var made = new Shape { Whole = shape, Rest = rest == null ? null : Skins.Make(rest.Through(back), shape.name + "_rest") };
        foreach ((int group, Sheet piece) in pieces) made.Pieces.Add((group, Skins.Make(piece.Through(back), $"{shape.name}_{group}")));
        plan.Cuts.Add(made);
    }
}
