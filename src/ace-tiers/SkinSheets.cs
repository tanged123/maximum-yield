using System;
using System.Collections.Generic;
using UnityEngine;

namespace AceTiers
{
    /// <summary>Several square paint sheets side by side on one larger square, for a painter that knows only one per aircraft.</summary>
    internal sealed class SkinSheets
    {
        /// <summary>The graphics card copies compressed pictures in blocks, which sizes in powers of two always fit.</summary>
        private const int Single = 2048, Largest = 4096;
        /// <summary>Of the brightness map: the darkest line, and what changes nothing.</summary>
        private const byte Darkest = 72, Plain = 128;
        /// <summary>The same step from a paint's light to the map as in NO Aces High.</summary>
        private const float Strength = 0.6f * 255f;
        /// <summary>Between the strongest and the weakest of a pixel's three colours, of 255. Military paint stays far below.</summary>
        private const int Colourful = 110;

        internal readonly int Across, Tile;
        private readonly Dictionary<string, int> sheets;

        internal SkinSheets(int count, Dictionary<string, int> sheets)
        {
            if (count < 1 || count > 16) throw new ArgumentOutOfRangeException(nameof(count), count, "paint sheets");
            Across = count == 1 ? 1 : count <= 4 ? 2 : 4;
            Tile = count == 1 ? Single : Largest / Across;
            this.sheets = sheets;
        }

        internal int Size => Across * Tile;

        /// <returns>-1 for a part that keeps its own paint.</returns>
        internal int SheetOf(string id) => sheets.TryGetValue(id, out int sheet) ? sheet : -1;

        /// <summary>The lower left corner of a sheet's place, in pixels.</summary>
        internal Vector2Int Corner(int sheet) => new Vector2Int(sheet % Across * Tile, sheet / Across * Tile);

        /// <summary>A place on one sheet (0 to 1) as a place on the large one. A triangle has to lie on the first picture (see Away); what is beyond its edge is the edge.</summary>
        internal Vector2 Place(int sheet, Vector2 at)
        {
            if (sheet < 0) return Vector2.zero;
            if (Across == 1) return at;
            float edge = 0.5f / Tile;
            return new Vector2((sheet % Across + Mathf.Clamp(at.x, edge, 1f - edge)) / Across, (sheet / Across + Mathf.Clamp(at.y, edge, 1f - edge)) / Across);
        }

        /// <summary>How many whole pictures a triangle lies away from the first one. A mod's skin can lie anywhere, because pictures repeat.</summary>
        internal static Vector2 Away(Vector2 a, Vector2 b, Vector2 c) => new Vector2(Mathf.Floor((a.x + b.x + c.x) / 3f), Mathf.Floor((a.y + b.y + c.y) / 3f));

        /// <summary>
        /// The panel lines of the old paint, as the brightness map that NO Aces High lays over its own (128 changes nothing).
        /// The mod's own reading would keep every edge, so the old roundels, numbers and camouflage would show through.
        /// </summary>
        /// <param name="pictures">The old paint, a picture of Tile by Tile for each sheet, or null where it can't be read.</param>
        internal byte[] Detail(Color32[][] pictures)
        {
            var all = new byte[Size * Size];
            for (int i = 0; i < all.Length; i++) all[i] = Plain;
            for (int sheet = 0; sheet < pictures.Length; sheet++)
            {
                if (pictures[sheet] == null) continue;
                byte[] lines = Lines(pictures[sheet], Tile);
                Vector2Int corner = Corner(sheet);
                for (int row = 0; row < Tile; row++) Array.Copy(lines, row * Tile, all, (corner.y + row) * Size + corner.x, Tile);
            }
            return all;
        }

        /// <summary>Dark lines thinner than twice the reach, but none on or near a strong colour, which only markings have.</summary>
        internal static byte[] Lines(Color32[] picture, int size)
        {
            int reach = Math.Max(1, size / 512);
            var light = new float[picture.Length];
            var marking = new float[picture.Length];
            for (int i = 0; i < picture.Length; i++)
            {
                Color32 c = picture[i];
                light[i] = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f + 0.02f;
                marking[i] = Math.Max(c.r, Math.Max(c.g, c.b)) - Math.Min(c.r, Math.Min(c.g, c.b)) > Colourful ? 1f : 0f;
            }
            float[] filled = Spread(Spread(light, size, reach, Math.Max), size, reach, Math.Min);
            marking = Spread(marking, size, reach * 5, Math.Max);
            var lines = new byte[picture.Length];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = marking[i] > 0f ? Plain : (byte)Math.Max(Darkest, Plain - (1f - light[i] / filled[i]) * Strength);
            return lines;
        }

        /// <summary>The largest or smallest value in a square around each pixel.</summary>
        private static float[] Spread(float[] from, int size, int reach, Func<float, float, float> pick)
        {
            float[] Along(float[] values, int step, int across)
            {
                var result = new float[values.Length];
                for (int line = 0; line < size; line++)
                    for (int at = 0; at < size; at++)
                    {
                        float best = values[line * across + at * step];
                        for (int other = Math.Max(0, at - reach); other <= Math.Min(size - 1, at + reach); other++) best = pick(best, values[line * across + other * step]);
                        result[line * across + at * step] = best;
                    }
                return result;
            }
            return Along(Along(from, 1, size), size, 1);
        }
    }
}
