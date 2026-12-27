using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Looks;

/// <summary>Reads our gzip files.</summary>
internal static class Files
{
    /// <summary>More than any of them holds. A damaged file could otherwise ask for all of the memory.</summary>
    private const int Largest = 1 << 29;

    private static readonly ConcurrentDictionary<string, Task<byte[]>> started = new ConcurrentDictionary<string, Task<byte[]>>();

    /// <summary>Starts unpacking a file on another thread.</summary>
    internal static void Ahead(string path) => started[path] = Task.Run(() => Unpack(path));

    /// <summary>The unpacked file. One that was started ahead is handed out once and then forgotten, so that it doesn't stay in memory.</summary>
    internal static byte[] Take(string path) => started.TryRemove(path, out Task<byte[]> task) ? task.GetAwaiter().GetResult() : Unpack(path);

    internal static byte[] Unpack(string path)
    {
        using FileStream file = File.OpenRead(path);
        return Unpack(file, Path.GetFileName(path));
    }

    internal static byte[] Unpack(Stream file, string name)
    {
        // A gzip file ends with the size of what is in it, so nothing has to grow and be copied on the way.
        var size = new byte[4];
        file.Seek(-size.Length, SeekOrigin.End);
        Fill(file, size, name);
        file.Position = 0;
        int length = BitConverter.ToInt32(size, 0);
        if (length < 0 || length > Largest) throw new InvalidDataException(name + " is damaged");
        using var plain = new GZipStream(file, CompressionMode.Decompress);
        var bytes = new byte[length];
        Fill(plain, bytes, name);
        return bytes;
    }

    private static void Fill(Stream from, byte[] into, string name)
    {
        for (int done = 0, got; done < into.Length; done += got)
            if ((got = from.Read(into, done, into.Length - done)) == 0) throw new EndOfStreamException(name + " is cut off");
    }
}

/// <summary>Reads one unpacked file from its start to its end. A file that doesn't fit throws an error with its name.</summary>
internal sealed class Reader
{
    private readonly byte[] data;
    private readonly string name;
    private int at;

    internal Reader(byte[] data, string name)
    {
        this.data = data;
        this.name = name;
    }

    /// <summary>Unpacks and opens a file.</summary>
    internal static Reader Open(string path) => new Reader(Files.Take(path), Path.GetFileName(path));

    internal ReadOnlySpan<byte> Bytes(int count)
    {
        if (count < 0 || count > data.Length - at) throw new EndOfStreamException(name + " is cut off");
        at += count;
        return new ReadOnlySpan<byte>(data, at - count, count);
    }

    /// <summary>A number, or a point of several. The files hold them as the memory does.</summary>
    internal T One<T>() where T : unmanaged => MemoryMarshal.Read<T>(Bytes(Marshal.SizeOf<T>()));

    internal T[] Many<T>(int count) where T : unmanaged => MemoryMarshal.Cast<byte, T>(Bytes(checked(count * Marshal.SizeOf<T>()))).ToArray();

    internal byte Byte() => One<byte>();

    internal int Short() => One<ushort>();

    internal int Int() => One<int>();

    /// <summary>A length in seven bits a byte, then the text.</summary>
    internal string Text()
    {
        int length = 0;
        for (int shift = 0; ; shift += 7)
        {
            byte part = Byte();
            length |= (part & 127) << shift;
            if (part < 128) break;
            if (shift >= 21) throw new InvalidDataException(name + " is damaged");
        }
        return Encoding.UTF8.GetString(Bytes(length));
    }

    /// <summary>The corners of triangles, with their number in front.</summary>
    internal ushort[] Corners() => Many<ushort>(Int());

    /// <summary>The letters that a file begins with, which say how to read the rest.</summary>
    internal void Kind(string expected)
    {
        if (Encoding.ASCII.GetString(Bytes(expected.Length)) != expected) throw new InvalidDataException(name + " is of another kind");
    }

    internal void End()
    {
        if (at != data.Length) throw new InvalidDataException(name + " is longer than expected");
    }
}
