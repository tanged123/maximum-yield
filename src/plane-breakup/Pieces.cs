using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlaneBreakup;

/// <summary>Reads what model/su35s.py wrote into the plugin.</summary>
internal static class Pieces
{
    /// <summary>A piece of the aircraft's skin, or what one sees inside an open end.</summary>
    internal sealed class Piece
    {
        /// <summary>The mod's shape it was cut from, and the game's part it comes off with. The part is empty for the middle of the aircraft.</summary>
        internal string Source, Part;
        internal bool Skin;
        /// <summary>For an inside: the parts that hide it as long as nothing is broken.</summary>
        internal string[] HiddenBy;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal Vector4[] Tangents;
        /// <summary>One list for each material of the mod's shape.</summary>
        internal int[][] Faces;

        internal Mesh Build()
        {
            var mesh = new Mesh { name = $"Plane Breakup {Source} {Part}", indexFormat = Points.Length > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetTangents(Tangents);
            mesh.SetUVs(0, Places);
            mesh.subMeshCount = Faces.Length;
            for (int i = 0; i < Faces.Length; i++) mesh.SetTriangles(Faces[i], i, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Lets go of the points and faces once the graphics card has them.</summary>
        internal void Forget()
        {
            Points = Normals = null;
            Places = null;
            Tangents = null;
            Faces = null;
        }
    }

    internal static byte[] Unpack(string file)
    {
        using Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(file) ?? throw new InvalidDataException(file + " is missing from the plugin");
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        return plain.ToArray();
    }

    internal static Piece[] Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        var pieces = new Piece[reader.ReadUInt16()];
        for (int p = 0; p < pieces.Length; p++)
        {
            var piece = pieces[p] = new Piece { Source = reader.ReadString(), Part = reader.ReadString(), Skin = reader.ReadByte() != 0 };
            piece.HiddenBy = reader.ReadString().Split(',');
            int count = reader.ReadInt32();
            piece.Points = new Vector3[count];
            piece.Normals = new Vector3[count];
            piece.Places = new Vector2[count];
            piece.Tangents = new Vector4[count];
            for (int i = 0; i < count; i++) piece.Points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++) piece.Normals[i] = new Vector3(Unit(reader), Unit(reader), Unit(reader));
            for (int i = 0; i < count; i++) piece.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++) piece.Tangents[i] = new Vector4(Unit(reader), Unit(reader), Unit(reader), Unit(reader));
            piece.Faces = new int[reader.ReadByte()][];
            for (int f = 0; f < piece.Faces.Length; f++)
            {
                piece.Faces[f] = new int[reader.ReadInt32()];
                for (int i = 0; i < piece.Faces[f].Length; i++) piece.Faces[f][i] = reader.ReadInt32();
            }
        }
        return pieces;
    }

    private static float Unit(BinaryReader reader) => reader.ReadInt16() / 32767f;

    /// <summary>A block-compressed square picture (BC7) with all its smaller sizes.</summary>
    internal static Texture2D Picture(byte[] data, string name)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        int size = reader.ReadUInt16();
        var picture = new Texture2D(size, size, TextureFormat.BC7, true, false) { name = name };
        picture.LoadRawTextureData(reader.ReadBytes(reader.ReadInt32()));
        picture.Apply(false, true);
        return picture;
    }
}
