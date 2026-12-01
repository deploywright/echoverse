using UnityEngine;

namespace Echoverse.AI
{
    public enum SpeechRecognitionStatus
    {
        NotConfigured,
        Ready,
        Failed
    }

    public sealed class SpeechRecognitionResult
    {
        public SpeechRecognitionStatus Status;
        public string LanguageCode;
        public string RecognizedText;
        public string StatusMessage;
        public float Confidence;
    }

    public interface ISpeechToTextProvider
    {
        string ProviderName { get; }
        bool IsConfigured { get; }
        string SupportedLanguagesSummary { get; }
        string StatusMessage { get; }

        SpeechRecognitionResult Transcribe(AudioClip clip, string preferredLanguage = "en-US");
    }
}
