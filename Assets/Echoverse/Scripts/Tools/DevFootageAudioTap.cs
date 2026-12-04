using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.Tools
{
    /// <summary>
    /// Public MonoBehaviour attached to AudioListener only during active recording/buffering.
    /// Captures the live game stereo/mono PCM DSP mix via Unity's OnAudioFilterRead callback.
    /// Must live in its own .cs file so Unity guarantees native DSP callback registration.
    /// </summary>
    public sealed class DevFootageAudioTap : MonoBehaviour
    {
        private readonly object _lock = new object();
        private float[] _ringBuffer;
        private int _ringCapacity;
        private int _ringWritePos;
        private long _totalSamplesWritten;
        private int _channels = 2;
        private int _sampleRate = 48000;

        private bool _captureContinuous;
        private readonly List<float> _continuousSamples = new List<float>(131072);

        private bool _capturePostTail;
        private readonly List<float> _postTailSamples = new List<float>(65536);

        public float PeakSampleAbs { get; private set; }
        public long TotalFilterCalls { get; private set; }
        public int SampleRate => _sampleRate;
        public int Channels => _channels;

        public void Configure(float rollingSeconds, float maxTailSeconds)
        {
            _sampleRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            int cap = Mathf.CeilToInt((rollingSeconds + maxTailSeconds + 4f) * _sampleRate * _channels);
            lock (_lock)
            {
                if (_ringBuffer == null || _ringCapacity != cap)
                {
                    _ringBuffer = new float[cap];
                    _ringCapacity = cap;
                    _ringWritePos = 0;
                    _totalSamplesWritten = 0;
                }
            }
        }

        public void BeginContinuous()
        {
            lock (_lock)
            {
                _continuousSamples.Clear();
                _captureContinuous = true;
                PeakSampleAbs = 0f;
            }
        }

        public float[] EndContinuousAndTakeSamples(out int sampleRate, out int channels, out float peak)
        {
            lock (_lock)
            {
                _captureContinuous = false;
                sampleRate = _sampleRate;
                channels = _channels;
                peak = PeakSampleAbs;
                float[] copy = _continuousSamples.ToArray();
                _continuousSamples.Clear();
                return copy;
            }
        }

        public float[] SnapshotRollingSamplesAndBeginTail(float preSeconds, out int sampleRate, out int channels)
        {
            lock (_lock)
            {
                sampleRate = _sampleRate;
                channels = _channels;
                _postTailSamples.Clear();
                _capturePostTail = true;

                if (_ringBuffer == null || _ringCapacity == 0 || _totalSamplesWritten == 0)
                {
                    return Array.Empty<float>();
                }

                int desiredSamples = Mathf.Min(_ringCapacity, Mathf.RoundToInt(preSeconds * _sampleRate * _channels));
                int available = (int)Math.Min(_totalSamplesWritten, desiredSamples);
                float[] result = new float[available];
                int startPos = (_ringWritePos - available + _ringCapacity) % _ringCapacity;
                for (int i = 0; i < available; i++)
                {
                    result[i] = _ringBuffer[(startPos + i) % _ringCapacity];
                }
                return result;
            }
        }

        public float[] EndPostTailAndTakeSamples(out float peak)
        {
            lock (_lock)
            {
                _capturePostTail = false;
                peak = PeakSampleAbs;
                float[] copy = _postTailSamples.ToArray();
                _postTailSamples.Clear();
                return copy;
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (data == null || data.Length == 0) return;

            lock (_lock)
            {
                TotalFilterCalls++;
                if (channels > 0) _channels = channels;
                if (_ringBuffer == null || _ringCapacity == 0) return;

                float localPeak = PeakSampleAbs;
                for (int i = 0; i < data.Length; i++)
                {
                    float s = data[i];
                    float abs = s < 0f ? -s : s;
                    if (abs > localPeak) localPeak = abs;

                    _ringBuffer[_ringWritePos] = s;
                    _ringWritePos = (_ringWritePos + 1) % _ringCapacity;
                    _totalSamplesWritten++;

                    if (_captureContinuous) _continuousSamples.Add(s);
                    if (_capturePostTail) _postTailSamples.Add(s);
                }
                PeakSampleAbs = localPeak;
            }
        }
    }
}
