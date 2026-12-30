using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Nightjar;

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

        internal static Shape Read(BinaryReader reader)
        {
            int corners = Model.Count(reader, 65536), triangles = Model.Count(reader, 1000000);
            return new Shape { Corners = Floats(reader, corners * Numbers), Triangles = Shorts(reader, triangles) };
        }

        /// <summary>The triangles that lie wholly ahead of a point, or null if there are none.</summary>
        internal Shape Ahead(float z)
        {
            var places = new Dictionary<ushort, ushort>();
            var corners = new List<float>();
            var triangles = new List<ushort>();
            for (int i = 0; i + 2 < Triangles.Length; i += 3)
            {
                if (Z(i) < z || Z(i + 1) < z || Z(i + 2) < z) continue;
                for (int k = i; k < i + 3; k++)
                {
                    if (!places.TryGetValue(Triangles[k], out ushort place))
                    {
                        places.Add(Triangles[k], place = (ushort)places.Count);
                        for (int n = 0; n < Numbers; n++) corners.Add(Corners[Triangles[k] * Numbers + n]);
                    }
                    triangles.Add(place);
                }
            }
            return triangles.Count == 0 ? null : new Shape { Corners = corners.ToArray(), Triangles = triangles.ToArray() };

            float Z(int corner) => Corners[Triangles[corner] * Numbers + 2];
        }
    }

    internal sealed class Piece
    {
        /// <summary>The aircraft part that carries it, by the KR-67's name, "$" for the aircraft itself.</summary>
        internal string Part;

        /// <summary>What it moves with inside that part: a <see cref="Mover"/>, a lamp ("light_L"), or empty for the hull.</summary>
        internal string Holder;

        /// <summary>Whether it is one of the strips that glow for formation flying.</summary>
        internal bool Light;

        internal Shape[] Shapes;
    }

    /// <summary>Something that turns about a line of its own.</summary>
    internal sealed class Mover
    {
        internal string Name, Part;

        /// <summary>The KR-67's door that it follows. Empty for the control surfaces.</summary>
        internal string Source;

        /// <summary>A point on the line, and its direction.</summary>
        internal float[] At, Line;

        /// <summary>How far a door opens, and how far a control surface may go to either side, in degrees.</summary>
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
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "NJ72") throw new InvalidDataException("this is not the model of this version");
        var model = new Model();
        for (int i = Count(reader, 1000); i > 0; i--)
        {
            var piece = new Piece { Part = reader.ReadString(), Holder = reader.ReadString(), Light = reader.ReadByte() == 1, Shapes = new Shape[Levels] };
            for (int level = 0; level < Levels; level++) piece.Shapes[level] = Shape.Read(reader);
            model.Pieces.Add(piece);
        }
        for (int i = Count(reader, 100); i > 0; i--)
        {
            var mover = new Mover
            {
                Name = reader.ReadString(), Part = reader.ReadString(), Source = reader.ReadString(),
                At = Floats(reader, 3), Line = Floats(reader, 3), Angle = reader.ReadSingle()
            };
            model.Movers.Add(mover.Name, mover);
        }
        for (int i = Count(reader, 100); i > 0; i--)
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

    internal static int Count(BinaryReader reader, int most)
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
