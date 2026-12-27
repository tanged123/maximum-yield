using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

namespace Su25Fixes;

/// <summary>Reads the files inside the plugin that model/export.py writes.</summary>
internal static class Data
{
    internal static byte[] Unpack(string file)
    {
        using Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(file) ?? throw new InvalidDataException(file + " is missing from the plugin");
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

    /// <summary>One shape: which part it belongs to, and whether it wears the skin or the landing gear's own paint.</summary>
    internal sealed class Model
    {
        internal string Name, Part;
        internal bool Skin;
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[] Faces;

        internal Mesh Build()
        {
            var mesh = new Mesh { name = "Su-25 Fixes " + Name };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Places);
            mesh.SetTriangles(Faces, 0, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>Lets go of the points and faces once the graphics card has them.</summary>
        internal void Forget()
        {
            Points = Normals = null;
            Places = null;
            Faces = null;
        }
    }

    /// <summary>The shapes of one file. They are read in the background and built one at a time, or all at once for an aircraft that can't wait.</summary>
    internal sealed class Stock
    {
        private readonly List<(Model model, Mesh mesh)> built = new List<(Model, Mesh)>();
        private Task<Model[]> reading;

        internal Stock(string file) => reading = Task.Run(() => ReadModels(Unpack(file)));

        internal bool Read => reading.IsCompleted;

        internal List<(Model model, Mesh mesh)> All
        {
            get
            {
                while (BuildNext()) { }
                return built;
            }
        }

        /// <summary>Builds one shape. Returns false when all are there.</summary>
        internal bool BuildNext()
        {
            Model[] models = reading.GetAwaiter().GetResult();
            if (built.Count == models.Length) return false;
            Model model = models[built.Count];
            built.Add((model, model.Build()));
            model.Forget();
            return true;
        }

        /// <summary>The same as steps for the loading screen.</summary>
        internal IEnumerable<bool> Steps()
        {
            while (!Read) yield return false;
            while (BuildNext()) yield return true;
        }
    }

    internal static Model[] ReadModels(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        var models = new Model[reader.ReadByte()];
        for (int m = 0; m < models.Length; m++)
        {
            var model = models[m] = new Model { Name = reader.ReadString(), Part = reader.ReadString(), Skin = reader.ReadBoolean() };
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
            model.Faces = new ushort[reader.ReadInt32()];
            for (int i = 0; i < model.Faces.Length; i++) model.Faces[i] = reader.ReadUInt16();
        }
        return models;
    }
}
