using System;
using System.IO;
using System.Text;

namespace Peregrine;

/// <summary>
/// Our own shapes, as model/export.py writes them into shapes.bin. Everything is in the aircraft's axes and in metres: x to the
/// right, y up, z ahead. Doors, cells, flaps and flame are only there for the right side; the left is their mirror image.
/// </summary>
internal sealed class Shapes
{
    /// <summary>Numbers per corner: place, normal, and place in the picture.</summary>
    internal const int Numbers = 8;

    /// <summary>The flaps are stored just out of the hood, halfway and closed.</summary>
    internal const int Stages = 3;

    internal enum Sheet : byte { Skin, Glow, Window }

    internal sealed class Piece
    {
        /// <summary>The Huntsman's part beneath it, or a name for our own: canard_R, door_R0, bay_R, cap_R, missile_R.</summary>
        internal string Part;
        internal Sheet Sheet;
        internal float[] Corners;
        internal ushort[] Triangles;
    }

    /// <summary>One sheet of the flame: which axis it stands across, where on it, and where its picture is, in pixels from the bottom left.</summary>
    internal struct FlameSheet
    {
        internal int Axis, Column, Row, Width, Height;
        internal float Place;
    }

    internal sealed class FlameData
    {
        /// <summary>The middle of the slot, and the box that holds the flame, relative to it.</summary>
        internal float[] Centre, Low, High;
        /// <summary>How many sheets stand across x, y and z.</summary>
        internal int[] Counts;
        /// <summary>Width of the whole picture, and how many moments lie side by side in it.</summary>
        internal int Side, Frames;
        /// <summary>What white in the picture stands for.</summary>
        internal float Most;
        internal FlameSheet[] Sheets;
    }

    internal readonly Piece[] Pieces;

    /// <summary>The exhaust's flaps and their glowing edges: for each stage, the corners of loose triangles.</summary>
    internal readonly float[][] Flaps, FlapEdges;

    internal readonly FlameData Flame;

    /// <summary>The hinge of each launcher door: where it starts and ends.</summary>
    internal readonly float[][] Doors;

    /// <summary>Where the nose of each micromissile sits.</summary>
    internal readonly float[][] Cells;

    internal Shapes(byte[] file)
    {
        using var from = new BinaryReader(new MemoryStream(file, false));
        if (Encoding.ASCII.GetString(from.ReadBytes(4)) != "PG01") throw new InvalidDataException("shapes.bin is not ours, or from another version");
        Pieces = new Piece[Count(from)];
        for (int i = 0; i < Pieces.Length; i++)
        {
            var piece = new Piece { Part = Encoding.UTF8.GetString(from.ReadBytes(from.ReadByte())), Sheet = (Sheet)from.ReadByte() };
            int corners = Count(from), triangles = Count(from);
            piece.Corners = Floats(from, corners * Numbers);
            piece.Triangles = new ushort[triangles];
            for (int k = 0; k < triangles; k++)
                if ((piece.Triangles[k] = from.ReadUInt16()) >= corners) throw new InvalidDataException($"{piece.Part} is broken");
            Pieces[i] = piece;
        }
        Flaps = StagesOf(from);
        FlapEdges = StagesOf(from);
        Flame = new FlameData
        {
            Centre = Floats(from, 3), Low = Floats(from, 3), High = Floats(from, 3), Counts = new[] { from.ReadInt32(), from.ReadInt32(), from.ReadInt32() },
            Side = from.ReadInt32(), Frames = from.ReadInt32(), Most = from.ReadSingle(), Sheets = new FlameSheet[Count(from)]
        };
        for (int i = 0; i < Flame.Sheets.Length; i++)
        {
            var sheet = new FlameSheet { Axis = from.ReadInt32(), Place = from.ReadSingle() };
            sheet.Column = from.ReadInt32();
            sheet.Row = from.ReadInt32();
            sheet.Width = from.ReadInt32();
            sheet.Height = from.ReadInt32();
            Flame.Sheets[i] = sheet;
        }
        Doors = Rows(from, 6);
        Cells = Rows(from, 3);
        if (from.BaseStream.Position != file.Length) throw new InvalidDataException("shapes.bin is longer than it should be");
    }

    private static int Count(BinaryReader from)
    {
        int count = from.ReadInt32();
        return count >= 0 && count < 1 << 20 ? count : throw new InvalidDataException("shapes.bin is broken");
    }

    private static float[] Floats(BinaryReader from, int count)
    {
        byte[] raw = from.ReadBytes(count * sizeof(float));
        if (raw.Length != count * sizeof(float)) throw new EndOfStreamException("shapes.bin is cut off");
        var values = new float[count];
        Buffer.BlockCopy(raw, 0, values, 0, raw.Length);
        return values;
    }

    private static float[][] StagesOf(BinaryReader from)
    {
        int corners = Count(from);
        var stages = new float[Stages][];
        for (int i = 0; i < Stages; i++) stages[i] = Floats(from, corners * Numbers);
        return stages;
    }

    private static float[][] Rows(BinaryReader from, int numbers)
    {
        var rows = new float[Count(from)][];
        for (int i = 0; i < rows.Length; i++) rows[i] = Floats(from, numbers);
        return rows;
    }
}
