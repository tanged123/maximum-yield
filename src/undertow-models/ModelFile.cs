using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UndertowModels;

/// <summary>Meshes and textures written by model/pack.py. Reading needs no Unity; Mesh and Texture hand them over.</summary>
internal sealed class ModelFile
{
    internal sealed class Shape
    {
        internal Vector3[] Points, Normals;
        internal Vector2[] Places;
        internal ushort[][] Parts;
    }

    internal sealed class Sheet
    {
        internal int Use, Width, Height;
        internal byte[] Data;
    }

    internal const int Colour = 0, Mask = 1, Relief = 2;

    internal readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>();
    internal readonly Dictionary<string, Sheet> Sheets = new Dictionary<string, Sheet>();

    internal static ModelFile Read(Stream packed)
    {
        using var plain = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(plain);
        plain.Position = 0;
        using var reader = new BinaryReader(plain, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(5)) != "UTMD1") throw new InvalidDataException("the model file is of another kind");
        var file = new ModelFile();
        for (int n = reader.ReadByte(); n > 0; n--) file.Shapes.Add(reader.ReadString(), ReadShape(reader));
        for (int n = reader.ReadByte(); n > 0; n--)
        {
            string name = reader.ReadString();
            var sheet = new Sheet { Use = reader.ReadByte(), Width = reader.ReadUInt16(), Height = reader.ReadUInt16() };
            sheet.Data = Bytes(reader, reader.ReadInt32());
            file.Sheets.Add(name, sheet);
        }
        if (plain.Position != plain.Length) throw new InvalidDataException("the model file is longer than expected");
        return file;
    }

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        byte[] data = reader.ReadBytes(count);
        return data.Length == count ? data : throw new EndOfStreamException("the model file is cut off");
    }

    private static Shape ReadShape(BinaryReader reader)
    {
        int count = reader.ReadUInt16();
        var shape = new Shape { Parts = new ushort[reader.ReadByte()][], Points = new Vector3[count], Normals = new Vector3[count], Places = new Vector2[count] };
        for (int i = 0; i < count; i++) shape.Points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < count; i++) shape.Normals[i] = new Vector3(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte()) / 127f;
        for (int i = 0; i < count; i++) shape.Places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        for (int part = 0; part < shape.Parts.Length; part++)
        {
            var indices = shape.Parts[part] = new ushort[reader.ReadInt32()];
            Buffer.BlockCopy(Bytes(reader, indices.Length * 2), 0, indices, 0, indices.Length * 2);
        }
        return shape;
    }

    internal Mesh Mesh(string name)
    {
        Shape shape = Shapes[name];
        var mesh = new Mesh { name = "Undertow Models " + name, hideFlags = HideFlags.HideAndDontSave, subMeshCount = shape.Parts.Length };
        mesh.SetVertices(shape.Points);
        mesh.SetNormals(shape.Normals);
        mesh.SetUVs(0, shape.Places);
        for (int part = 0; part < shape.Parts.Length; part++) mesh.SetTriangles(shape.Parts[part], part, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }

    internal Texture2D Texture(string name)
    {
        Sheet sheet = Sheets[name];
        var texture = new Texture2D(sheet.Width, sheet.Height, sheet.Use == Colour ? TextureFormat.DXT1 : TextureFormat.DXT5, true, sheet.Use != Colour)
        {
            name = "Undertow Models " + name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp,
        };
        try
        {
            texture.LoadRawTextureData(sheet.Data);
            texture.Apply(false, true);
        }
        catch
        {
            Object.Destroy(texture);
            throw;
        }
        return texture;
    }

    /// <summary>The game's standard shader with the three sheets that start with this name.</summary>
    internal Material Material(string name)
    {
        var material = new Material(Lit()) { name = "Undertow Models " + name, hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
        material.SetTexture("_BaseMap", Texture(name + " colour"));
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_MetallicGlossMap", Texture(name + " mask"));
        material.SetFloat("_Metallic", 1f);
        material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        AddRelief(material, Texture(name + " relief"));
        return material;
    }

    internal static void AddRelief(Material material, Texture2D relief)
    {
        material.SetTexture("_BumpMap", relief);
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");
    }

    internal static Shader Lit()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        return shader != null ? shader : throw new InvalidOperationException("the game's standard shader was not found");
    }
}
