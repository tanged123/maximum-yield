namespace SmoothFrames
{
    /// <summary>
    /// Notices a single standstill of the sound while the game itself kept drawing: the sound's clock stood still, or moved on by
    /// less than the time that passed. SoundGaps adds up what was lost; this says when, so the cause can be looked for at once.
    /// </summary>
    internal sealed class SoundStall
    {
        public const double Least = 0.1; // seconds, about five buffers

        private double real, sound;
        private bool started;

        /// <summary>When the sound's clock last moved, in the game's own seconds.</summary>
        public double Since => real;

        /// <summary>Forgets the past: after the game was in the background or the sound device changed.</summary>
        public void Reset() => started = false;

        /// <summary>Call it in every frame with both clocks, in seconds. Returns how long the sound stood still when it has just gone on, or 0.</summary>
        public double Look(double nowReal, double nowSound)
        {
            if (started && nowSound == sound) return 0;
            double lost = started ? nowReal - real - (nowSound - sound) : 0;
            started = true;
            real = nowReal;
            sound = nowSound;
            return lost >= Least ? lost : 0;
        }
    }
}
