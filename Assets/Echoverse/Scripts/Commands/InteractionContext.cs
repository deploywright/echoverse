using System;
using System.Collections.Generic;
using Echoverse.Core;

namespace Echoverse.Commands
{
    [Serializable]
    public sealed class ActiveEventRecord
    {
        public string EventKey;         // e.g., "rain", "wind", "clouds", "obstruction"
        public string EventId;          // e.g., "EVT-001"
        public float CurrentValue;
        public bool IsActive;
        public float LastUpdatedSimTime;
    }

    [Serializable]
    public sealed class InteractionHistoryEntry
    {
        public float SimTime;
        public string InputText;
        public InteractionIntentType Intent;
        public CommandActionType Action;
        public string ReferencedEventId;
        public string ResultSummary;
    }

    /// <summary>
    /// Tracks active environmental events and recent interaction history so follow-up commands
    /// (e.g. "make it heavier", "stop it", "reduce the wind") modify the existing active event
    /// instead of spawning duplicate independent events.
    /// </summary>
    public sealed class InteractionContext
    {
        private readonly Dictionary<string, ActiveEventRecord> _activeEvents = new Dictionary<string, ActiveEventRecord>();
        private readonly List<InteractionHistoryEntry> _history = new List<InteractionHistoryEntry>();
        private int _eventCounter = 1;

        public string LastReferencedEventKey { get; private set; }
        public IReadOnlyList<InteractionHistoryEntry> History => _history;

        public ActiveEventRecord GetEvent(string key)
        {
            return _activeEvents.TryGetValue(key, out var rec) ? rec : null;
        }

        public ActiveEventRecord UpsertEvent(string key, float value, bool active, float simTime)
        {
            if (!_activeEvents.TryGetValue(key, out var rec))
            {
                rec = new ActiveEventRecord
                {
                    EventKey = key,
                    EventId = $"EVT-{_eventCounter++:000}"
                };
                _activeEvents[key] = rec;
            }

            rec.CurrentValue = value;
            rec.IsActive = active;
            rec.LastUpdatedSimTime = simTime;
            LastReferencedEventKey = key;
            return rec;
        }

        public void RecordHistory(float simTime, string input, InteractionIntentType intent, CommandActionType action, string refEventId, string resultSummary)
        {
            _history.Add(new InteractionHistoryEntry
            {
                SimTime = simTime,
                InputText = input,
                Intent = intent,
                Action = action,
                ReferencedEventId = refEventId,
                ResultSummary = resultSummary
            });

            if (_history.Count > 50)
            {
                _history.RemoveAt(0);
            }
        }

        public void Reset()
        {
            _activeEvents.Clear();
            _history.Clear();
            LastReferencedEventKey = null;
            _eventCounter = 1;
        }
    }
}
