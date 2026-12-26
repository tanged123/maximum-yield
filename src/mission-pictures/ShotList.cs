using System;
using System.Collections.Generic;
using System.Globalization;

namespace MissionPictures;

/// <summary>
/// The pictures to take in a mission: one per line, as <c>unit name | bearing | height | distance</c>. Bearing is in
/// degrees clockwise from the unit's nose, height is the camera's angle above the unit in degrees, and distance is in
/// lengths of the unit. Empty lines and lines that start with # are skipped.
/// </summary>
internal static class ShotList
{
    internal const string FileName = "preview-shots.txt";

    internal readonly struct Shot
    {
        internal readonly string Unit;
        internal readonly float Bearing, Height, Distance;

        internal Shot(string unit, float bearing, float height, float distance)
        {
            Unit = unit;
            Bearing = bearing;
            Height = height;
            Distance = distance;
        }
    }

    internal static List<Shot> Parse(IEnumerable<string> lines, Action<string> onBadLine)
    {
        var shots = new List<Shot>();
        foreach (string line in lines)
        {
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
            string[] parts = line.Split('|');
            if (parts.Length == 4 && parts[0].Trim().Length > 0 && Number(parts[1], out float bearing) && Number(parts[2], out float height)
                && Number(parts[3], out float distance) && distance > 0f)
                shots.Add(new Shot(parts[0].Trim(), bearing, height, distance));
            else
                onBadLine(line);
        }
        return shots;
    }

    private static bool Number(string text, out float value) =>
        float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
