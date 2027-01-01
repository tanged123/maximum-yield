using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using MaximumYield.Shared;

namespace Looks;

/// <summary>Reads our gzip files.</summary>
internal static class Files
{
    private static readonly ConcurrentDictionary<string, Task<NativeBytes>> started = new ConcurrentDictionary<string, Task<NativeBytes>>();

    /// <summary>Starts unpacking a file on another thread.</summary>
    internal static void Ahead(string path) => started[path] = Task.Run(() => NativeBytes.Unpack(path));

    /// <summary>The unpacked file. One that was started ahead is handed out once and then forgotten, so that it doesn't stay in memory.</summary>
    internal static NativeBytes Take(string path) => started.TryRemove(path, out Task<NativeBytes> task) ? task.GetAwaiter().GetResult() : NativeBytes.Unpack(path);
}

/// <summary>A stretch of a file, not copied out of it. It keeps the whole file in memory.</summary>
internal readonly struct Stretch
{
    private readonly NativeBytes file;
    private readonly int at;

    internal int Length { get; }

    internal Stretch(NativeBytes file, int at, int length)
    {
        file.At(at, length);
        this.file = file;
        this.at = at;
        Length = length;
    }

    /// <summary>Hands the stretch to something that copies it.</summary>
    internal void Give(Action<IntPtr, int> to)
    {
        to(file.At(at, Length), Length);
        GC.KeepAlive(file);
    }
}

/// <summary>Reads one unpacked file from its start to its end. A file that doesn't fit throws an error with its name.</summary>
internal sealed class Reader
{
    private readonly NativeBytes data;
    private readonly string name;
    private int at;

    internal Reader(NativeBytes data, string name)
    {
        this.data = data;
        this.name = name;
    }

    /// <summary>Unpacks and opens a file.</summary>
    internal static Reader Open(string path) => new Reader(Files.Take(path), Path.GetFileName(path));

    /// <summary>The next bytes, only for this class: whoever reads them has to keep the file until then.</summary>
    private unsafe ReadOnlySpan<byte> Bytes(int count) => new ReadOnlySpan<byte>((void*)data.At(Pass(count), count), count);

    /// <summary>Goes on by this many bytes and returns where it was.</summary>
    private int Pass(int count)
    {
        if (count < 0 || count > data.Length - at) throw new EndOfStreamException(name + " is cut off");
        at += count;
        return at - count;
    }

    /// <summary>A picture's bytes. They are left where they are, because the largest have 85 MB.</summary>
    internal Stretch Stretch(int count) => new Stretch(data, Pass(count), count);

    /// <summary>A number, or a point of several. The files hold them as the memory does.</summary>
    internal T One<T>() where T : unmanaged
    {
        T value = MemoryMarshal.Read<T>(Bytes(Marshal.SizeOf<T>()));
        GC.KeepAlive(data);
        return value;
    }

    internal T[] Many<T>(int count) where T : unmanaged
    {
        T[] values = MemoryMarshal.Cast<byte, T>(Bytes(checked(count * Marshal.SizeOf<T>()))).ToArray();
        GC.KeepAlive(data);
        return values;
    }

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
        return Encoding.UTF8.GetString(Many<byte>(length));
    }

    /// <summary>The corners of triangles, with their number in front.</summary>
    internal ushort[] Corners() => Many<ushort>(Int());

    /// <summary>The letters that a file begins with, which say how to read the rest.</summary>
    internal void Kind(string expected) => Kind(new[] { expected });

    /// <summary>The same for a look whose files come in several kinds, with names of one length. Returns the number of the kind it is.</summary>
    internal int Kind(params string[] expected)
    {
        int found = Array.IndexOf(expected, Encoding.ASCII.GetString(Many<byte>(expected[0].Length)));
        return found >= 0 ? found : throw new InvalidDataException(name + " is of another kind");
    }

    internal void End()
    {
        if (at != data.Length) throw new InvalidDataException(name + " is longer than expected");
    }
}
