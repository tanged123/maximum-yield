using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace F15Eagle
{
    /// <summary>
    /// The F-15E model in the form that model/convert.py writes: for each part of the aircraft and each picture sheet one
    /// piece, in three levels of detail. Coordinates are the aircraft's own, with the gear down and the canopy closed.
    /// </summary>
    internal sealed class Model
    {
        internal const int Levels = 3;

        /// <summary>One level of a piece: x, y, z of each corner and of its normal, two numbers for the picture, and triangles.</summary>
        internal sealed class Shape
        {
            internal float[] Points, Normals, Places;
            internal int[] Triangles;
        }

        internal sealed class Piece
        {
            /// <summary>The part that carries it, by the F-15EX's name, "$" for the aircraft itself.</summary>
            internal string Part;

            /// <summary>What it turns with inside that part, or null for the skin.</summary>
            internal string Pivot;

            /// <summary>A gear door that the model shows closed. The others are shown open.</summary>
            internal bool Closed;

            /// <summary>"skin", "cockpit" or "glass".</summary>
            internal string Sheet;

            internal Shape[] Shapes;
        }

        internal List<Piece> Pieces { get; } = new List<Piece>();

        /// <param name="memory">The unpacked model file.</param>
        internal static Model Read(MemoryStream memory)
        {
            using var reader = new BinaryReader(memory);
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "F15S" || reader.ReadInt32() != Levels) throw new InvalidDataException("this is not the model file of this version");
            var model = new Model();
            int count = Count(reader, 1000);
            for (int i = 0; i < count; i++) model.Pieces.Add(ReadPiece(reader));
            if (memory.Position != memory.Length) throw new InvalidDataException("the model file is longer than it should be");
            return model;
        }

        private static Piece ReadPiece(BinaryReader reader)
        {
            string[] place = ReadText(reader).Split('/');
            var piece = new Piece { Part = place[0], Pivot = place.Length > 1 ? place[1] : null, Sheet = ReadText(reader), Shapes = new Shape[Levels] };
            if (piece.Pivot != null && piece.Pivot.StartsWith("closed:", StringComparison.Ordinal))
            {
                piece.Closed = true;
                piece.Pivot = piece.Pivot.Substring("closed:".Length);
            }
            for (int level = 0; level < Levels; level++)
            {
                int points = Count(reader, 500000), corners = Count(reader, 3000000);
                piece.Shapes[level] = new Shape
                {
                    Points = Numbers<float>(reader, 3 * points), Normals = Numbers<float>(reader, 3 * points), Places = Numbers<float>(reader, 2 * points),
                    Triangles = Numbers<int>(reader, corners)
                };
            }
            return piece;
        }

        private static T[] Numbers<T>(BinaryReader reader, int count) where T : struct
        {
            byte[] bytes = reader.ReadBytes(4 * count);
            if (bytes.Length != 4 * count) throw new EndOfStreamException("the model file is cut off");
            var numbers = new T[count];
            Buffer.BlockCopy(bytes, 0, numbers, 0, bytes.Length);
            return numbers;
        }

        private static string ReadText(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(Count(reader, 200)));

        private static int Count(BinaryReader reader, int most)
        {
            int count = reader.ReadInt32();
            return count >= 0 && count <= most ? count : throw new InvalidDataException($"the model file has a count of {count}");
        }
    }
}
