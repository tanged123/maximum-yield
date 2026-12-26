// Writes the boxes, straps and yoke as Wavefront files, for pictures or measuring. run.sh builds it: model/run.sh <game folder> <folder>
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using RapidDragon;
using UnityEngine;

internal static class Export
{
    private static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (int rows in new[] { 3, 2 })
        {
            var crate = new Crate(3, rows);
            Write(crate.Box(), Path.Combine(args[0], $"box{crate.Missiles}.obj"));
            Write(crate.Straps(), Path.Combine(args[0], $"straps{crate.Missiles}.obj"));
            File.WriteAllLines(Path.Combine(args[0], $"seats{crate.Missiles}.txt"), Enumerable.Range(0, crate.Missiles).Select(i => crate.Seat(i)).Select(p => $"{p.x} {p.y} {p.z}"));
            Console.WriteLine($"{crate.Missiles} missiles: {crate.Width:0.00} x {crate.Height:0.00} m, {crate.Box().Faces.Count / 3} triangles");
        }
        Write(Crate.Yoke(), Path.Combine(args[0], "yoke.obj"));
        File.WriteAllLines(Path.Combine(args[0], "colours.txt"), Shape.Colours.Select(c => $"{c.r} {c.g} {c.b}"));
    }

    /// <summary>Unity's axes are left-handed, so y and z change places. The faces then turn the usual way.</summary>
    private static void Write(Shape shape, string file)
    {
        using (var to = new StreamWriter(file))
        {
            foreach (Vector3 p in shape.Points) to.WriteLine($"v {p.x} {p.z} {p.y}");
            foreach (Vector2 p in shape.Places) to.WriteLine($"vt {p.x} {p.y}");
            for (int i = 0; i < shape.Faces.Count; i += 3)
                to.WriteLine("f " + string.Join(" ", shape.Faces.Skip(i).Take(3).Select(f => $"{f + 1}/{f + 1}")));
        }
    }
}
