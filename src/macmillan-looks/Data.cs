using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace MacmillanLooks;

/// <summary>Reads the shapes that model/export.py writes.</summary>
internal static class Data
{
    /// <summary>A whole new mesh for one part of an aircraft.</summary>
    internal sealed class Part
    {
        /// <summary>The group of the mod's model that the part belongs to, and its name there.</summary>
        internal string Group, Name;

        /// <summary>How many points the mod's own mesh has.</summary>
        internal int Before;

        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Faces;
    }

    internal static Part[] ReadParts(string file)
    {
        using var reader = new BinaryReader(new GZipStream(File.OpenRead(Path.Combine(Plugin.Folder, file)), CompressionMode.Decompress));
        var all = new Part[reader.ReadUInt16()];
        for (int a = 0; a < all.Length; a++)
        {
            Part one = all[a] = new Part { Group = reader.ReadString(), Name = reader.ReadString(), Before = reader.ReadUInt16() };
            int count = reader.ReadUInt16();
            one.Points = Vectors(reader, count);
            one.Normals = Vectors(reader, count);
            one.Places = new Vector2[count];
            for (int i = 0; i < count; i++) one.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            one.Faces = new ushort[reader.ReadInt32()];
            for (int i = 0; i < one.Faces.Length; i++) one.Faces[i] = reader.ReadUInt16();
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
