using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace ErogeWeaponLooks;

/// <summary>One weapon as model/make.py writes it: the points of each part, and three block-compressed pictures. Reading needs no Unity.</summary>
internal sealed class WeaponFile
{
    internal sealed class Shape
    {
        /// <summary>The part's place under the prefab, such as "TailAxis/Fin/Tail".</summary>
        internal string Path;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Corners;

        /// <summary>Replaces what is in the mesh.</summary>
        internal void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Places);
            mesh.SetTriangles(Corners, 0, true);
            mesh.RecalculateTangents();
        }
    }

    internal sealed class Picture
    {
        internal bool Opaque, Linear;
        internal int Width, Height;
        internal byte[] Pixels;

        internal Texture2D Upload(string name)
        {
            var texture = new Texture2D(Width, Height, Opaque ? TextureFormat.DXT1 : TextureFormat.DXT5, true, Linear)
            {
                name = "Eroge Weapon Looks " + name, hideFlags = HideFlags.DontUnloadUnusedAsset, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
            };
            texture.LoadRawTextureData(Pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

    private const string Kind = "EWLK1";

    internal Shape[] Shapes;
    internal Picture Colour, Mask, Relief;

    internal static WeaponFile Read(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file);
    }

    internal static WeaponFile Read(Stream packed)
    {
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        plain.Position = 0;
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(Kind.Length)) != Kind) throw new InvalidDataException("its file is of another kind");
        var weapon = new WeaponFile { Shapes = new Shape[reader.ReadByte()] };
        for (int i = 0; i < weapon.Shapes.Length; i++) weapon.Shapes[i] = ReadShape(reader);
        weapon.Colour = ReadPicture(reader, opaque: true, linear: false);
        weapon.Mask = ReadPicture(reader, opaque: false, linear: true);
        weapon.Relief = ReadPicture(reader, opaque: false, linear: true);
        if (plain.Position != plain.Length) throw new InvalidDataException("its file is longer than expected");
        return weapon;
    }

    private static Shape ReadShape(BinaryReader reader)
    {
        var shape = new Shape { Path = reader.ReadString() };
        int points = reader.ReadUInt16();
        shape.Points = new Vector3[points];
        shape.Normals = new Vector3[points];
        shape.Places = new Vector2[points];
        for (int i = 0; i < points; i++) shape.Points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < points; i++) shape.Normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < points; i++) shape.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        shape.Corners = new ushort[reader.ReadInt32()];
        Buffer.BlockCopy(Bytes(reader, shape.Corners.Length * 2), 0, shape.Corners, 0, shape.Corners.Length * 2);
        return shape;
    }

    private static Picture ReadPicture(BinaryReader reader, bool opaque, bool linear) => new Picture
    {
        Opaque = opaque, Linear = linear, Width = reader.ReadUInt16(), Height = reader.ReadUInt16(), Pixels = Bytes(reader, reader.ReadInt32()),
    };

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        byte[] data = reader.ReadBytes(count);
        return data.Length == count ? data : throw new EndOfStreamException("its file is cut off");
    }
}
