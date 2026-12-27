using System;
using System.IO;
using LeanMemory;

/// <summary>Marks every bundle of one folder into another: Packs from to</summary>
internal static class Program
{
    private static void Main(string[] args)
    {
        foreach (string pack in Directory.GetFiles(args[0], "*.lz4.bundle"))
        {
            PackTextures.Result result = PackTextures.Mark(pack, Path.Combine(args[1], Path.GetFileName(pack)));
            Console.WriteLine($"{Path.GetFileName(pack)}: {result.Textures} textures, {result.Bytes >> 20} MB; {result.Songs} songs, {result.SongBytes >> 20} MB");
        }
    }
}
