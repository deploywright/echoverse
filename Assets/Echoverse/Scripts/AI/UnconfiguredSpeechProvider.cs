using UnityEngine;

namespace Echoverse.AI
{
    /// <summary>
    /// Honest Speech-to-Text boundary when no STT backend/model is configured.
    /// Captures microphone audio without ever fabricating transcriptions.
    /// </summary>
    public sealed class UnconfiguredSpeechProvider : ISpeechToTextProvider
    {
        public string ProviderName => "Speech-to-Text (Not Connected)";
        public bool IsConfigured => false;
        public string SupportedLanguagesSummary => "fa-IR (Persian), en-US (English) — ready for STT provider binding";
        public string StatusMessage => "Speech-to-Text provider is not configured. Microphone audio was captured, but no transcript was fabricated. Use the text command input below to test the command pipeline.";

        public SpeechRecognitionResult Transcribe(AudioClip clip, string preferredLanguage = "en-US")
        {
            float duration = clip != null ? clip.length : 0f;
            return new SpeechRecognitionResult
            {
                Status = SpeechRecognitionStatus.NotConfigured,
                LanguageCode = preferredLanguage,
                RecognizedText = string.Empty,
                Confidence = 0f,
                StatusMessage = $"Speech recognition not connected (captured {duration:F1}s audio buffer; no fake transcription generated)."
            };
        }
    }
}
