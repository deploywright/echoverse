using UnityEngine;

namespace Echoverse.AI
{
    /// <summary>
    /// Honest Soundscape understanding boundary when no audio classification model is configured.
    /// Computes real signal energy metrics without fabricating weather classifications or altering world state.
    /// </summary>
    public sealed class UnconfiguredSoundProvider : ISoundUnderstandingProvider
    {
        public string ProviderName => "Soundscape Model (Not Configured)";
        public bool IsConfigured => false;
        public string IntegrationStatusMessage => "Sound classification model is not configured (Inference Engine has no loaded audio model). Audio plays naturally and signal energy is measured without faking weather events.";

        public SoundUnderstandingResult AnalyzeClip(AudioClip clip, float playbackTimeSeconds)
        {
            if (clip == null || clip.samples <= 0)
            {
                return new SoundUnderstandingResult
                {
                    Status = SoundClassificationStatus.UncertainOrUnknown,
                    DetectedLabel = "No Audio",
                    Confidence = 0f,
                    ShouldAffectEnvironment = false,
                    Explanation = "No audio clip loaded."
                };
            }

            ComputeWindowMetrics(clip, playbackTimeSeconds, out float rms, out float peak);

            return new SoundUnderstandingResult
            {
                Status = SoundClassificationStatus.ProviderNotConfigured,
                DetectedLabel = "Unclassified (Provider Not Connected)",
                Confidence = 0f,
                RmsEnergy = rms,
                PeakAmplitude = peak,
                ShouldAffectEnvironment = false,
                Explanation = $"Audio analyzed (RMS {rms:F3}, Peak {peak:F3}), but no classification model is connected. Primary environment state remains unchanged."
            };
        }

        public static void ComputeWindowMetrics(AudioClip clip, float playbackTimeSeconds, out float rms, out float peak)
        {
            rms = 0f;
            peak = 0f;
            if (clip == null || clip.samples <= 0) return;

            int windowSamples = Mathf.Min(2048, clip.samples);
            int channels = Mathf.Max(1, clip.channels);
            int startSample = Mathf.Clamp(Mathf.FloorToInt(playbackTimeSeconds * clip.frequency), 0, Mathf.Max(0, clip.samples - windowSamples));

            float[] data = new float[windowSamples * channels];
            if (!clip.GetData(data, startSample)) return;

            double sumSq = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float abs = Mathf.Abs(data[i]);
                if (abs > peak) peak = abs;
                sumSq += data[i] * data[i];
            }

            rms = Mathf.Sqrt((float)(sumSq / data.Length));
        }
    }
}
