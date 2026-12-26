using System.Collections.Generic;
using System.Numerics;

namespace BlackWidow
{
    /// <summary>Draws the outline of a model as a white picture: every triangle is filled, and what is left is one flat shape.</summary>
    internal sealed class Silhouette
    {
        /// <summary>Small squares along each side of a pixel, for smooth edges.</summary>
        private const int Fine = 2;

        internal readonly int Width, Height;

        private readonly int wide, high;
        private readonly bool[] filled;

        internal Silhouette(int width, int height)
        {
            Width = width;
            Height = height;
            wide = width * Fine;
            high = height * Fine;
            filled = new bool[wide * high];
        }

        /// <summary>Corners in pixels from the picture's lower left, in either direction round.</summary>
        internal void Fill(Vector2 a, Vector2 b, Vector2 c)
        {
            a *= Fine;
            b *= Fine;
            c *= Fine;
            Vector2 least = Vector2.Min(a, Vector2.Min(b, c)), most = Vector2.Max(a, Vector2.Max(b, c));
            int left = System.Math.Max(0, (int)System.MathF.Floor(least.X)), right = System.Math.Min(wide - 1, (int)most.X);
            int bottom = System.Math.Max(0, (int)System.MathF.Floor(least.Y)), top = System.Math.Min(high - 1, (int)most.Y);
            for (int y = bottom; y <= top; y++)
                for (int x = left; x <= right; x++)
                {
                    var here = new Vector2(x + 0.5f, y + 0.5f);
                    float ab = Side(a, b, here), bc = Side(b, c, here), ca = Side(c, a, here);
                    if (ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f) filled[y * wide + x] = true;
                }
        }

        /// <summary>White RGBA, bottom row first, with one opacity along the edge and another inside it.</summary>
        internal byte[] Pixels(float edge, float edgeWidth, float inside)
        {
            var rim = new List<(int X, int Y)>();
            float reach = edgeWidth * Fine;
            for (int y = (int)-reach; y <= reach; y++)
                for (int x = (int)-reach; x <= reach; x++)
                    if (x * x + y * y <= reach * reach) rim.Add((x, y));

            var picture = new byte[Width * Height * 4];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float sum = 0f;
                    for (int i = 0; i < Fine * Fine; i++)
                    {
                        int u = x * Fine + i % Fine, v = y * Fine + i / Fine;
                        if (Filled(u, v)) sum += edge != inside && AtEdge(u, v) ? edge : inside;
                    }
                    int at = (y * Width + x) * 4;
                    picture[at] = picture[at + 1] = picture[at + 2] = 255;
                    picture[at + 3] = (byte)(255f * sum / (Fine * Fine) + 0.5f);
                }
            return picture;

            bool AtEdge(int u, int v)
            {
                foreach ((int dx, int dy) in rim)
                    if (!Filled(u + dx, v + dy)) return true;
                return false;
            }
        }

        private bool Filled(int x, int y) => x >= 0 && y >= 0 && x < wide && y < high && filled[y * wide + x];

        private static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    }
}
