using System;
using UnityEngine;

namespace Echoverse.Audio
{
    /// <summary>
    /// Captures live microphone audio via UnityEngine.Microphone and exposes real RMS input level.
    /// </summary>
    public sealed class MicrophoneCaptureService : MonoBehaviour
    {
        private const int SampleRate = 16000;
        private const int MaxRecordSeconds = 20;

        private AudioClip _recordingClip;
        private string _activeDevice;
        private float[] _levelWindow = new float[256];
        private float _recordingStartTime;

        public bool IsRecording { get; private set; }
        public float CurrentInputLevel { get; private set; }
        public float RecordingDuration => IsRecording ? Mathf.Max(0f, Time.realtimeSinceStartup - _recordingStartTime) : (_lastClip != null ? _lastClip.length : 0f);
        public string SelectedDevice { get; private set; }
        public AudioClip LastRecordedClip => _lastClip;

        private AudioClip _lastClip;

        public event Action OnDevicesRefreshed;
        public event Action<bool> OnRecordingStateChanged;

        private void Awake()
        {
            RefreshDevices();
        }

        private void OnDisable()
        {
            if (IsRecording)
            {
                StopRecording();
            }
        }

        public string[] GetAvailableDevices()
        {
            return Microphone.devices ?? Array.Empty<string>();
        }

        public void RefreshDevices()
        {
            var devices = GetAvailableDevices();
            if (devices.Length == 0)
            {
                SelectedDevice = string.Empty;
            }
            else if (string.IsNullOrEmpty(SelectedDevice) || Array.IndexOf(devices, SelectedDevice) < 0)
            {
                SelectedDevice = devices[0];
            }

            OnDevicesRefreshed?.Invoke();
        }

        public void SelectDevice(string deviceName)
        {
            if (IsRecording) return;
            SelectedDevice = deviceName;
        }

        public bool StartRecording()
        {
            var devices = GetAvailableDevices();
            if (devices.Length == 0)
            {
                return false;
            }

            if (string.IsNullOrEmpty(SelectedDevice) || Array.IndexOf(devices, SelectedDevice) < 0)
            {
                SelectedDevice = devices[0];
            }

            _activeDevice = SelectedDevice;
            _recordingClip = Microphone.Start(_activeDevice, false, MaxRecordSeconds, SampleRate);
            if (_recordingClip == null)
            {
                return false;
            }

            IsRecording = true;
            _recordingStartTime = Time.realtimeSinceStartup;
            CurrentInputLevel = 0f;
            OnRecordingStateChanged?.Invoke(true);
            return true;
        }

        public AudioClip StopRecording()
        {
            if (!IsRecording) return _lastClip;

            int recordedSamples = Microphone.GetPosition(_activeDevice);
            Microphone.End(_activeDevice);
            IsRecording = false;
            CurrentInputLevel = 0f;

            if (_recordingClip != null && recordedSamples > 0)
            {
                int channels = _recordingClip.channels;
                float[] data = new float[recordedSamples * channels];
                _recordingClip.GetData(data, 0);

                var trimmed = AudioClip.Create("MicCapture", recordedSamples, channels, SampleRate, false);
                trimmed.SetData(data, 0);
                if (_lastClip != null) Destroy(_lastClip);
                _lastClip = trimmed;
            }

            if (_recordingClip != null)
            {
                Destroy(_recordingClip);
                _recordingClip = null;
            }

            OnRecordingStateChanged?.Invoke(false);
            return _lastClip;
        }

        private void Update()
        {
            if (!IsRecording || _recordingClip == null)
            {
                CurrentInputLevel = Mathf.MoveTowards(CurrentInputLevel, 0f, Time.unscaledDeltaTime * 4f);
                return;
            }

            int pos = Microphone.GetPosition(_activeDevice);
            int window = _levelWindow.Length;
            if (pos < window) return;

            _recordingClip.GetData(_levelWindow, pos - window);
            double sum = 0;
            for (int i = 0; i < window; i++)
            {
                sum += _levelWindow[i] * _levelWindow[i];
            }

            float rms = Mathf.Sqrt((float)(sum / window));
            CurrentInputLevel = Mathf.Clamp01(rms * 5.0f);
        }
    }
}
