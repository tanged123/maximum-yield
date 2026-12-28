using System;
using System.IO;
using UnityEngine;

namespace MaximumYield.Shared;

/// <summary>
/// One block-compressed square picture with all its smaller sizes, handed to the graphics card in one go. That holds up the game for
/// some milliseconds, so this is for the time while the game loads. During play use <see cref="PackedPicture"/>, which reads the same files.
/// </summary>
internal static class WholePicture
{
    /// <summary>A byte for the format, the width as two bytes and the length of the rest as four.</summary>
    private const int Head = 7;

    /// <param name="linear">It holds numbers, such as relief or gloss, instead of colours.</param>
    internal static Texture2D Read(string path, string name, bool linear)
    {
        using NativeBytes file = PackedFile.Open(path);
        return Make(file, name, linear);
    }

    /// <summary>The picture in an unpacked file.</summary>
    internal static Texture2D Make(NativeBytes file, string name, bool linear)
    {
        byte[] head = file.ToArray(0, Head);
        int size = BitConverter.ToUInt16(head, 1), length = BitConverter.ToInt32(head, 3);
        var picture = new Texture2D(size, size, head[0] == 7 ? TextureFormat.BC7 : TextureFormat.DXT5, true, linear) { name = name, anisoLevel = 8, filterMode = FilterMode.Trilinear };
        picture.LoadRawTextureData(file.At(Head, length), length);
        GC.KeepAlive(file);
        picture.Apply(false, true);
        return picture;
    }
}
