using UnityEngine;

namespace SmoothFrames
{
    /// <summary>Writes to the log when sound was lost, which is heard as crackling or stuttering, and how the game ran then.</summary>
    internal sealed class SoundWatch : MonoBehaviour
    {
        private const float Every = 30f;
        private const int MostLines = 60;

        private readonly SoundGaps gaps = new SoundGaps();
        private double lost;
        private int times, lines, frames;
        private float since;

        private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += Changed;
        private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Changed;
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
            since = now;
            lost = 0;
            times = frames = 0;
        }
    }
}
