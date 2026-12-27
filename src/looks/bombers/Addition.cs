using UnityEngine;

namespace Looks.Bombers;

/// <summary>Faces to add to one part of an aircraft, as model/export.py writes them.</summary>
internal sealed class Addition
{
    /// <summary>The part's place below the aircraft.</summary>
    internal string Path;

    /// <summary>How many points the mod's own mesh has.</summary>
    internal int Before;

    /// <summary>Which of the part's materials the new faces wear.</summary>
    internal int Material;

    /// <summary>Its corners are counted from our own first point.</summary>
    internal Shape Shape;

    /// <summary>Faces of the mod's own that get another place on the paint sheet: how far away, and which, by their number in the material.</summary>
    internal (Vector2 by, ushort[] faces)[] Moves;

    internal static Addition[] Read(Reader file)
    {
        var all = new Addition[file.Byte()];
        for (int a = 0; a < all.Length; a++)
        {
            Addition one = all[a] = new Addition { Path = file.Text(), Before = file.Short(), Material = file.Byte() };
            one.Shape = Shape.ReadMixed(file, file.Short());
            one.Shape.Corners = new[] { file.Corners() };
            one.Moves = new (Vector2, ushort[])[file.Byte()];
            for (int m = 0; m < one.Moves.Length; m++) one.Moves[m] = (file.One<Vector2>(), file.Many<ushort>(file.Short()));
        }
        file.End();
        return all;
    }
}
