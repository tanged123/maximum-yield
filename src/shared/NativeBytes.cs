using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace MaximumYield.Shared;

/// <summary>
/// The contents of a file, outside the memory that the runtime manages. The game's runtime never gives memory back to Windows: once
/// files have been unpacked into arrays, their space stays with the game until it closes. This is given back when it is disposed,
/// or at the runtime's next clean-up after nothing refers to it any more.
/// </summary>
internal sealed class NativeBytes : IDisposable
{
    /// <summary>More than any of our files holds. A damaged file could otherwise ask for all of the memory.</summary>
    private const int Largest = 1 << 29;

    private const int Block = 1 << 16;

    private IntPtr start;

    internal int Length { get; }

    private NativeBytes(long length, string name)
    {
        if (length < 0 || length > Largest) throw new InvalidDataException(name + " is damaged");
        Length = (int)length;
        start = Marshal.AllocHGlobal(Math.Max(1, Length));
    }

    ~NativeBytes() => Free();

    public void Dispose()
    {
        Free();
        GC.SuppressFinalize(this);
    }

    private void Free()
    {
        if (start != IntPtr.Zero) Marshal.FreeHGlobal(start);
        start = IntPtr.Zero;
    }

    /// <summary>Where a stretch of it begins. Whoever uses this has to keep this object until done, for example with GC.KeepAlive.</summary>
    internal IntPtr At(int offset, int count)
    {
        if (start == IntPtr.Zero) throw new ObjectDisposedException(nameof(NativeBytes));
        if (offset < 0 || count < 0 || count > Length - offset) throw new ArgumentOutOfRangeException(nameof(offset));
        return start + offset;
    }

    /// <summary>A copy in an ordinary array.</summary>
    internal byte[] ToArray() => ToArray(0, Length);

    internal byte[] ToArray(int offset, int count)
    {
        IntPtr from = At(offset, count);
        var copy = new byte[count];
        Marshal.Copy(from, copy, 0, count);
        GC.KeepAlive(this);
        return copy;
    }

    internal static NativeBytes Of(byte[] data)
    {
        var bytes = new NativeBytes(data.Length, "the data");
        Marshal.Copy(data, 0, bytes.start, data.Length);
        return bytes;
    }

    /// <summary>A file as it is.</summary>
    internal static NativeBytes Read(string path)
    {
        using FileStream file = File.OpenRead(path);
        return From(file, file.Length, Path.GetFileName(path));
    }

    /// <summary>What is in a gzip file.</summary>
    internal static NativeBytes Unpack(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Unpack(file, Path.GetFileName(path));
    }

    /// <summary>What is in a gzip file. Closes the stream.</summary>
    internal static NativeBytes Unpack(Stream file, string name)
    {
        // A gzip file ends with the size of what is in it, so nothing has to grow and be copied on the way.
        var size = new byte[4];
        file.Seek(-size.Length, SeekOrigin.End);
        for (int done = 0, got; done < size.Length; done += got)
            if ((got = file.Read(size, done, size.Length - done)) == 0) throw new EndOfStreamException(name + " is cut off");
        file.Position = 0;
        using var plain = new GZipStream(file, CompressionMode.Decompress);
        return From(plain, BitConverter.ToInt32(size, 0), name);
    }

    /// <summary>The next bytes of a stream.</summary>
    internal static NativeBytes From(Stream stream, long length, string name)
    {
        var bytes = new NativeBytes(length, name);
        try
        {
            var block = new byte[Block];
            for (int done = 0, got; done < bytes.Length; done += got)
            {
                if ((got = stream.Read(block, 0, Math.Min(Block, bytes.Length - done))) == 0) throw new EndOfStreamException(name + " is cut off");
                Marshal.Copy(block, 0, bytes.start + done, got);
            }
            return bytes;
        }
        catch
        {
            bytes.Dispose();
            throw;
        }
    }
}
