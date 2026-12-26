using System;

namespace F15Eagle
{
    /// <summary>Opens the model's nozzles, which it shows nearly closed, by moving their petals away from the engine's middle.</summary>
    internal static class Nozzle
    {
        /// <summary>How many openings are built. The nearest one is shown.</summary>
        internal const int Openings = 5;

        // Metres: the engine's middle beside the aircraft's, where the petals hang, how long they are, and the closed exit.
        private const float EngineX = 0.686f, Hinge = -5.88f, Length = 0.82f, ClosedExit = 0.34f;

        /// <summary>How much wider the exit gets from closed to full afterburner.</summary>
        private const float Travel = 0.42f;

        /// <param name="opening">0 for closed, 1 for full afterburner.</param>
        internal static float ExitRadius(float opening) => ClosedExit * (1f + Travel * opening);

        /// <param name="points">x, y, z of each corner.</param>
        internal static float[] Open(float[] points, float opening)
        {
            var moved = (float[])points.Clone();
            for (int i = 0; i < moved.Length; i += 3)
            {
                float along = Math.Min(1f, Math.Max(0f, (Hinge - moved[i + 2]) / Length)), wider = 1f + Travel * opening * along;
                float middle = moved[i] < 0f ? -EngineX : EngineX;
                moved[i] = middle + (moved[i] - middle) * wider;
                moved[i + 1] *= wider;
            }
            return moved;
        }
    }
}
