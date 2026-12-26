using System;
using System.IO;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PoeingLooks;

/// <summary>A picture written by model/export.py: already compressed for the graphics card, with all its smaller sizes.</summary>
internal sealed class Picture
{
    internal TextureFormat Format;
    internal bool Linear;
    internal int Width, Height;
    internal byte[] Data;

    internal static Picture Read(string file)
    {
        using var reader = new BinaryReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "PLTX") throw new InvalidDataException(Path.GetFileName(file) + " is of another kind");
        var picture = new Picture
        {
            Format = reader.ReadByte() switch { 7 => TextureFormat.BC7, 5 => TextureFormat.BC5, 3 => TextureFormat.DXT5, _ => throw new InvalidDataException(Path.GetFileName(file) + " has an unknown format") },
            Linear = reader.ReadBoolean(), Width = reader.ReadUInt16(), Height = reader.ReadUInt16(),
        };
        int size = picture.Size();
        picture.Data = reader.ReadBytes(size);
        if (picture.Data.Length != size || reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException(Path.GetFileName(file) + " has the wrong length");
        return picture;
    }

    /// <summary>All three formats store blocks of 4 x 4 pixels in 16 bytes.</summary>
    private int Size()
    {
        int bytes = 0;
        for (int w = Width, h = Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            bytes += (w + 3) / 4 * ((h + 3) / 4) * 16;
            if (w == 1 && h == 1) return bytes;
        }
    }

    /// <summary>The copy in main memory is freed once the graphics card has the picture.</summary>
    internal Texture2D Upload(string name)
    {
        var texture = new Texture2D(Width, Height, Format, true, Linear) { name = "Poeing Looks " + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        try
        {
            texture.LoadRawTextureData(Data);
            texture.Apply(false, true);
            return texture;
        }
        catch
        {
            Object.Destroy(texture);
            throw;
        }
    }
}
