using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using MaximumYield.Shared;
using UnityEngine;

namespace TankPack;

/// <summary>One vehicle as model/export.py writes it: where its parts turn, its shapes near and far, and its paint. Reading needs no Unity.</summary>
internal sealed class TankFile
{
    internal sealed class Shape
    {
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Corners;

        internal Bounds Bounds()
        {
            Vector3 low = Points[0], high = Points[0];
            foreach (Vector3 p in Points)
            {
                low = new Vector3(Math.Min(low.x, p.x), Math.Min(low.y, p.y), Math.Min(low.z, p.z));
                high = new Vector3(Math.Max(high.x, p.x), Math.Max(high.y, p.y), Math.Max(high.z, p.z));
            }
            return new Bounds((low + high) * .5f, high - low);
        }

        internal Shape Moved(Vector3 by) => new Shape { Points = Array.ConvertAll(Points, p => p + by), Normals = Normals, Places = Places, Corners = Corners };

        /// <summary>Facing backward.</summary>
        internal Shape Turned()
        {
            static Vector3 Around(Vector3 p) => new Vector3(-p.x, p.y, -p.z);
            return new Shape { Points = Array.ConvertAll(Points, Around), Normals = Array.ConvertAll(Normals, Around), Places = Places, Corners = Corners };
        }

        /// <param name="solid">For hits only, so it needs no paint.</param>
        internal Mesh Upload(string name, bool solid = false)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(Points);
            if (!solid)
            {
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Places);
            }
            mesh.SetTriangles(Corners, 0, true);
            if (!solid) mesh.RecalculateTangents();
            return mesh;
        }
    }

    internal sealed class Picture
    {
        internal string Use;
        internal bool Opaque, Linear;
        internal int Width, Height;
        /// <summary>Freed once the graphics card has them.</summary>
        internal NativeBytes Pixels;

        internal Texture2D Upload(string name)
        {
            var texture = new Texture2D(Width, Height, Opaque ? TextureFormat.DXT1 : TextureFormat.DXT5, true, Linear)
            {
                name = name + Use, hideFlags = HideFlags.DontUnloadUnusedAsset, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
            };
            texture.LoadRawTextureData(Pixels.At(0, Pixels.Length), Pixels.Length);
            texture.Apply(false, true);
            Pixels.Dispose();
            return texture;
        }
    }

    private const string Kind = "TANK1";

    /// <summary>Where each part turns, over the vehicle's own zero.</summary>
    internal readonly Dictionary<string, Vector3> Pivots = new Dictionary<string, Vector3>();
    /// <summary>Where shots leave, from the gun's pivot with the gun level.</summary>
    internal Vector3[] Shots;
    internal Dictionary<string, Shape> Near, Far, Solid;
    internal Picture[] Paint;

    /// <summary>Changes a part's shape, the simple one and the one for hits with it.</summary>
    internal void Change(string part, Func<Shape, Shape> how)
    {
        foreach (Dictionary<string, Shape> shapes in new[] { Near, Far, Solid })
            if (shapes.TryGetValue(part, out Shape shape)) shapes[part] = how(shape);
    }

    internal static TankFile Read(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file);
    }

    internal static TankFile Read(Stream packed)
    {
        using var plain = new BufferedStream(new GZipStream(packed, CompressionMode.Decompress), 1 << 16);
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(Kind.Length)) != Kind) throw new InvalidDataException("its file is of another kind");
        var tank = new TankFile();
        for (int n = reader.ReadByte(); n > 0; n--) tank.Pivots.Add(reader.ReadString(), Point(reader));
        tank.Shots = Points(reader, reader.ReadByte());
        tank.Near = Shapes(reader);
        tank.Far = Shapes(reader);
        tank.Solid = Shapes(reader);
        tank.Paint = new[] { ReadPicture(reader, "_BaseMap", true, false), ReadPicture(reader, "_BumpMap", false, true), ReadPicture(reader, "_MetallicGlossMap", false, true), ReadPicture(reader, "_OcclusionMap", true, true) };
        if (plain.ReadByte() >= 0) throw new InvalidDataException("its file is longer than expected");
        return tank;
    }

    private static Dictionary<string, Shape> Shapes(BinaryReader reader)
    {
        var shapes = new Dictionary<string, Shape>();
        for (int n = reader.ReadByte(); n > 0; n--) shapes.Add(reader.ReadString(), ReadShape(reader));
        return shapes;
    }

    private static Shape ReadShape(BinaryReader reader)
    {
        int count = reader.ReadUInt16();
        var shape = new Shape { Points = Points(reader, count), Normals = Points(reader, count), Places = new Vector2[count] };
        for (int i = 0; i < count; i++) shape.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        shape.Corners = new ushort[reader.ReadInt32()];
        Buffer.BlockCopy(Bytes(reader, shape.Corners.Length * 2), 0, shape.Corners, 0, shape.Corners.Length * 2);
        return shape;
    }

    private static Picture ReadPicture(BinaryReader reader, string use, bool opaque, bool linear) => new Picture
    {
        Use = use, Opaque = opaque, Linear = linear, Width = reader.ReadUInt16(), Height = reader.ReadUInt16(), Pixels = NativeBytes.From(reader.BaseStream, reader.ReadInt32(), "its file"),
    };

    private static Vector3 Point(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static Vector3[] Points(BinaryReader reader, int count)
    {
        var points = new Vector3[count];
        for (int i = 0; i < count; i++) points[i] = Point(reader);
        return points;
    }

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        byte[] data = reader.ReadBytes(count);
        return data.Length == count ? data : throw new EndOfStreamException("its file is cut off");
    }
}
