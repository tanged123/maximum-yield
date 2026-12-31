using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace Peregrine;

/// <summary>
/// What is seen of each part from above, as model/icon.py writes it into icon.bin: flat triangles in units of the damage display, from
/// its middle, with the nose up.
/// </summary>
internal static class Regions
{
    /// <summary>The triangles by the part's name, with "$" for the aircraft itself.</summary>
    internal static ILookup<string, Vector2[]> Read(byte[] file)
    {
        using var from = new BinaryReader(new MemoryStream(file, false));
        if (Encoding.ASCII.GetString(from.ReadBytes(4)) != "PI01") throw new InvalidDataException("icon.bin is not ours, or from another version");
        var triangles = new List<(string Part, Vector2[] Corners)>();
        for (int part = Count(from); part > 0; part--)
        {
            string name = Encoding.UTF8.GetString(from.ReadBytes(from.ReadByte()));
            for (int i = Count(from); i > 0; i--) triangles.Add((name, new[] { Point(from), Point(from), Point(from) }));
        }
        if (from.BaseStream.Position != file.Length) throw new InvalidDataException("icon.bin is longer than it should be");
        return triangles.ToLookup(entry => entry.Part, entry => entry.Corners);
    }

    private static Vector2 Point(BinaryReader from) => new Vector2(from.ReadSingle(), from.ReadSingle());

    private static int Count(BinaryReader from)
    {
        int count = from.ReadInt32();
        return count > 0 && count < 1 << 16 ? count : throw new InvalidDataException("icon.bin is broken");
    }
}
