using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;

namespace B52Looks;

/// <summary>Reads the files beside the plugin that model/export.py writes.</summary>
internal static class Data
{
    internal static string Folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

    internal static byte[] Unpack(string file)
    {
        using Stream packed = File.OpenRead(Path.Combine(Folder, file));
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

    internal sealed class Model
    {
        internal string Name;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[][] Parts;
    }

    /// <summary>Meshes by the name of the mesh they replace, with the faces for each of its materials.</summary>
    internal static Model[] ReadModels(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        var models = new Model[reader.ReadByte()];
        for (int m = 0; m < models.Length; m++)
        {
            var model = models[m] = new Model { Name = reader.ReadString() };
            int count = reader.ReadUInt16();
            model.Points = new Vector3[count];
            model.Normals = new Vector3[count];
            model.Places = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                model.Points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                model.Normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                model.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
            model.Parts = new ushort[reader.ReadByte()][];
            for (int p = 0; p < model.Parts.Length; p++)
            {
                var indices = model.Parts[p] = new ushort[reader.ReadInt32()];
                for (int i = 0; i < indices.Length; i++) indices[i] = reader.ReadUInt16();
            }
        }
        return models;
    }
}
