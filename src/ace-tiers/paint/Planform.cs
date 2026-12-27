using System;
using System.Collections.Generic;
using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>
    /// The outline of an aircraft seen from one side, as a grid. For any point on it, it says how far behind the front
    /// edge and ahead of the rear edge the point is. So paint can follow the edges of any wing, canard or fin.
    /// </summary>
    internal sealed class Planform
    {
        private const float Cell = 0.05f;

        private readonly int across, along;
        private readonly float acrossMin, zMin;
        private readonly bool[] filled;
        private readonly float[] fromFront, fromRear;

        /// <param name="acrossMin">Lowest value of the axis that crosses the aircraft: |x| from above, y from the side.</param>
        internal Planform(float acrossMin, float acrossMax, float zMin, float zMax)
        {
            this.acrossMin = acrossMin;
            this.zMin = zMin;
            across = Mathf.CeilToInt((acrossMax - acrossMin) / Cell) + 2;
            along = Mathf.CeilToInt((zMax - zMin) / Cell) + 2;
            filled = new bool[across * along];
            fromFront = new float[across * along];
            fromRear = new float[across * along];
        }

        /// <summary>Adds a triangle; x is the crossing axis and y runs along the aircraft.</summary>
        internal void Add(Vector2 a, Vector2 b, Vector2 c)
        {
            a = ToGrid(a); b = ToGrid(b); c = ToGrid(c);
            int x0 = Low(a.x, b.x, c.x), x1 = High(across, a.x, b.x, c.x), y0 = Low(a.y, b.y, c.y), y1 = High(along, a.y, b.y, c.y);
            float area = Cross(b - a, c - a);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    var p = new Vector2(x, y);
                    // Half a cell of slack closes the hairline gaps between neighbouring triangles.
                    if (Mathf.Abs(area) < 1e-6f || Inside(p, a, b, c, area)) filled[x * along + y] = true;
                }
        }

        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float area)
        {
            float sign = Mathf.Sign(area);
            return Cross(b - a, p - a) * sign >= -0.5f * (b - a).magnitude
                && Cross(c - b, p - b) * sign >= -0.5f * (c - b).magnitude
                && Cross(a - c, p - c) * sign >= -0.5f * (a - c).magnitude;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private Vector2 ToGrid(Vector2 p) => new Vector2((p.x - acrossMin) / Cell, (p.y - zMin) / Cell);
        private static int Low(float a, float b, float c) => Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a, Mathf.Min(b, c))));
        private static int High(int size, float a, float b, float c) => Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(a, Mathf.Max(b, c))));

        /// <summary>Call once after the last triangle.</summary>
        internal void Finish()
        {
            for (int x = 0; x < across; x++)
            {
                float run = 0f;
                for (int y = along - 1; y >= 0; y--) fromFront[x * along + y] = run = filled[x * along + y] ? run + Cell : 0f;
                run = 0f;
                for (int y = 0; y < along; y++) fromRear[x * along + y] = run = filled[x * along + y] ? run + Cell : 0f;
            }
        }

        internal float FromFront(float crossing, float z) => Read(fromFront, crossing, z);
        internal float FromRear(float crossing, float z) => Read(fromRear, crossing, z);

        /// <summary>Blends the four nearest cells, so that edges come out smooth.</summary>
        private float Read(float[] grid, float crossing, float z)
        {
            float x = Mathf.Clamp((crossing - acrossMin) / Cell, 0f, across - 1.001f), y = Mathf.Clamp((z - zMin) / Cell, 0f, along - 1.001f);
            int i = (int)x, j = (int)y;
            float u = x - i, v = y - j;
            int at = i * along + j;
            return Mathf.Lerp(Mathf.Lerp(grid[at], grid[at + 1], v), Mathf.Lerp(grid[at + along], grid[at + along + 1], v), u);
        }
    }
}
