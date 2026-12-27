using UnityEngine;

namespace AceTiers.Paint
{
    /// <summary>Repeatable random patterns: the same seed gives every player the same paint.</summary>
    internal static class Noise
    {
        internal static float Hash(int x, int y, int seed)
        {
            uint h = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 144665));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
        }

        /// <summary>Smooth hills between 0 and 1, about one per unit.</summary>
        internal static float Hills(float x, float y, int seed)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float u = Ease(x - i), v = Ease(y - j);
            return Mathf.Lerp(Mathf.Lerp(Hash(i, j, seed), Hash(i + 1, j, seed), u), Mathf.Lerp(Hash(i, j + 1, seed), Hash(i + 1, j + 1, seed), u), v);
        }

        /// <summary>Hills with smaller hills on them.</summary>
        internal static float Rough(float x, float y, int seed) =>
            Hills(x, y, seed) * 0.6f + Hills(x * 2.3f, y * 2.3f, seed + 1) * 0.28f + Hills(x * 5.1f, y * 5.1f, seed + 2) * 0.12f;

        private static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
