using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Looks.Poeing;

/// <summary>
/// Poeing Pack finds the places of the YAL-1's badges by the places of its old paint sheet. These are the same badges, by the
/// places on our sheet: first to metres on the unrolled skin, then to a share of the badge (0 to 1 is inside).
/// </summary>
internal sealed class Charts
{
    private struct Chart
    {
        internal string Name;
        internal float Left, Top, Along, Around, Density, Width, Height;
    }

    /// <summary>A place that no badge covers.</summary>
    private static readonly Vector2 Nowhere = new Vector2(-9f, -9f);

    private readonly List<Chart> charts = new List<Chart>();
    private readonly float sheet, radius, sweepWing, sweepFin;

    internal Charts(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            string[] words = line.Split(' ');
            Func<int, float> number = i => float.Parse(words[i], CultureInfo.InvariantCulture);
            if (words[0] == "sheet") (sheet, radius, sweepWing, sweepFin) = (number(1), number(2), number(3), number(4));
            else charts.Add(new Chart { Name = words[0], Left = number(1), Top = number(2), Along = number(3), Around = number(4), Density = number(5), Width = number(6), Height = number(7) });
        }
        if (sheet <= 0f || charts.Count == 0) throw new InvalidDataException("the list of charts is empty");
    }

    /// <summary>area: the names of the mod's own list, Forward, Aft, Fin, LeftWing and RightWing.</summary>
    internal Vector2 Badge(string area, Vector2 place)
    {
        float x = place.x * sheet, y = (1f - place.y) * sheet;
        foreach (Chart chart in charts)
        {
            if (x < chart.Left - 1f || y < chart.Top - 1f || x > chart.Left + chart.Width + 1f || y > chart.Top + chart.Height + 1f) continue;
            float u = (x - chart.Left) / chart.Density + chart.Along, v = (y - chart.Top) / chart.Density + chart.Around;
            float side = chart.Name[chart.Name.Length - 1] == 'L' ? -1f : 1f;
            switch (area)
            {
                case "Forward" when chart.Name.StartsWith("hull"): return Around(u, v, side, 26.63f, .84f, .91f);
                case "Aft" when chart.Name.StartsWith("hull"): return Around(u, v, side, -18.36f, .17f, 3.54f);
                case "Fin" when chart.Name.StartsWith("fin"): return new Vector2(.5f + side * (u - sweepFin * v + 30.2f) / 1.31f, .5f + (v - 10.98f) / 1.31f);
                case "LeftWing" when chart.Name == "wingLT": return new Vector2(.5f + (u + 24f) / 3.48f, .5f + (v - sweepWing * Math.Abs(u) + 7.65f) / 3.48f);
                case "RightWing" when chart.Name == "wingRB": return new Vector2(.5f - (u - 24f) / 3.48f, .5f + (v - sweepWing * Math.Abs(u) + 7.65f) / 3.48f);
            }
            return Nowhere;
        }
        return Nowhere;
    }

    /// <summary>On the hull. v is 0 on the middle line of the roof and falls on the way down to the belly.</summary>
    private Vector2 Around(float u, float v, float side, float along, float height, float size)
    {
        float up = radius * Mathf.PI / 2f + v, middle = radius * Mathf.Asin(height / radius);
        return new Vector2(.5f + side * (u - along) / size, .5f + (up - middle) / size);
    }
}
