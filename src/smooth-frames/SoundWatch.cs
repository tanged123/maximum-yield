using UnityEngine;

namespace SmoothFrames
{
    /// <summary>Writes to the log when sound was lost, which is heard as crackling or stuttering, and how the game ran then.</summary>
    internal sealed class SoundWatch : MonoBehaviour
    {
        private const float Every = 30f;
        private const int MostLines = 60;
        private const float Slow = 40f; // frames a second below which the sounds are counted

        private readonly SoundGaps gaps = new SoundGaps();
        private double lost;
        private int times, lines, frames, counts;
        private readonly float[] heard = new float[256];
        private float since, loudest;
        private int tooLoud;

        private void OnEnable()
        {
            AudioSettings.OnAudioConfigurationChanged += Changed;
            Application.logMessageReceived += SoundVoices.Listen;
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= Changed;
            Application.logMessageReceived -= SoundVoices.Listen;
        }

        private void Changed(bool device) => gaps.Reset();

        private void Start()
        {
            AudioConfiguration sound = AudioSettings.GetConfiguration();
            Plugin.Log.LogInfo($"Sound: buffers of {sound.dspBufferSize} samples at {sound.sampleRate} Hz, {sound.numRealVoices} voices. Lost sound is written here.");
        }

        private void Update()
        {
            if (!Application.isFocused)
            {
                gaps.Reset();
                return;
            }
            frames++;
            Listen();
            double gap = gaps.Look(Time.realtimeSinceStartupAsDouble, AudioSettings.dspTime);
            if (gap > 0)
            {
                times++;
                lost += gap;
            }
            float now = Time.realtimeSinceStartup;
            if (now - since < Every) return;
            if (times > 0 && lines < MostLines)
            {
                lines++;
                Plugin.Log.LogInfo($"Sound lost: {lost * 1000:F0} ms in {times} of the last {(now - since) / SoundGaps.Window:F0} two-second stretches, at {frames / (now - since):F0} fps.");
            }
            float rate = frames / (now - since);
            if (rate < Slow && counts < MostLines)
            {
                counts++;
                Plugin.Log.LogInfo($"At {rate:F0} fps: {SoundVoices.Count()}. Loudest {loudest:F1} of 1, too loud in {tooLoud} of {frames} frames.");
            }
            since = now;
            lost = 0;
            times = frames = tooLoud = 0;
            loudest = 0;
        }

        /// <summary>What is mixed louder than 1 is cut off, which is heard as crackling. Many missiles with the same sound can add up to that.</summary>
        private void Listen()
        {
            float peak = 0;
            for (int side = 0; side < 2; side++)
            {
                AudioListener.GetOutputData(heard, side);
                foreach (float value in heard) peak = Mathf.Max(peak, Mathf.Abs(value));
            }
            if (peak > 1f) tooLoud++;
            loudest = Mathf.Max(loudest, peak);
        }
    }
}
