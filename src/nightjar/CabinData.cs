using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Nightjar;

/// <summary>
/// What model/deck.py writes into deck.bin: the flight deck, joined by material, in metres from the pilot's eye. Only numbers, so that
/// it can be checked without the game.
/// </summary>
internal sealed class CabinData
{
    internal sealed class Finish
    {
        internal string Name;

        /// <summary>The picture that covers it: deck-(this).bin. Empty for a plain colour.</summary>
        internal string Picture;

        /// <summary>Red, green and blue, linear.</summary>
        internal float[] Colour;

        internal float Metal, Smooth, Glow;
    }

    internal sealed class Piece
    {
        /// <summary>What it moves with or shows: "stick", "throttle", "needle_vsi", "main" and so on. Empty for all that stands still.</summary>
        internal string Group;

        internal int Finish;
        internal Model.Shape Shape;
    }

    internal readonly List<Finish> Finishes = new List<Finish>();
    internal readonly List<Piece> Pieces = new List<Piece>();

    internal static CabinData Read(Stream stream)
    {
        using var reader = new BinaryReader(stream);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "ND72") throw new InvalidDataException("this is not the flight deck of this version");
        var data = new CabinData();
        for (int i = Model.Count(reader, 100); i > 0; i--)
            data.Finishes.Add(new Finish
            {
                Name = reader.ReadString(), Picture = reader.ReadString(), Colour = new[] { reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() },
                Metal = reader.ReadSingle(), Smooth = reader.ReadSingle(), Glow = reader.ReadSingle()
            });
        for (int i = Model.Count(reader, 1000); i > 0; i--)
        {
            var piece = new Piece { Group = reader.ReadString(), Finish = reader.ReadInt32(), Shape = Model.Shape.Read(reader) };
            if (piece.Finish < 0 || piece.Finish >= data.Finishes.Count) throw new InvalidDataException("a piece of the flight deck has no material");
            data.Pieces.Add(piece);
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("the flight deck is longer than it should be");
        return data;
    }
}
