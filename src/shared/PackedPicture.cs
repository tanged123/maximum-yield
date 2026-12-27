using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace MaximumYield.Shared;

/// <summary>
/// Loads one picture during play without holding up the game. A picture of 4096 pixels is 22 MB. Unpacked into ordinary arrays, that
/// makes the runtime clean up its memory, which stops the game for 70 ms or more. So the picture is unpacked in the background straight
/// into the memory of the texture. The game's own thread only makes the texture and later hands it to the graphics card.
///
/// The file is a gzip file: a byte for the format, the width as two bytes, the length of the rest as four, then the block-compressed
/// square picture with all its smaller sizes. Each plugin that includes this code has its own copy.
/// </summary>
internal sealed class PackedPicture
{
    private const int Block = 1 << 16;

    private readonly string path, name;
    private readonly bool linear;
    private readonly TextureFormat other;
    private Task<Stream> opening;
    private Task filling;
    private TextureFormat format;
    private int size, length;
    private Texture2D texture;
    private NativeArray<byte> pixels;

    /// <param name="other">The format of a file that doesn't say BC7.</param>
    internal PackedPicture(string path, string name, bool linear, TextureFormat other = TextureFormat.DXT5)
    {
        this.path = path;
        this.name = name;
        this.linear = linear;
        this.other = other;
        opening = Task.Run(Open);
    }

    /// <summary>Null until the graphics card has the whole picture.</summary>
    internal Texture2D Texture { get; private set; }

    /// <summary>Whether <see cref="Step"/> has something to do. Otherwise the background is still busy, or the picture is there.</summary>
    internal bool Waiting => opening != null ? opening.IsCompleted : filling != null && filling.IsCompleted;

    /// <summary>The next piece of work for the game's thread. There are two; do no more than one a frame. Throws what went wrong in the background.</summary>
    internal void Step()
    {
        if (opening != null)
        {
            Stream file = opening.GetAwaiter().GetResult();
            opening = null;
            try
            {
                Create();
            }
            catch
            {
                file.Dispose();
                throw;
            }
            filling = Task.Run(() => Fill(file));
            return;
        }
        filling.GetAwaiter().GetResult();
        filling = null;
        HandOver();
        Texture = texture;
    }

    private Stream Open()
    {
        var file = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
        try
        {
            var head = new byte[7];
            for (int done = 0; done < head.Length;) done += Read(file, head, done, head.Length - done);
            format = head[0] == 7 ? TextureFormat.BC7 : other;
            size = BitConverter.ToUInt16(head, 1);
            length = BitConverter.ToInt32(head, 3);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private void Fill(Stream file)
    {
        using (file)
        {
            var block = new byte[Block];
            for (int done = 0; done < length;)
            {
                int got = Read(file, block, 0, Math.Min(Block, length - done));
                Write(block, got, done);
                done += got;
            }
        }
    }

    private int Read(Stream file, byte[] into, int at, int count)
    {
        int got = file.Read(into, at, count);
        return got > 0 ? got : throw new EndOfStreamException(Path.GetFileName(path) + " is cut off");
    }

    /// <summary>The texture isn't sent to the graphics card yet, because there is nothing in it.</summary>
    private void Create()
    {
        texture = new Texture2D(size, size, GraphicsFormatUtility.GetGraphicsFormat(format, !linear),
            TextureCreationFlags.MipChain | TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate)
        {
            name = name, anisoLevel = 8, filterMode = FilterMode.Trilinear,
        };
        pixels = texture.GetRawTextureData<byte>();
        if (pixels.Length != length) throw new InvalidDataException($"{Path.GetFileName(path)} has {length} bytes instead of {pixels.Length}");
    }

    private void Write(byte[] block, int count, int at) => NativeArray<byte>.Copy(block, 0, pixels, at, count);

    /// <summary>Frees the copy in main memory as well.</summary>
    private void HandOver()
    {
        pixels = default;
        texture.Apply(false, true);
    }
}
