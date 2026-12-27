using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;

namespace Kr44Looks;

/// <summary>
/// Reads the plugin's .bin files, which are gzip files. They are unpacked on other threads from the moment the plugin loads, so
/// that the game waits as little as possible when the mod builds its model.
/// </summary>
internal static class PackedFile
{
    private static readonly Dictionary<string, Task<byte[]>> started = new Dictionary<string, Task<byte[]>>();

    /// <summary>Starts on what every KR-44 needs. The other liveries wait until one is worn.</summary>
    internal static void Prepare(string folder, bool shapes, bool paint)
    {
        foreach (string path in Directory.GetFiles(folder, "*.bin"))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            bool wanted = name == "shapes" ? shapes : paint && (name.StartsWith("original") || name.StartsWith("relief") || name.StartsWith("gloss"));
            if (wanted) started[path] = Task.Run(() => Unpack(path));
        }
    }

    /// <summary>The unpacked file. It is handed out once and then forgotten, so that it doesn't stay in memory.</summary>
    internal static byte[] Take(string path)
    {
        if (!started.TryGetValue(path, out Task<byte[]> task)) return Unpack(path);
        started.Remove(path);
        return task.GetAwaiter().GetResult();
    }

    private static byte[] Unpack(string path)
    {
        using FileStream file = File.OpenRead(path);
        // A gzip file ends with the size of what is in it.
        var size = new byte[4];
        file.Seek(-size.Length, SeekOrigin.End);
        Fill(file, size);
        file.Position = 0;
        using var unpacked = new GZipStream(file, CompressionMode.Decompress);
        var bytes = new byte[BitConverter.ToInt32(size, 0)];
        Fill(unpacked, bytes);
        return bytes;
    }

    private static void Fill(Stream from, byte[] into)
    {
        for (int done = 0, got; done < into.Length; done += got)
            if ((got = from.Read(into, done, into.Length - done)) == 0) throw new EndOfStreamException("a file is cut off");
    }
}
