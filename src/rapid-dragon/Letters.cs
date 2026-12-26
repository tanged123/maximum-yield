using System.Collections.Generic;
using UnityEngine;

namespace RapidDragon
{
    /// <summary>Stencilled words, made of flat bars.</summary>
    internal static class Letters
    {
        /// <summary>Each letter's strokes as x, y pairs on a grid 4 wide and 6 high. A dash lifts the pen.</summary>
        private static readonly Dictionary<char, string> Strokes = new Dictionary<char, string>
        {
            ['R'] = "00 06 36 45 44 33 03 - 23 40", ['A'] = "00 05 16 36 45 40 - 02 42", ['P'] = "00 06 36 45 44 33 03",
            ['I'] = "20 26", ['D'] = "00 06 26 44 42 20 00", ['G'] = "45 36 16 05 01 10 30 41 43 23", ['O'] = "10 01 05 16 36 45 41 30 10", ['N'] = "00 06 40 46"
        };

        /// <summary>Writes a word round <paramref name="middle"/>. <paramref name="right"/> is the reading direction and <paramref name="outward"/> faces the reader.</summary>
        internal static void Write(Shape shape, string word, Vector3 middle, Vector3 right, Vector3 outward, float height)
        {
            float unit = height / 6f, step = unit * 5.6f, start = -(word.Length * step - 1.6f * unit) * .5f;
            for (int i = 0; i < word.Length; i++)
            {
                if (!Strokes.TryGetValue(word[i], out string strokes)) continue;
                Vector3? last = null;
                foreach (string stop in strokes.Split(' '))
                {
                    if (stop == "-") { last = null; continue; }
                    Vector3 next = middle + right * (start + i * step + (stop[0] - '0') * unit) + Vector3.up * ((stop[1] - '3') * unit);
                    if (last.HasValue)
                    {
                        // Longer by half a stroke at both ends, so that corners close.
                        Vector3 along = (next - last.Value).normalized * (unit * .4f);
                        shape.Bar(Paint.Letters, last.Value - along, next + along, outward, .008f, unit * .85f);
                    }
                    last = next;
                }
            }
        }
    }
}
