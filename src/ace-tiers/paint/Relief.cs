using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>
    /// NO Aces High keeps what is left of the aircraft's own paint after blurring, to show panel lines. Old camouflage,
    /// numbers and lettering stay visible that way. This keeps only thin marks: seams, hatches and rivets.
    /// </summary>
    internal static class Relief
    {
        /// <summary>Widest mark that is kept, in pixels of a 2048 picture. Seams are 1 to 4 wide, painted letters 8 and more.</summary>
        private const int Widest = 5;
        private const int Neutral = 128;

        /// <returns>For each pixel how much darker (below 0) or lighter a thin mark is there, -1 to 1.</returns>
        internal static float[] Thin(byte[] detail, int size)
        {
            int reach = Mathf.Max(1, Widest * size / 2048 / 2 + 1);
            byte[] opened = Spread(Spread(detail, size, reach, false), size, reach, true);
            byte[] closed = Spread(Spread(detail, size, reach, true), size, reach, false);
            var thin = new float[detail.Length];
            for (int i = 0; i < detail.Length; i++)
            {
                int dark = detail[i] - closed[i], light = detail[i] - opened[i];
                thin[i] = (dark + 0.5f * light) / Neutral;
            }
            return thin;
        }

        /// <summary>The lightest (or darkest) pixel within reach, first along rows and then along columns.</summary>
        private static byte[] Spread(byte[] from, int size, int reach, bool lightest)
        {
            var rows = new byte[from.Length];
            var both = new byte[from.Length];
            // No more threads than the mod uses itself, since the game goes on meanwhile.
            var threads = new ParallelOptions { MaxDegreeOfParallelism = 3 };
            Parallel.For(0, size, threads, y =>
            {
                for (int x = 0; x < size; x++) rows[y * size + x] = Extreme(from, y * size, 1, x, size, reach, lightest);
            });
            Parallel.For(0, size, threads, y =>
            {
                for (int x = 0; x < size; x++) both[y * size + x] = Extreme(rows, x, size, y, size, reach, lightest);
            });
            return both;
        }

        private static byte Extreme(byte[] from, int start, int step, int at, int size, int reach, bool lightest)
        {
            byte best = from[start + at * step];
            int last = Math.Min(size - 1, at + reach);
            for (int i = Math.Max(0, at - reach); i <= last; i++)
            {
                byte value = from[start + i * step];
                if (lightest ? value > best : value < best) best = value;
            }
            return best;
        }
    }
}
