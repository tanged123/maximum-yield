using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MaximumYield.Shared.Deck;

/// <summary>
/// What shared/model/deck.py writes into deck.bin: an aircraft's own cockpit in the aircraft's axes and metres, with all controls and
/// needles at rest. Only numbers, so that it can be checked without the game.
/// </summary>
internal sealed class DeckData
{
    /// <summary>Screens and the canopy's inside get the materials of the aircraft that was copied.</summary>
    internal enum Look : byte { Solid, TwoSided, Glass, Screen, Canopy }

    internal sealed class Finish
    {
        internal string Name;
        internal Look Look;

        /// <summary>The pictures that cover it: deck-(this).bin. Empty where there is none. Gloss holds metal in red and smoothness in alpha.</summary>
        internal string Colour, Relief, Gloss, Glow;

        /// <summary>Linear red, green, blue, and how opaque glass is. It tints the picture.</summary>
        internal float[] Tint;

        /// <summary>The linear colour of its own light. It tints the glow picture.</summary>
        internal float[] Light;

        /// <summary>For finishes without a gloss picture.</summary>
        internal float Metal, Smooth;
    }

    /// <summary>Something that moves: a stick, a throttle or a needle.</summary>
    internal sealed class Mover
    {
        internal string Name;

        /// <summary>The mover that carries this one, or -1 for the cockpit itself. Always an earlier one.</summary>
        internal int Parent;

        internal Drive Drive;

        /// <summary>The point it turns about.</summary>
        internal float[] At;

        /// <summary>The line it turns about, or slides along if <see cref="Slides"/>.</summary>
        internal float[] Axis;

        internal bool Slides;
        internal Scale Scale;
    }

    internal sealed class Shape
    {
        /// <summary>Place, normal, place in the picture and tangent.</summary>
        internal const int Numbers = 12;
        internal float[] Corners;
        internal ushort[] Triangles;

        internal int Count => Corners.Length / Numbers;
    }

    internal sealed class Piece
    {
        /// <summary>The mover that carries it, or -1.</summary>
        internal int Mover;

        internal int Finish;

        /// <summary>For screens: which of the game's pages it shows, and whether only while the targeting camera is on or only while it is off.</summary>
        internal Page Page;

        internal Shape Shape;
    }

    internal enum Page : byte { Always, WithoutCamera, WithCamera }

    /// <summary>The pilot's eye.</summary>
    internal float[] Eye;

    internal readonly List<Finish> Finishes = new List<Finish>();
    internal readonly List<Mover> Movers = new List<Mover>();
    internal readonly List<Piece> Pieces = new List<Piece>();

    internal static DeckData Read(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "DECK" || reader.ReadInt32() != 1) throw new InvalidDataException("this is not the cockpit of this version");
        var data = new DeckData { Eye = Floats(reader, 3) };
        for (int i = Count(reader, 200); i > 0; i--)
            data.Finishes.Add(new Finish
            {
                Name = reader.ReadString(), Look = Known((Look)reader.ReadByte()), Colour = reader.ReadString(), Relief = reader.ReadString(), Gloss = reader.ReadString(),
                Glow = reader.ReadString(), Tint = Floats(reader, 4), Light = Floats(reader, 3), Metal = reader.ReadSingle(), Smooth = reader.ReadSingle()
            });
        for (int i = Count(reader, 200); i > 0; i--)
        {
            var mover = new Mover
            {
                Name = reader.ReadString(), Parent = reader.ReadInt32(), Drive = Known((Drive)reader.ReadByte()), At = Floats(reader, 3), Axis = Floats(reader, 3), Slides = reader.ReadByte() == 1,
                Scale = new Scale(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadByte() == 1)
            };
            if (mover.Parent < -1 || mover.Parent >= data.Movers.Count) throw new InvalidDataException($"{mover.Name} hangs on nothing");
            data.Movers.Add(mover);
        }
        for (int i = Count(reader, 2000); i > 0; i--)
        {
            var piece = new Piece { Mover = reader.ReadInt32(), Finish = reader.ReadInt32(), Page = Known((Page)reader.ReadByte()) };
            int corners = Count(reader, 65536), triangles = Count(reader, 1000000);
            piece.Shape = new Shape { Corners = Floats(reader, corners * Shape.Numbers), Triangles = Shorts(reader, triangles) };
            if (piece.Mover < -1 || piece.Mover >= data.Movers.Count || piece.Finish < 0 || piece.Finish >= data.Finishes.Count)
                throw new InvalidDataException("a piece of the cockpit has no material or no place");
            data.Pieces.Add(piece);
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("the cockpit is longer than it should be");
        return data;
    }

    private static T Known<T>(T value) where T : Enum => Enum.IsDefined(typeof(T), value) ? value : throw new InvalidDataException($"{value} is not a {typeof(T).Name} of this version");

    private static int Count(BinaryReader reader, int most)
    {
        int count = reader.ReadInt32();
        return count >= 0 && count <= most ? count : throw new InvalidDataException($"{count} is not a sensible number");
    }

    private static float[] Floats(BinaryReader reader, int count)
    {
        var numbers = new float[count];
        Buffer.BlockCopy(Bytes(reader, count * 4), 0, numbers, 0, count * 4);
        return numbers;
    }

    private static ushort[] Shorts(BinaryReader reader, int count)
    {
        var numbers = new ushort[count];
        Buffer.BlockCopy(Bytes(reader, count * 2), 0, numbers, 0, count * 2);
        return numbers;
    }

    private static byte[] Bytes(BinaryReader reader, int count)
    {
        byte[] bytes = reader.ReadBytes(count);
        return bytes.Length == count ? bytes : throw new EndOfStreamException("the cockpit is cut off");
    }
}
