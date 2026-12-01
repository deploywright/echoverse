using UnityEngine;

namespace Echoverse.AI
{
    public enum SoundClassificationStatus
    {
        ProviderNotConfigured,
        Recognized,
        UncertainOrUnknown
    }

    public sealed class SoundUnderstandingResult
    {
        public SoundClassificationStatus Status;
        public string DetectedLabel;
        public float Confidence;
        public float RmsEnergy;
        public float PeakAmplitude;
        public string Explanation;
        public bool ShouldAffectEnvironment;
    }

    public interface ISoundUnderstandingProvider
    {
        string ProviderName { get; }
        bool IsConfigured { get; }
        string IntegrationStatusMessage { get; }

        SoundUnderstandingResult AnalyzeClip(AudioClip clip, float playbackTimeSeconds);
    }
}
