using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace Kr44Looks;

/// <summary>
/// Swaps the outer shapes of the mod's model, and the frames that show inside when it is torn open, for the ones from model/shapes.py.
/// The parts, their places and their paint sheets stay the same, so damage, landing gear and liveries work as before.
/// </summary>
internal static class Shapes
{
    internal sealed class Shape
    {
        /// <summary>The part of the model, and the object below it that has the shape.</summary>
        internal string Part, Name;

        /// <summary>How many corners the mod's own shape has, to notice another version of the mod. 0: a shape the mod doesn't have.</summary>
        internal int Replaces;

        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Triangles;
    }

    // The gun's muzzle in the aircraft's space as the mod sets it, and how far the slimmer hull brings the gun inwards.
    private static readonly Vector3 Muzzle = new Vector3(0f, 1.097f, 6.298f) + 0.884f * new Vector3(0.9375f, 3.254f - 3.728f, 6.62f - 5.765f);
    private const float GunShift = 0.884f * 0.184f;

    private static string file;

    internal static void Install(Harmony harmony, string folder)
    {
        file = Path.Combine(folder, "shapes.bin");
        harmony.Patch(AccessTools.Method("Pala144.Stations:Install"), postfix: new HarmonyMethod(typeof(Shapes), nameof(AfterStations)));
    }

    /// <summary>All shapes or none: a slim nose on the mod's wide hull would leave holes.</summary>
    internal static string Change(Transform model)
    {
        List<Shape> shapes = Read(PackedFile.Take(file));
        var targets = new List<MeshFilter>();
        foreach (Shape shape in shapes)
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
    private static Mesh Build(Shape shape)
    {
        var mesh = new Mesh { name = $"144 {shape.Part} {shape.Name}" };
        mesh.SetVertices(shape.Points);
        mesh.SetNormals(shape.Normals);
        mesh.SetUVs(0, shape.Places);
        mesh.SetTriangles(shape.Triangles, 0, true);
        mesh.RecalculateTangents();
        return mesh;
    }

    /// <summary>The mod has just set the muzzle beside its wide hull. The flash and the shots move inwards with our gun.</summary>
    private static void AfterStations(Aircraft a)
    {
        try
        {
            foreach (Gun gun in a.GetComponentsInChildren<Gun>(true))
            {
                if (!(AccessTools.Field(typeof(Gun), "muzzles").GetValue(gun) is Transform[] muzzles)) continue;
                foreach (Transform muzzle in muzzles)
                    if (muzzle != null && (a.transform.InverseTransformPoint(muzzle.position) - Muzzle).sqrMagnitude < 1e-4f)
                        muzzle.position = a.transform.TransformPoint(Muzzle + Vector3.left * GunShift);
            }
        }
        catch (Exception problem)
        {
            Plugin.Report("gun muzzle", problem);
        }
    }

    internal static List<Shape> Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false), Encoding.UTF8);
        if (reader.ReadUInt32() != 0x3434524B) throw new InvalidDataException("shapes.bin is not ours");
        var shapes = new List<Shape>();
        for (int left = reader.ReadUInt16(); left > 0; left--)
        {
            var shape = new Shape { Part = reader.ReadString(), Name = reader.ReadString(), Replaces = reader.ReadInt32() };
            int corners = reader.ReadUInt16(), indices = reader.ReadInt32();
            var numbers = new float[corners * 8];
            Buffer.BlockCopy(reader.ReadBytes(numbers.Length * 4), 0, numbers, 0, numbers.Length * 4);
            shape.Points = new Vector3[corners];
            shape.Normals = new Vector3[corners];
            shape.Places = new Vector2[corners];
            for (int i = 0, n = 0; i < corners; i++, n += 8)
            {
                shape.Points[i] = new Vector3(numbers[n], numbers[n + 1], numbers[n + 2]);
                shape.Normals[i] = new Vector3(numbers[n + 3], numbers[n + 4], numbers[n + 5]);
                shape.Places[i] = new Vector2(numbers[n + 6], numbers[n + 7]);
            }
            shape.Triangles = new ushort[indices];
            Buffer.BlockCopy(reader.ReadBytes(indices * 2), 0, shape.Triangles, 0, indices * 2);
            shapes.Add(shape);
        }
        return shapes;
    }
}
