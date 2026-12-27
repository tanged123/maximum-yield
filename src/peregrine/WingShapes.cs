using System;
using System.IO;
using System.Text;

namespace Peregrine;

/// <summary>
/// The swing wings, as model/wings.py writes them into wings.bin. They replace the skin of the Huntsman's wings, in the aircraft's
/// axes and in metres like <see cref="Shapes"/>.
///
/// The wing turns beneath fixed plates of the hull. Its pieces turn as a whole. What bends beside that is stored for a number of
/// stages.
/// </summary>
internal sealed class WingShapes
{
    /// <summary>Numbers per changing corner and stage: how far its place and its normal are from where they start.</summary>
    internal const int Changes = 6;

    internal sealed class Piece
    {
        /// <summary>The Huntsman's part whose look it takes over. A * stands for both sides.</summary>
        internal string Part;
        /// <summary>It wears the hull's picture, otherwise that of our own shapes.</summary>
        internal bool OfHull;
        /// <summary>It belongs to the wing and turns with it. It is stored as it lies while the wing is spread.</summary>
        internal bool Turns;
        /// <summary>It lines the inside, and is only there while the wing moves or is swept.</summary>
        internal bool Lining;
        /// <summary>1 for right, -1 for left, 0 for a piece of the right side that is there mirrored on the left as well.</summary>
        internal int Side;
        /// <summary><see cref="Shapes.Numbers"/> for each corner.</summary>
        internal float[] Corners;
        internal ushort[] Triangles;
        /// <summary>The corners that bend, and by how much at each stage.</summary>
        internal ushort[] Bending;
        internal float[][] Bends;
    }

    /// <summary>How far the wing has turned at each stage, from above 0 to 1.</summary>
    internal readonly float[] Stages;

    internal readonly Piece[] Pieces;

    internal WingShapes(byte[] file)
    {
        using var from = new BinaryReader(new MemoryStream(file, false));
        if (Encoding.ASCII.GetString(from.ReadBytes(4)) != "PW02") throw new InvalidDataException("wings.bin is not ours, or from another version");
        float places = from.ReadSingle(), directions = from.ReadSingle();
        Stages = new float[Count(from)];
        for (int i = 0; i < Stages.Length; i++)
        {
            Stages[i] = from.ReadSingle();
            if (!(Stages[i] > (i == 0 ? 0f : Stages[i - 1]))) throw new InvalidDataException("the stages in wings.bin are out of order");
        }
        if (Stages.Length == 0 || Math.Abs(Stages[Stages.Length - 1] - 1f) > 1e-5f) throw new InvalidDataException("wings.bin has no last stage");
        Pieces = new Piece[Count(from)];
        for (int i = 0; i < Pieces.Length; i++) Pieces[i] = Read(from, 1f / places, 1f / directions);
        if (from.BaseStream.Position != file.Length) throw new InvalidDataException("wings.bin is longer than it should be");
    }

    private Piece Read(BinaryReader from, float place, float direction)
    {
        var piece = new Piece { Part = Encoding.UTF8.GetString(from.ReadBytes(from.ReadByte())), OfHull = from.ReadByte() == 0, Turns = from.ReadByte() != 0, Lining = from.ReadByte() != 0, Side = from.ReadSByte() };
        int corners = Count(from), triangles = Count(from);
        piece.Corners = new float[corners * Shapes.Numbers];
        Fill(from, piece.Corners, sizeof(float));
        piece.Triangles = new ushort[triangles];
        Fill(from, piece.Triangles, sizeof(ushort));
        piece.Bending = new ushort[Count(from)];
        Fill(from, piece.Bending, sizeof(ushort));
        if (Array.Exists(piece.Triangles, corner => corner >= corners) || Array.Exists(piece.Bending, corner => corner >= corners))
            throw new InvalidDataException($"{piece.Part} is broken");
        piece.Bends = new float[Stages.Length][];
        var raw = new short[piece.Bending.Length * Changes];
        for (int stage = 0; stage < Stages.Length; stage++)
        {
            Fill(from, raw, sizeof(short));
            float[] bend = piece.Bends[stage] = new float[raw.Length];
            for (int k = 0; k < raw.Length; k++) bend[k] = raw[k] * (k % Changes < 3 ? place : direction);
        }
        return piece;
    }

    private static int Count(BinaryReader from)
    {
        int count = from.ReadInt32();
        return count >= 0 && count < 1 << 20 ? count : throw new InvalidDataException("wings.bin is broken");
    }

    private static void Fill(BinaryReader from, Array values, int size)
    {
        byte[] raw = from.ReadBytes(values.Length * size);
        if (raw.Length != values.Length * size) throw new EndOfStreamException("wings.bin is cut off");
        Buffer.BlockCopy(raw, 0, values, 0, raw.Length);
    }
}
