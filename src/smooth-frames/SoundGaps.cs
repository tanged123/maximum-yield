namespace SmoothFrames
{
    /// <summary>
    /// Finds out when the sound falls behind. The sound's own clock moves on by one buffer at a time, whenever a buffer has been
    /// mixed. If the mixing is too slow for the sound card, buffers are missing and that clock stays behind the real one for good.
    /// </summary>
    internal sealed class SoundGaps
    {
        public const double Window = 2;
        private const int LeastFrames = 20; // with fewer looks at the clock its steps can't be told from a gap
        private const double Least = 0.015, Stopped = 0.5; // seconds behind that count, and the share of a window that means "switched off"

        private double from, behind, before;
        private int frames;
        private bool compare;

        /// <summary>Forgets the past: after the game was in the background or the sound device changed.</summary>
        public void Reset()
        {
            frames = 0;
            compare = false;
        }

        /// <summary>Call it in every frame with both clocks, in seconds. Returns the seconds of sound lost since the window before, or 0.</summary>
        public double Look(double real, double sound)
        {
            double now = real - sound;
            if (frames == 0)
            {
                from = real;
                behind = now;
            }
            frames++;
            if (now < behind) behind = now; // the moment just after a buffer
            if (real - from < Window) return 0;

            bool enough = frames >= LeastFrames;
            double lost = enough && compare ? behind - before : 0;
            before = behind;
            compare = enough;
            frames = 0;
            return lost >= Least && lost < Stopped * Window ? lost : 0;
        }
    }
}
