using System;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;

namespace Ka50Fixes;

/// <summary>
/// Makes the Ka-50's textures smaller while the mod reads them. The mod's files are finished .dds pictures that already hold
/// their own half-size copies, so nothing is scaled or compressed again: the largest copies are left out, and an alpha channel
/// in which everything is opaque is dropped.
/// </summary>
internal static class Pictures
{
    /// <summary>The longest side that a picture of the helicopter may keep. Most of the mod's are 4096.</summary>
    internal const int LongestSide = 2048;

    /// <summary>The same for its weapons and its pilot, which are much smaller things.</summary>
    internal const int LongestSideOfSmallThings = 1024;

    /// <summary>How the names of the helicopter's own pictures begin: its skin, its cockpit and its liveries.</summary>
    private static readonly string[] Airframe = { "ka_50_", "ka50_cpt_", "skin" };

    /// <summary>The dials, switches and labels of the cockpit. At half size the small print is hard to read.</summary>
    private const string Instruments = "ka50_cpt_01.dds";

    private const int HeaderSize = 128, ExtendedHeaderSize = 148;
    private const int HeightAt = 12, WidthAt = 16, LinearSizeAt = 20, LevelsAt = 28, CodeAt = 84;

    private static ManualLogSource log;
    private static bool warned;

    /// <summary>Returns what is missing in the mod, or null when its pictures will be made smaller.</summary>
    internal static string Install(Harmony harmony, Assembly mod, ManualLogSource logger)
    {
        MethodInfo read = mod.GetType("BlackShark.BundleData")?.GetMethod("ReadAllBytes",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null);
        if (read?.ReturnType != typeof(byte[])) return "no BundleData.ReadAllBytes";
        log = logger;
        harmony.Patch(read, postfix: new HarmonyMethod(typeof(Pictures), nameof(AfterRead)));
        return null;
    }

    private static void AfterRead(string path, ref byte[] __result)
    {
        if (__result == null || !MayShrink(path)) return;
        try
        {
            __result = Shrink(__result, LongestSideOf(Path.GetFileName(path)));
        }
        catch (FormatException e)
        {
            // The mod gets its own file, as if this plugin weren't there.
            if (!warned) log?.LogWarning($"{Path.GetFileName(path)} and maybe other Ka-50 textures keep their size: {e.Message}");
            warned = true;
        }
    }

    internal static bool MayShrink(string path) => path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)
        && !path.EndsWith(Instruments, StringComparison.OrdinalIgnoreCase);

    internal static int LongestSideOf(string name) =>
        Array.Exists(Airframe, start => name.StartsWith(start, StringComparison.OrdinalIgnoreCase)) ? LongestSide : LongestSideOfSmallThings;

    /// <summary>Returns a complete .dds file, or the same one when there is nothing to save.</summary>
    internal static byte[] Shrink(byte[] file, int longestSide = LongestSide)
    {
        if (file.Length < HeaderSize || Encoding.ASCII.GetString(file, 0, 4) != "DDS ") throw new FormatException("not a .dds file");
        string code = Encoding.ASCII.GetString(file, CodeAt, 4);
        if (code != "DXT1" && code != "DXT5" && code != "DX10") throw new FormatException("unknown format " + code);
        int header = code == "DX10" ? ExtendedHeaderSize : HeaderSize, block = code == "DXT1" ? 8 : 16;
        int width = BitConverter.ToInt32(file, WidthAt), height = BitConverter.ToInt32(file, HeightAt), levels = BitConverter.ToInt32(file, LevelsAt);
        if (width < 1 || height < 1 || width > 16384 || height > 16384 || levels != FullSet(width, height)
            || file.Length != header + Bytes(width, height, block))
            throw new FormatException($"{file.Length} bytes in {levels} levels don't fit {width} x {height} {code}");

        int start = header;
        while (Math.Max(width, height) > longestSide)
        {
            start += LevelBytes(width, height, block);
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            levels--;
        }
        bool dropAlpha = code == "DXT5" && IsOpaque(file, start);
        if (start == header && !dropAlpha) return file;

        int newBlock = dropAlpha ? 8 : block;
        var smaller = new byte[header + Bytes(width, height, newBlock)];
        Buffer.BlockCopy(file, 0, smaller, 0, header);
        BitConverter.GetBytes(height).CopyTo(smaller, HeightAt);
        BitConverter.GetBytes(width).CopyTo(smaller, WidthAt);
        BitConverter.GetBytes(LevelBytes(width, height, newBlock)).CopyTo(smaller, LinearSizeAt);
        BitConverter.GetBytes(levels).CopyTo(smaller, LevelsAt);
        if (dropAlpha)
        {
            Encoding.ASCII.GetBytes("DXT1").CopyTo(smaller, CodeAt);
            for (int from = start, to = header; from < file.Length; from += 16, to += 8) CopyColours(file, from + 8, smaller, to);
        }
        else Buffer.BlockCopy(file, start, smaller, header, file.Length - start);
        return smaller;
    }

    /// <summary>
    /// A DXT5 block stores its colours as DXT1 does, with one difference: DXT1 reads a block whose first colour isn't the larger
    /// one in another way. Swapping the two colours, and what points at them, keeps every pixel the same.
    /// </summary>
    private static void CopyColours(byte[] from, int at, byte[] to, int target)
    {
        int first = from[at] | from[at + 1] << 8, second = from[at + 2] | from[at + 3] << 8;
        uint pixels = BitConverter.ToUInt32(from, at + 4);
        if (first < second)
        {
            (first, second) = (second, first);
            pixels ^= 0x55555555;
        }
        else if (first == second) pixels = 0;
        to[target] = (byte)first;
        to[target + 1] = (byte)(first >> 8);
        to[target + 2] = (byte)second;
        to[target + 3] = (byte)(second >> 8);
        for (int i = 0; i < 4; i++) to[target + 4 + i] = (byte)(pixels >> 8 * i);
    }

    /// <summary>
    /// Both ends of the alpha range are 255 in every block, so every value between them is too. A block with equal ends also has
    /// a code for 0, and that one may not be used.
    /// </summary>
    private static bool IsOpaque(byte[] file, int start)
    {
        for (int at = start; at < file.Length; at += 16)
        {
            if (file[at] != 255 || file[at + 1] != 255) return false;
            ulong pixels = BitConverter.ToUInt64(file, at) >> 16;
            for (int i = 0; i < 16; i++, pixels >>= 3)
                if ((pixels & 7) == 6) return false; // the code for 0
        }
        return true;
    }

    private static int FullSet(int width, int height)
    {
        int levels = 1;
        for (int side = Math.Max(width, height); side > 1; side /= 2) levels++;
        return levels;
    }

    private static int LevelBytes(int width, int height, int block) => (width + 3) / 4 * ((height + 3) / 4) * block;

    /// <summary>A picture with all its smaller copies, down to one pixel.</summary>
    private static int Bytes(int width, int height, int block)
    {
        int total = LevelBytes(width, height, block);
        while (width > 1 || height > 1)
        {
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            total += LevelBytes(width, height, block);
        }
        return total;
    }
}
