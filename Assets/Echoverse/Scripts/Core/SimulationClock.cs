using System;
using UnityEngine;

namespace Echoverse.Core
{
    [Serializable]
    public sealed class SimulationClock
    {
        public static readonly float[] PresetSpeeds = { 0.25f, 1f, 5f, 15f };

        public bool IsPaused { get; private set; }
        public float TimeScale { get; private set; } = 1f;
        public float RealTimeElapsed { get; private set; }
        public float SimulationTimeElapsed { get; private set; }
        public long StepCount { get; private set; }

        public float FixedSimStepSeconds { get; }

        private float _simAccumulator;

        public event Action OnClockChanged;

        public SimulationClock(float fixedSimStepSeconds = 0.05f)
        {
            FixedSimStepSeconds = Mathf.Clamp(fixedSimStepSeconds, 0.01f, 0.2f);
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            OnClockChanged?.Invoke();
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            OnClockChanged?.Invoke();
        }

        public void TogglePause()
        {
            if (IsPaused) Resume();
            else Pause();
        }

        public void SetTimeScale(float scale)
        {
            float clamped = Mathf.Clamp(scale, 0.25f, 15f);
            if (Mathf.Approximately(TimeScale, clamped)) return;
            TimeScale = clamped;
            OnClockChanged?.Invoke();
        }

        public void Reset()
        {
            RealTimeElapsed = 0f;
            SimulationTimeElapsed = 0f;
            StepCount = 0;
            _simAccumulator = 0f;
            IsPaused = false;
            OnClockChanged?.Invoke();
        }

        /// <summary>
        /// Advances real time at 1x (while unpaused) and produces fixed simulation substeps
        /// scaled by TimeScale. Audio playback remains independent at 1x real time.
        /// </summary>
        public int AccumulateFixedSteps(float realDeltaTime)
        {
            if (IsPaused || realDeltaTime <= 0f)
            {
                return 0;
            }

            float clampedRealDt = Mathf.Min(realDeltaTime, 0.25f);
            RealTimeElapsed += clampedRealDt;
            _simAccumulator += clampedRealDt * TimeScale;

            int steps = 0;
            const int maxStepsPerFrame = 64;
            while (_simAccumulator >= FixedSimStepSeconds && steps < maxStepsPerFrame)
            {
                _simAccumulator -= FixedSimStepSeconds;
                SimulationTimeElapsed += FixedSimStepSeconds;
                StepCount++;
                steps++;
            }

            return steps;
        }

        public static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int hours = total / 3600;
            int mins = (total % 3600) / 60;
            int secs = total % 60;
            return hours > 0 ? $"{hours:00}:{mins:00}:{secs:00}" : $"{mins:00}:{secs:00}";
        }
    }
}
