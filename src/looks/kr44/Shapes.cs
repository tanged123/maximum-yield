using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Looks.Kr44;

/// <summary>
/// Swaps the outer shapes of the mod's model, and the frames that show inside when it is torn open, for the ones from model/shapes.py.
/// The parts, their places and their paint sheets stay the same, so damage, landing gear and liveries work as before.
/// </summary>
internal static class Shapes
{
    private sealed class Swap
    {
        /// <summary>The part of the model, and the object below it that has the shape.</summary>
        internal string Part, Name;

        /// <summary>How many corners the mod's own shape has, to notice another version of the mod. 0: a shape the mod doesn't have.</summary>
        internal int Replaces;

        internal Shape Shape;
    }

    internal const string File = "shapes.bin";

    // The gun's muzzle in the aircraft's space as the mod sets it, and how far the slimmer hull brings the gun inwards.
    private static readonly Vector3 Muzzle = new Vector3(0f, 1.097f, 6.298f) + 0.884f * new Vector3(0.9375f, 3.254f - 3.728f, 6.62f - 5.765f);
    private const float GunShift = 0.884f * 0.184f;

    private static Look look;
    private static Part gun;

    internal static void Install(Harmony harmony, Assembly mod, Look owner)
    {
        look = owner;
        gun = new Part(owner, "gun muzzle");
        harmony.Patch(Find.Method(mod, "Pala144.Stations", "Install"), postfix: Find.Own(typeof(Shapes), nameof(AfterStations)));
    }

    /// <summary>All shapes or none: a slim nose on the mod's wide hull would leave holes.</summary>
    internal static string Change(Transform model)
    {
        List<Swap> shapes = Read(Reader.Open(look.At(File)));
        var targets = new List<MeshFilter>();
        foreach (Swap shape in shapes)
        {
            Transform part = model.Find(shape.Part) ?? throw new InvalidDataException("no part " + shape.Part);
            if (shape.Replaces == 0)
            {
                targets.Add(null);
                continue;
            }
            MeshFilter found = part.Find(shape.Name) is Transform child ? child.GetComponent<MeshFilter>() : null;
            if (found == null || found.sharedMesh == null || found.sharedMesh.vertexCount != shape.Replaces)
                throw new InvalidDataException($"{shape.Part}/{shape.Name} is not the shape this plugin was made for");
            targets.Add(found);
        }
        Material dark = model.Find("Deck/Flight deck • Rubber").GetComponent<MeshRenderer>().sharedMaterial;

        for (int i = 0; i < shapes.Count; i++)
        {
            Mesh mesh = Build(shapes[i]);
            if (targets[i] == null)
            {
                Add(model.Find(shapes[i].Part), shapes[i].Name, mesh, dark);
                continue;
            }
            Mesh old = targets[i].sharedMesh;
            targets[i].sharedMesh = mesh;
            UnityEngine.Object.Destroy(old);
        }
        return shapes.Count + " parts changed";
    }

    private static void Add(Transform part, string name, Mesh mesh, Material material)
    {
        var added = new GameObject(name) { layer = part.gameObject.layer };
        added.transform.SetParent(part, false);
        added.AddComponent<MeshFilter>().sharedMesh = mesh;
        added.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    /// <summary>The mesh stays readable, because the mod cuts it up when the aircraft is damaged.</summary>
    private static Mesh Build(Swap swap) => swap.Shape.Fill(new Mesh { name = $"144 {swap.Part} {swap.Name}" });

    /// <summary>The mod has just set the muzzle beside its wide hull. The flash and the shots move inwards with our gun.</summary>
    private static void AfterStations(Aircraft a) => gun.Do(() =>
    {
        foreach (Gun one in a.GetComponentsInChildren<Gun>(true))
        {
            if (!(AccessTools.Field(typeof(Gun), "muzzles").GetValue(one) is Transform[] muzzles)) continue;
            foreach (Transform muzzle in muzzles)
                if (muzzle != null && (a.transform.InverseTransformPoint(muzzle.position) - Muzzle).sqrMagnitude < 1e-4f)
                    muzzle.position = a.transform.TransformPoint(Muzzle + Vector3.left * GunShift);
        }
    });

    private static List<Swap> Read(Reader file)
    {
        file.Kind("KR44");
        var swaps = new List<Swap>();
        for (int left = file.Short(); left > 0; left--)
        {
            var swap = new Swap { Part = file.Text(), Name = file.Text(), Replaces = file.Int() };
            int corners = file.Short(), indices = file.Int();
            swap.Shape = Shape.ReadMixed(file, corners);
            swap.Shape.Corners = new[] { file.Many<ushort>(indices) };
            swaps.Add(swap);
        }
        file.End();
        return swaps;
    }
}
