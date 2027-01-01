using UnityEngine;

namespace SmoothFrames
{
    /// <summary>Writes to the log when sound was lost, which is heard as crackling or stuttering, and how the game ran then.</summary>
    internal sealed class SoundWatch : MonoBehaviour
    {
        private const float Every = 30f;
        private const int MostLines = 60;
        private const float Slow = 40f; // frames a second below which the sounds are counted

        private const int MostStalls = 40;

        private readonly SoundGaps gaps = new SoundGaps();
        private readonly SoundStall stall = new SoundStall();
        private int stalls;
        private uint? pages;      // read from the disk when the sound's clock last moved
        private float longest;    // frame since then, in seconds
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

        private void Changed(bool device)
        {
            gaps.Reset();
            stall.Reset();
        }

        private void Start()
        {
            AudioConfiguration sound = AudioSettings.GetConfiguration();
            Plugin.Log.LogInfo($"Sound: buffers of {sound.dspBufferSize} samples at {sound.sampleRate} Hz, {sound.numRealVoices} voices. Lost sound is written here.");
        }

        private void Update()
        {
            if (!Application.isFocused || AudioListener.pause || LoadingSound.Quiet) // the sound stands still on purpose, or is off
            {
                gaps.Reset();
                stall.Reset();
                return;
            }
            frames++;
            Listen();
            LookForStall();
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

        /// <summary>Says at once when the sound stood still, how much was read from the disk meanwhile and which sounds had just begun.</summary>
        private void LookForStall()
        {
            if (stalls >= MostStalls) return;
            longest = Mathf.Max(longest, Time.unscaledDeltaTime);
            double before = stall.Since, now = Time.realtimeSinceStartupAsDouble;
            double lost = stall.Look(now, AudioSettings.dspTime);
            if (stall.Since != now) return; // the clock hasn't moved yet
            uint? read = DiskReads.Pages();
            if (lost > 0)
            {
                stalls++;
                string disk = read.HasValue && pages.HasValue ? $"{unchecked(read.Value - pages.Value) / 256f:F1} MB of memory came back from the disk" : "disk reads unknown";
                Plugin.Log.LogInfo($"Sound stood still for {lost * 1000:F0} ms, longest frame {longest * 1000:F0} ms, {disk}; just begun: {SoundVoices.Begun((float)(now - before) + 0.3f)}.");
            }
            pages = read;
            longest = 0;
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
