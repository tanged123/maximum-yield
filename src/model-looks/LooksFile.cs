using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ModelLooks;

/// <summary>The new models of one mod, as model/looks.py writes them. Reading needs no Unity.</summary>
internal sealed class LooksFile
{
    internal sealed class Model
    {
        /// <summary>What it stands for: the old mesh's name, number of points and size.</summary>
        internal string Name;
        internal int OldPoints;
        internal Vector3 OldSize;
        /// <summary>The number of its sheet of paint. Below 0 it keeps the old material.</summary>
        internal int Sheet;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        /// <summary>The corners of the triangles, one list for each material.</summary>
        internal ushort[][] Corners;

        internal bool Fits(Vector3 size) => Near(size.x, OldSize.x) && Near(size.y, OldSize.y) && Near(size.z, OldSize.z);

        private static bool Near(float a, float b) => Math.Abs(a - b) <= .01f * Math.Max(Math.Abs(b), 1e-4f);

        /// <summary>No triangles: another model of this file shows this piece as well.</summary>
        internal bool Hidden => Corners.All(list => list.Length == 0);

        /// <summary>
        /// Some mods read a part's points in flight, such as the Dark Eagle's when its stages come apart, so ours stay readable where the old ones were.
        /// </summary>
        internal Mesh Build(bool readable)
        {
            var mesh = new Mesh { name = Name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Places);
            mesh.subMeshCount = Corners.Length;
            for (int i = 0; i < Corners.Length; i++) mesh.SetTriangles(Corners[i], i, true);
            mesh.RecalculateTangents();
            mesh.RecalculateUVDistributionMetrics();        // lets texture streaming judge how sharp the paint has to be
            mesh.UploadMeshData(!readable);
            return mesh;
        }
    }

    /// <summary>Three pictures by their numbers.</summary>
    internal struct Sheet
    {
        internal int Colour, Mask, Relief;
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
                name = name, hideFlags = HideFlags.DontUnloadUnusedAsset, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat,
            };
            texture.LoadRawTextureData(Pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

    private const string Kind = "LOOK1";

    internal string Name;
    internal Picture[] Pictures;
    internal Sheet[] Sheets;
    internal Model[] Models;

    internal static LooksFile Read(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Read(file);
    }

    internal static LooksFile Read(Stream packed)
    {
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        plain.Position = 0;
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(Kind.Length)) != Kind) throw new InvalidDataException("its file is of another kind");
        var looks = new LooksFile { Name = reader.ReadString(), Pictures = new Picture[reader.ReadByte()] };
        for (int i = 0; i < looks.Pictures.Length; i++)
        {
            looks.Pictures[i] = new Picture
            {
                Opaque = reader.ReadBoolean(), Linear = reader.ReadBoolean(), Width = reader.ReadUInt16(), Height = reader.ReadUInt16(), Pixels = Bytes(reader, reader.ReadInt32()),
            };
        }
        looks.Sheets = new Sheet[reader.ReadByte()];
        for (int i = 0; i < looks.Sheets.Length; i++) looks.Sheets[i] = new Sheet { Colour = reader.ReadByte(), Mask = reader.ReadByte(), Relief = reader.ReadByte() };
        looks.Models = new Model[reader.ReadUInt16()];
        for (int i = 0; i < looks.Models.Length; i++) looks.Models[i] = ReadModel(reader);
        if (plain.Position != plain.Length) throw new InvalidDataException("its file is longer than expected");
        return looks;
    }

    private static Model ReadModel(BinaryReader reader)
    {
        var model = new Model { Name = reader.ReadString(), OldPoints = reader.ReadInt32(), OldSize = Point(reader), Sheet = reader.ReadSByte() };
        int points = reader.ReadUInt16();
        model.Points = new Vector3[points];
        model.Normals = new Vector3[points];
        model.Places = new Vector2[points];
        for (int i = 0; i < points; i++) model.Points[i] = Point(reader);
        for (int i = 0; i < points; i++) model.Normals[i] = Point(reader);
        for (int i = 0; i < points; i++) model.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        model.Corners = new ushort[reader.ReadByte()][];
        for (int i = 0; i < model.Corners.Length; i++)
        {
            model.Corners[i] = new ushort[reader.ReadInt32()];
            Buffer.BlockCopy(Bytes(reader, model.Corners[i].Length * 2), 0, model.Corners[i], 0, model.Corners[i].Length * 2);
        }
        return model;
    }

    private static Vector3 Point(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        byte[] data = reader.ReadBytes(count);
        return data.Length == count ? data : throw new EndOfStreamException("its file is cut off");
    }
}
