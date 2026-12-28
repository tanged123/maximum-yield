using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace MaximumYield.Shared;

/// <summary>
/// Reads the plugin's .bin files, which are gzip files. They are unpacked on other threads from the moment the plugin loads, long
/// before the game asks for the aircraft, so that the game doesn't wait for them. Until then they wait outside the runtime's memory.
/// </summary>
internal static class PackedFile
{
    private static readonly Dictionary<string, Task<NativeBytes>> started = new Dictionary<string, Task<NativeBytes>>();

    internal static void Prepare(string folder)
    {
        foreach (string path in Directory.GetFiles(folder, "*.bin")) started[path] = Task.Run(() => NativeBytes.Unpack(path));
    }

    /// <summary>The unpacked file. It is handed out once and then forgotten, so that it doesn't stay in memory. Dispose it after use.</summary>
    internal static NativeBytes Open(string path)
    {
        if (!started.TryGetValue(path, out Task<NativeBytes> task)) return NativeBytes.Unpack(path);
        started.Remove(path);
        return task.GetAwaiter().GetResult();
    }

    /// <summary>The unpacked file as an array. For small files: see <see cref="NativeBytes"/>.</summary>
    internal static byte[] Take(string path)
    {
        using NativeBytes file = Open(path);
        return file.ToArray();
    }
}
