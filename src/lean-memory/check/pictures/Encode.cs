using System;
using System.IO;
using LeanMemory;

/// <summary>Encode.exe pixels.raw width height rgb|rgba out.bc7, or Encode.exe mend old.bc7 out.bc7</summary>
internal static unsafe class Encode
{
    private static void Main(string[] args)
    {
        if (args[0] == "mend")
        {
            byte[] blocks = File.ReadAllBytes(args[1]);
            fixed (byte* start = blocks) Bc7Encoder.MendBlack(start, blocks.Length);
            File.WriteAllBytes(args[2], blocks);
            return;
        }
        byte[] pixels = File.ReadAllBytes(args[0]);
        int width = int.Parse(args[1]), height = int.Parse(args[2]);
        var packed = new byte[Bc7Encoder.SizeOf(width, height, 1)];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double quality;
        fixed (byte* source = pixels)
        fixed (byte* target = packed)
            quality = Bc7Encoder.EncodeChain(source, target, width, height, 1, args[3] == "rgb" ? PixelLayout.Rgb : PixelLayout.Rgba);
        Console.WriteLine(clock.ElapsedMilliseconds + " ms, encoder says " + quality.ToString("F1") + " dB");
        File.WriteAllBytes(args[4], packed);
    }
}
