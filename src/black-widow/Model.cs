using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BlackWidow;

/// <summary>
/// What model/export.py writes into shapes.bin. Everything is in the aircraft's own axes and metres, with the gear down and all
/// flaps and doors at rest. Only numbers, so that it can be checked without the game.
/// </summary>
internal sealed class Model
{
    internal const int Levels = 3;

    /// <summary>One level of detail: for each corner place, normal, place in the picture and tangent, and the triangles.</summary>
    internal sealed class Shape
    {
        internal const int Numbers = 12;
        internal float[] Corners;
        internal ushort[] Triangles;

        internal int Count => Corners.Length / Numbers;
    }

    internal sealed class Piece
    {
        /// <summary>The aircraft part that carries it, by the KR-67's name, "$" for the aircraft itself.</summary>
        internal string Part;

        /// <summary>What it moves with inside that part, empty for the hull.</summary>
        internal string Holder;

        /// <summary>"skin", "canopy", "glass" or "light".</summary>
        internal string Sheet;

        internal Shape[] Shapes;
    }

    /// <summary>A line that something turns about: a point on it and its direction.</summary>
    internal readonly struct Hinge
    {
        internal readonly float[] At, Line;

        internal Hinge(float[] numbers)
        {
            At = new[] { numbers[0], numbers[1], numbers[2] };
            Line = new[] { numbers[3], numbers[4], numbers[5] };
        }
    }

    /// <summary>What shots and crashes hit, for the parts that differ most from the KR-67's.</summary>
    internal sealed class Solid
    {
        internal string Part;
        internal float[] Points;
        internal ushort[] Triangles;
    }

    /// <summary>
    /// How one piece of the landing gear moves from where it is with the gear down: seven numbers a step, a shift and a turn.
    /// </summary>
    internal sealed class Movement
    {
        /// <summary>From folded to down, and from hanging free to pressed in all the way.</summary>
        internal float[] Fold, Press;
    }

    internal sealed class Wheel
    {
        internal float[] Middle;

        /// <summary>How far up the wheel is at each step of <see cref="Movement.Press"/>.</summary>
        internal float[] Rise;
    }

    private static readonly string[] Sheets = { "skin", "canopy", "glass", "light" };

    internal readonly List<Piece> Pieces = new List<Piece>();
    internal readonly Dictionary<string, Hinge> Hinges = new Dictionary<string, Hinge>();
    internal readonly List<Solid> Solids = new List<Solid>();
    internal readonly Dictionary<string, Movement> Gear = new Dictionary<string, Movement>();

    /// <summary>The nose wheel, the left and the right main wheel.</summary>
    internal readonly Wheel[] Wheels = new Wheel[3];

    internal static Model Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "BW23") throw new InvalidDataException("this is not the model of this version");
        var model = new Model();
        for (int i = Count(reader, 1000); i > 0; i--)
        {
            var piece = new Piece { Part = reader.ReadString(), Holder = reader.ReadString(), Sheet = Sheets[reader.ReadByte()], Shapes = new Shape[Levels] };
            for (int level = 0; level < Levels; level++)
            {
                int corners = Count(reader, 65536), triangles = Count(reader, 1000000);
                piece.Shapes[level] = new Shape { Corners = Floats(reader, corners * Shape.Numbers), Triangles = Shorts(reader, triangles) };
            }
            model.Pieces.Add(piece);
        }
        for (int i = Count(reader, 100); i > 0; i--) model.Hinges.Add(reader.ReadString(), new Hinge(Floats(reader, 6)));
        for (int i = Count(reader, 100); i > 0; i--)
        {
            var solid = new Solid { Part = reader.ReadString() };
            int corners = Count(reader, 256), triangles = Count(reader, 10000);
            solid.Points = Floats(reader, corners * 3);
            solid.Triangles = Shorts(reader, triangles);
            model.Solids.Add(solid);
        }
        int moves = Count(reader, 1000), fold = Count(reader, 1000), press = Count(reader, 1000);
        for (int i = 0; i < moves; i++)
            model.Gear.Add(reader.ReadString(), new Movement { Fold = Floats(reader, fold * 7), Press = Floats(reader, press * 7) });
        for (int i = 0; i < model.Wheels.Length; i++) model.Wheels[i] = new Wheel { Middle = Floats(reader, 3), Rise = Floats(reader, press) };
        if (reader.BaseStream.Position != data.Length) throw new InvalidDataException("the model is longer than it should be");
        return model;
    }

    private static int Count(BinaryReader reader, int most)
    {
        int count = reader.ReadInt32();
        return count >= 0 && count <= most ? count : throw new InvalidDataException($"{count} is not a sensible number");
    }

    private static float[] Floats(BinaryReader reader, int count)
    {
        var numbers = new float[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, numbers, 0, count * 4);
        return numbers;
    }

    private static ushort[] Shorts(BinaryReader reader, int count)
    {
        var numbers = new ushort[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 2), 0, numbers, 0, count * 2);
        return numbers;
    }
}
