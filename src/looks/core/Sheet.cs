using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Looks;

/// <summary>
/// A picture that is already compressed for the graphics card, with all its smaller sizes, and is handed over in one go. That holds up
/// the game for a moment, so this is for small pictures and for the time while the game or a mission loads. See <see cref="Pictures"/>.
/// </summary>
internal sealed class Sheet
{
    private readonly TextureFormat format;
    private readonly bool linear;
    private readonly int width, height;
    private readonly byte[] pixels;

    /// <param name="linear">It holds numbers, such as relief or gloss, instead of colours.</param>
    internal Sheet(TextureFormat format, bool linear, int width, int height, byte[] pixels)
    {
        if (pixels.Length != Size(format, width, height)) throw new InvalidDataException($"a picture of {width} x {height} has {pixels.Length} bytes instead of {Size(format, width, height)}");
        this.format = format;
        this.linear = linear;
        this.width = width;
        this.height = height;
        this.pixels = pixels;
    }

    /// <summary>All of our formats store blocks of 4 x 4 pixels.</summary>
    internal static int Size(TextureFormat format, int width, int height)
    {
        int block = format == TextureFormat.DXT1 ? 8 : 16, bytes = 0;
        for (; ; width = Math.Max(1, width / 2), height = Math.Max(1, height / 2))
        {
            bytes += (width + 3) / 4 * ((height + 3) / 4) * block;
            if (width == 1 && height == 1) return bytes;
        }
    }

    /// <summary>The number that some of our files have for a format.</summary>
    internal static TextureFormat Format(int number) => number switch
    {
        7 => TextureFormat.BC7, 5 => TextureFormat.BC5, 3 => TextureFormat.DXT5, _ => throw new InvalidDataException("a picture has the unknown format " + number),
    };

    /// <summary>A file of one square picture, as <see cref="MaximumYield.Shared.PackedPicture"/> has them: format, width, length, and the picture with all its smaller sizes.</summary>
    internal static Sheet Read(Reader file, bool linear)
    {
        TextureFormat format = Format(file.Byte());
        int size = file.Short();
        var picture = new Sheet(format, linear, size, size, file.Many<byte>(file.Int()));
        file.End();
        return picture;
    }

    /// <summary>The copy in main memory is freed once the graphics card has the picture.</summary>
    /// <param name="sharpness">How sharp it stays when seen at a flat angle: 1 to 16.</param>
    /// <param name="keep">Keeps Unity from throwing it away when nothing in the scene shows it.</param>
    internal Texture2D Upload(string name, TextureWrapMode wrap, int sharpness, HideFlags keep = HideFlags.None)
    {
        var texture = new Texture2D(width, height, format, true, linear) { name = "Looks " + name, hideFlags = keep, wrapMode = wrap, filterMode = FilterMode.Trilinear, anisoLevel = sharpness };
        try
        {
            texture.LoadRawTextureData(pixels);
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
