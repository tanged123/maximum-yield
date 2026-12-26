using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace BomberLooks;

/// <summary>Reads the files that model/export.py writes.</summary>
internal static class Data
{
    internal static byte[] Unpack(string file)
    {
        using Stream packed = File.OpenRead(Path.Combine(Plugin.Folder, file));
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        return plain.ToArray();
    }

    /// <summary>One block-compressed square picture with all its smaller sizes.</summary>
    internal static (TextureFormat format, int size, byte[] pixels) ReadPicture(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        TextureFormat format = reader.ReadByte() == 7 ? TextureFormat.BC7 : TextureFormat.DXT5;
        int size = reader.ReadUInt16();
        return (format, size, reader.ReadBytes(reader.ReadInt32()));
    }

    internal static Texture2D Texture(byte[] data, string name, bool linear)
    {
        (TextureFormat format, int size, byte[] pixels) = ReadPicture(data);
        var texture = new Texture2D(size, size, format, true, linear) { name = name, anisoLevel = 8, filterMode = FilterMode.Trilinear };
        texture.LoadRawTextureData(pixels);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>Faces to add to one part of an aircraft.</summary>
    internal sealed class Addition
    {
        /// <summary>The part's place below the aircraft.</summary>
        internal string Path;

        /// <summary>How many points the mod's own mesh has.</summary>
        internal int Before;

        /// <summary>Which of the part's materials the new faces wear.</summary>
        internal int Material;

        internal Vector3[] Points, Normals;
        internal Vector2[] Places;

        /// <summary>Counted from our own first point.</summary>
        internal ushort[] Faces;

        /// <summary>Faces of the mod's own that get another place on the paint sheet: how far away, and which, by their number in the material.</summary>
        internal (Vector2 by, ushort[] faces)[] Moves;
    }

    internal static Addition[] ReadAdditions(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        var all = new Addition[reader.ReadByte()];
        for (int a = 0; a < all.Length; a++)
        {
            var one = all[a] = new Addition { Path = reader.ReadString(), Before = reader.ReadUInt16(), Material = reader.ReadByte() };
            int count = reader.ReadUInt16();
            one.Points = new Vector3[count];
            one.Normals = new Vector3[count];
            one.Places = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                one.Points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                one.Normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                one.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            one.Faces = new ushort[reader.ReadInt32()];
            for (int i = 0; i < one.Faces.Length; i++) one.Faces[i] = reader.ReadUInt16();
            one.Moves = new (Vector2, ushort[])[reader.ReadByte()];
            for (int m = 0; m < one.Moves.Length; m++)
            {
                var by = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var faces = new ushort[reader.ReadUInt16()];
                for (int i = 0; i < faces.Length; i++) faces[i] = reader.ReadUInt16();
                one.Moves[m] = (by, faces);
            }
        }
        return all;
    }

    /// <summary>A whole new mesh for one part of the B-1B.</summary>
    internal sealed class Replacement
    {
        /// <summary>The group of the mod's model that the part belongs to, and its name there.</summary>
        internal string Group, Name;

        /// <summary>How many points the mod's own mesh has.</summary>
        internal int Before;

        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Faces;

        /// <summary>How far each point moves when the part bends, for each way it can.</summary>
        internal (string name, Vector3[] moves)[] Bends;
    }

    internal static Replacement[] ReadReplacements(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        var all = new Replacement[reader.ReadUInt16()];
        for (int a = 0; a < all.Length; a++)
        {
            var one = all[a] = new Replacement { Group = reader.ReadString(), Name = reader.ReadString(), Before = reader.ReadUInt16() };
            int count = reader.ReadUInt16();
            one.Points = Vectors(reader, count);
            one.Normals = Vectors(reader, count);
            one.Places = new Vector2[count];
            for (int i = 0; i < count; i++) one.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            one.Faces = new ushort[reader.ReadInt32()];
            for (int i = 0; i < one.Faces.Length; i++) one.Faces[i] = reader.ReadUInt16();
            one.Bends = new (string, Vector3[])[reader.ReadByte()];
            for (int i = 0; i < one.Bends.Length; i++) one.Bends[i] = (reader.ReadString(), Vectors(reader, count));
        }
        return all;
    }

    private static Vector3[] Vectors(BinaryReader reader, int count)
    {
        var all = new Vector3[count];
        for (int i = 0; i < count; i++) all[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return all;
    }
}
