using System.Collections.Generic;
using Flat = System.Numerics.Vector3;
using Mantis.Family;

namespace Mantis.Look;

/// <summary>Where the skin tears when a part breaks off. Nothing here needs the game.</summary>
internal static class TearLines
{
    /// <summary>In metres from the Mantis's origin: the wings break just inside the flaps, the tail behind the wheels' bay, the nose ahead of its wheel.</summary>
    internal const float Wing = 2.2f, Tail = -3.6f, Nose = 3.72f;

    /// <summary>How jagged the lines are.</summary>
    internal const float Torn = 0.11f;

    internal const int WingR = 0, WingL = 1, FinR = 2, FinL = 3, TailEnd = 4, NoseEnd = 5;

    /// <summary>One cut through the skin: the group beyond it, the direction to that group, and where.</summary>
    internal readonly struct Line
    {
        internal readonly int Group;
        internal readonly Flat Towards;
        internal readonly float At, Jagged;

        internal Line(int group, Flat towards, float at, float jagged = Torn)
        {
            Group = group;
            Towards = towards;
            At = at;
            Jagged = jagged;
        }
    }

    internal static Line[] Wings(float at) => new[] { new Line(WingR, Flat.UnitX, at), new Line(WingL, -Flat.UnitX, at) };

    /// <summary>The V-tail is one piece of two halves that don't touch.</summary>
    internal static readonly Line[] Fins = { new Line(FinR, Flat.UnitX, 0f, 0f), new Line(FinL, -Flat.UnitX, 0f, 0f) };
    internal static readonly Line TailLine = new Line(TailEnd, -Flat.UnitZ, -Tail), NoseLine = new Line(NoseEnd, Flat.UnitZ, Nose);

    /// <summary>What is left, and the pieces. Nothing is left of a shape that is all pieces.</summary>
    internal static (Sheet Left, List<(int Group, Sheet Piece)> Pieces) Cut(Sheet sheet, IEnumerable<Line> lines)
    {
        int end = sheet.Faces.Length;
        var pieces = new List<(int, Sheet)>();
        foreach (Line line in lines)
        {
            (Sheet near, Sheet far) = sheet.Cut(line.Towards, line.At, end, line.Jagged);
            if (far.At.Length == 0) continue;
            pieces.Add((line.Group, far));
            sheet = near;
        }
        return (sheet.At.Length == 0 ? null : sheet, pieces);
    }
}
