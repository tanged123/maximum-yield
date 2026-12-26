using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace CourierFixes;

/// <summary>
/// One of our own models, the landing gear (gear.bin), the engines (engine.bin) or the fittings (fittings.bin): meshes and textures from inside the
/// plugin, written by model/export.py. Read in the background when the game starts, handed to Unity when the first Courier
/// or Bastion appears, then shared by all.
/// </summary>
internal sealed class PartModel
{
    private static readonly Dictionary<string, Task<byte[]>> unpacking = new Dictionary<string, Task<byte[]>>();
    private static readonly Dictionary<string, PartModel> loaded = new Dictionary<string, PartModel>();

    internal readonly Dictionary<string, float> Layout = new Dictionary<string, float>();
    internal readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
    internal Material Metal;

    internal static void Prepare(string file) => unpacking[file] = Task.Run(() => Unpack(file));

    internal static byte[] Unpack(string file)
    {
        using Stream packed = Assembly.GetExecutingAssembly().GetManifestResourceStream(file) ?? throw new InvalidDataException("the model is missing from the plugin");
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        return plain.ToArray();
    }

    /// <summary>The model from a file that Prepare was called for.</summary>
    internal static PartModel Get(string file)
    {
        if (loaded.TryGetValue(file, out PartModel model)) return model;
        model = new PartModel(unpacking[file].GetAwaiter().GetResult(), file.Replace(".bin", ""));
        unpacking.Remove(file);
        return loaded[file] = model;
    }

    private PartModel(byte[] data, string kind)
    {
        using var reader = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
        ReadHead(reader, Layout);
        for (int n = reader.ReadByte(); n > 0; n--)
        {
            string name = reader.ReadString();
            Meshes.Add(name, ReadMesh(reader, name));
        }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("the game's standard shader was not found");
        Metal = new Material(shader) { name = "Courier Fixes " + kind, enableInstancing = true };
        Metal.SetTexture("_BaseMap", ReadTexture(reader, kind + " colour", linear: false));
        Metal.SetTexture("_MetallicGlossMap", ReadTexture(reader, kind + " metal", linear: true));
        Metal.SetTexture("_BumpMap", ReadTexture(reader, kind + " relief", linear: true));
        Metal.SetColor("_BaseColor", Color.white);
        Metal.SetFloat("_Metallic", 1f);
        Metal.SetFloat("_Smoothness", 1f);
        Metal.SetFloat("_BumpScale", .4f); // rubber looks lumpy at full strength
        Metal.EnableKeyword("_METALLICSPECGLOSSMAP");
        Metal.EnableKeyword("_NORMALMAP");
    }

    internal static void ReadHead(BinaryReader reader, Dictionary<string, float> layout)
    {
        if (Encoding.ASCII.GetString(reader.ReadBytes(5)) != "GEAR1") throw new InvalidDataException("the model file is of another kind");
        for (int n = reader.ReadByte(); n > 0; n--)
        {
            string name = reader.ReadString();
            layout.Add(name, reader.ReadSingle());
        }
    }

    private static Mesh ReadMesh(BinaryReader reader, string name)
    {
        int count = reader.ReadUInt16(), metal = reader.ReadInt32(), skin = reader.ReadInt32();
        var points = new Vector3[count];
        var normals = new Vector3[count];
        var places = new Vector2[count];
        for (int i = 0; i < count; i++) points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < count; i++) normals[i] = new Vector3(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte()) / 127f;
        for (int i = 0; i < count; i++) places[i] = new Vector2(reader.ReadUInt16(), reader.ReadUInt16()) / 65535f;
        var mesh = new Mesh { name = "Courier Fixes " + name, subMeshCount = skin > 0 ? 2 : 1 };
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, places);
        mesh.SetTriangles(ReadIndices(reader, metal), 0, false);
        if (skin > 0) mesh.SetTriangles(ReadIndices(reader, skin), 1, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static ushort[] ReadIndices(BinaryReader reader, int count)
    {
        var indices = new ushort[count];
        for (int i = 0; i < count; i++) indices[i] = reader.ReadUInt16();
        return indices;
    }

    internal static Texture2D ReadTexture(BinaryReader reader, string name, bool linear)
    {
        TextureFormat format = reader.ReadByte() == 1 ? TextureFormat.DXT1 : TextureFormat.DXT5;
        int size = reader.ReadUInt16();
        byte[] data = reader.ReadBytes(reader.ReadInt32());
        var texture = new Texture2D(size, size, format, true, linear) { name = "Courier Fixes " + name, anisoLevel = 4, filterMode = FilterMode.Trilinear };
        texture.LoadRawTextureData(data);
        texture.Apply(false, true);
        return texture;
    }
}
