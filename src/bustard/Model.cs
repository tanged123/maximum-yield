using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Bustard;

/// <summary>
/// What model/export.py writes into shapes.bin. Everything is in the aircraft's own axes and metres, with all flaps and doors at
/// rest. Only numbers, so that it can be checked without the game.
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

    /// <summary>What a piece is covered with: the painted skin, bare metal, a lamp or a strip that glows for formation flying, or the canopy's glass.</summary>
    internal enum Sheet : byte { Skin, Metal, Light, Glass, Cabin }

    internal sealed class Piece
    {
        /// <summary>The aircraft part that carries it, by the CI-22's name, "$" for the aircraft itself.</summary>
        internal string Part;

        /// <summary>What it moves with inside that part: a <see cref="Mover"/>, or empty for the hull.</summary>
        internal string Holder;

        internal Sheet Sheet;

        internal Shape[] Shapes;
    }

    /// <summary>Something that turns about a line of its own.</summary>
    internal sealed class Mover
    {
        internal string Name, Part;

        /// <summary>The other mover that carries it, or empty if the part does.</summary>
        internal string Parent;

        /// <summary>A point on the line, and its direction.</summary>
        internal float[] At, Line;

        /// <summary>How far a bay door opens, how far a gear door shuts, and how far a control surface may go to either side, in degrees.</summary>
        internal float Angle;
    }

    /// <summary>What shots and crashes hit.</summary>
    internal sealed class Solid
    {
        internal string Part;
        internal float[] Points;
        internal ushort[] Triangles;
    }

    internal readonly List<Piece> Pieces = new List<Piece>();
    internal readonly Dictionary<string, Mover> Movers = new Dictionary<string, Mover>();
    internal readonly List<Solid> Solids = new List<Solid>();

    internal static Model Read(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data, false));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "UC48") throw new InvalidDataException("this is not the model of this version");
        var model = new Model();
        for (int i = Count(reader, 1000); i > 0; i--)
        {
            var piece = new Piece { Part = reader.ReadString(), Holder = reader.ReadString(), Sheet = (Sheet)reader.ReadByte(), Shapes = new Shape[Levels] };
            for (int level = 0; level < Levels; level++)
            {
                int corners = Count(reader, 65536), triangles = Count(reader, 1000000);
                piece.Shapes[level] = new Shape { Corners = Floats(reader, corners * Shape.Numbers), Triangles = Shorts(reader, triangles) };
            }
            model.Pieces.Add(piece);
        }
        for (int i = Count(reader, 200); i > 0; i--)
        {
            var mover = new Mover
            {
                Name = reader.ReadString(), Part = reader.ReadString(), Parent = reader.ReadString(),
                At = Floats(reader, 3), Line = Floats(reader, 3), Angle = reader.ReadSingle()
            };
            model.Movers.Add(mover.Name, mover);
        }
        for (int i = Count(reader, 200); i > 0; i--)
        {
            var solid = new Solid { Part = reader.ReadString() };
            int corners = Count(reader, 256), triangles = Count(reader, 10000);
            solid.Points = Floats(reader, corners * 3);
            solid.Triangles = Shorts(reader, triangles);
            model.Solids.Add(solid);
        }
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
