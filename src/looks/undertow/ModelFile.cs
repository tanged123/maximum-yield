using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Looks.Undertow;

/// <summary>Meshes and pictures written by model/pack.py, by their names.</summary>
internal sealed class ModelFile
{
    /// <summary>A sheet's use as a number in the file. The other two are the mask and the relief.</summary>
    private const int Colour = 0;

    internal readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>();
    private readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();

    internal static ModelFile Read(Reader reader)
    {
        reader.Kind("UTMD1");
        var file = new ModelFile();
        for (int n = reader.Byte(); n > 0; n--) file.Shapes.Add(reader.Text(), ReadShape(reader));
        for (int n = reader.Byte(); n > 0; n--)
        {
            string name = reader.Text();
            bool colour = reader.Byte() == Colour;
            int width = reader.Short(), height = reader.Short();
            file.sheets.Add(name, new Sheet(colour ? TextureFormat.DXT1 : TextureFormat.DXT5, !colour, width, height, reader.Many<byte>(reader.Int())));
        }
        reader.End();
        return file;
    }

    private static Shape ReadShape(Reader reader)
    {
        int count = reader.Short();
        var corners = new ushort[reader.Byte()][];
        var shape = new Shape { Corners = corners, Points = reader.Many<Vector3>(count) };
        sbyte[] normals = reader.Many<sbyte>(count * 3);
        shape.Normals = Enumerable.Range(0, count).Select(i => new Vector3(normals[3 * i], normals[3 * i + 1], normals[3 * i + 2]) / 127f).ToArray();
        shape.Places = reader.Many<Vector2>(count);
        for (int part = 0; part < corners.Length; part++) corners[part] = reader.Corners();
        return shape;
    }

    internal Mesh Mesh(string name)
    {
        Mesh mesh = Shapes[name].Fill(new Mesh { name = "Looks Undertow " + name, hideFlags = HideFlags.HideAndDontSave });
        mesh.UploadMeshData(true);
        return mesh;
    }

    internal Texture2D Texture(string name) => sheets[name].Upload("Undertow " + name, TextureWrapMode.Clamp, sharpness: 4, HideFlags.HideAndDontSave);

    /// <summary>The game's standard shader with the three sheets that start with this name.</summary>
    internal Material Material(string name)
    {
        var material = new Material(Lit()) { name = "Looks Undertow " + name, hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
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
