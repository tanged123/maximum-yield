using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace LightCarrier;

/// <summary>The ship as model/export.py writes it: a mesh for each of its parts, near and far, and blocks for wheels and shells to meet. Reading needs no Unity.</summary>
internal sealed class CarrierFile
{
    internal sealed class Shape
    {
        /// <summary>The object of the game's ship that wears it.</summary>
        internal string Part;
        internal bool Far;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal Color32[] Colours;
        internal readonly List<(string Paint, int[] Corners)> Faces = new List<(string, int[])>();

        internal Mesh Upload()
        {
            var mesh = new Mesh { name = "Light Carrier " + Part, hideFlags = HideFlags.DontUnloadUnusedAsset, subMeshCount = Faces.Count };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Places);
            mesh.SetColors(Colours);
            for (int i = 0; i < Faces.Count; i++) mesh.SetTriangles(Faces[i].Corners, i, true);
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    internal sealed class Block
    {
        internal string Part;
        internal Vector3[] Points;
        internal int[] Corners;

        internal Mesh Upload()
        {
            var mesh = new Mesh { name = "Light Carrier block", hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(Points);
            mesh.SetTriangles(Corners, 0, true);
            return mesh;
        }
    }

    private const string Kind = "CARRIER1";

    /// <summary>More than the file holds of anything. A damaged one could otherwise ask for all of the memory.</summary>
    private const int Most = 1 << 20;

    internal readonly List<Shape> Shapes = new List<Shape>();
    internal readonly List<Block> Blocks = new List<Block>();

    internal static CarrierFile Read(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file);
    }

    internal static CarrierFile Read(Stream packed)
    {
        using var plain = new BufferedStream(new GZipStream(packed, CompressionMode.Decompress), 1 << 16);
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(Kind.Length)) != Kind) throw new InvalidDataException("carrier.bin is of another kind");
        var ship = new CarrierFile();
        for (int n = Count(reader); n > 0; n--) ship.Shapes.Add(ReadShape(reader));
        for (int n = Count(reader); n > 0; n--) ship.Blocks.Add(new Block { Part = reader.ReadString(), Points = Points(reader), Corners = Corners(reader) });
        if (plain.ReadByte() >= 0) throw new InvalidDataException("carrier.bin is longer than expected");
        return ship;
    }

    private static Shape ReadShape(BinaryReader reader)
    {
        var shape = new Shape { Part = reader.ReadString(), Far = reader.ReadByte() != 0 };
        int count = Count(reader);
        shape.Points = new Vector3[count];
        shape.Normals = new Vector3[count];
        shape.Places = new Vector2[count];
        shape.Colours = new Color32[count];
        for (int i = 0; i < count; i++)
        {
            shape.Points[i] = Point(reader);
            shape.Normals[i] = Point(reader);
            shape.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        }
        for (int i = 0; i < count; i++) shape.Colours[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
        for (int n = reader.ReadByte(); n > 0; n--) shape.Faces.Add((reader.ReadString(), Corners(reader)));
        return shape;
    }

    private static int Count(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        return count >= 0 && count <= Most ? count : throw new InvalidDataException("carrier.bin is damaged");
    }

    private static Vector3 Point(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static Vector3[] Points(BinaryReader reader)
    {
        var points = new Vector3[Count(reader)];
        for (int i = 0; i < points.Length; i++) points[i] = Point(reader);
        return points;
    }

    private static int[] Corners(BinaryReader reader)
    {
        var corners = new int[Count(reader)];
        for (int i = 0; i < corners.Length; i++) corners[i] = reader.ReadInt32();
        return corners;
    }
}
