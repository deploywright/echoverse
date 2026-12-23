using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.World
{
    // One reader and one serialized writer per service. Never call Unity from the I/O threads.
    internal sealed class ValleySocket : IDisposable
    {
        readonly CancellationTokenSource lifetime = new();
        readonly ConcurrentQueue<string> inbox = new();
        readonly SemaphoreSlim writer = new(1);
        readonly Uri endpoint;
        volatile ClientWebSocket socket;
        public bool Connected => socket?.State == WebSocketState.Open;
        public bool Read(out string text) => inbox.TryDequeue(out text);

        public ValleySocket(int port)
        {
            endpoint = new Uri($"ws://127.0.0.1:{port}/ws");
            _ = Task.Run(Connect);
        }

        async Task Connect()
        {
            var token = lifetime.Token;
            byte[] block = new byte[8192];
            int retry = 1;
            while (!token.IsCancellationRequested)
            {
                using var ws = new ClientWebSocket();
                try
                {
                    ws.Options.Proxy = null;
                    await ws.ConnectAsync(endpoint, token).ConfigureAwait(false);
                    socket = ws;
                    retry = 1;
                    using var message = new MemoryStream();
                    while (ws.State == WebSocketState.Open)
                    {
                        var part = await ws.ReceiveAsync(new ArraySegment<byte>(block), token).ConfigureAwait(false);
                        if (part.MessageType != WebSocketMessageType.Text || message.Length + part.Count > 131072) break;
                        message.Write(block, 0, part.Count);
                        if (!part.EndOfMessage) continue;
                        if (inbox.Count >= 128) inbox.TryDequeue(out _);
                        inbox.Enqueue(Encoding.UTF8.GetString(message.GetBuffer(),0,(int)message.Length));
                        message.SetLength(0);
                    }
                }
                catch (Exception) when (!token.IsCancellationRequested) { /* service may start after the game */ }
                catch (Exception) { return; }
                finally { socket = null; ws.Abort(); }
                try { await Task.Delay(retry * 1000, token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
                retry = Math.Min(10, retry * 2);
            }
        }

        public bool Post(object payload)
        {
            var ws = socket;
            if (ws?.State != WebSocketState.Open) return false;
            _ = Write(ws, Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload)));
            return true;
        }

        async Task Write(ClientWebSocket ws, byte[] bytes)
        {
            await writer.WaitAsync().ConfigureAwait(false);
            try
            {
                if (socket == ws && ws.State == WebSocketState.Open)
                    await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, lifetime.Token).ConfigureAwait(false);
            }
            catch (Exception) { ws.Abort(); }
            finally { writer.Release(); }
        }

        public void Dispose()
        {
            lifetime.Cancel();
            socket?.Abort();
        }
    }

    public sealed partial class ValleyAI : MonoBehaviour
    {
        static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
        {
            "weather.set_preset","weather.set_rain","weather.set_snow","weather.set_hail",
            "weather.set_wind","weather.set_fog","weather.trigger_lightning","time.set_hour",
            "time.set_preset","season.set","temperature.set_offset","hydrology.set_water_gate",
            "hydrology.set_drainage_obstructed","fire.set_state","fire.refuel","physics.trigger_rockfall",
            "vegetation.topple_tree","vegetation.snap_branch","structures.set_doors",
            "wildlife.trigger_behavior","events.trigger","music.control","music.set_track","horse.recall"
        };
        ValleySocket audio, villagers;
        VillageMarket market;
        string previous;
        int mood;
        float _scheduledClearAtHour = -1f;
        bool _pendingClearTrigger;
        public bool AudioOnline => audio?.Connected == true;
        public bool ResidentsOnline => villagers?.Connected == true;
        public bool Listening { get; private set; }
        public float Level { get; private set; }
        public string LastSound { get; private set; }
        public float LastSoundTime { get; private set; }
        public string LastTranscript { get; private set; }
        public string LastAudioTrack { get; private set; }
        public float LastAudioLatencyMs { get; private set; }
        public string LastActionSummary { get; private set; }
        public int Applied { get; private set; }
        public int Lines { get; private set; }
        public int Fallbacks { get; private set; }
        public int Plans { get; private set; }
        public int Directed { get; private set; }
        public JObject LastLine { get; private set; }
        public event Action<JObject> OnLine, OnOutcome, OnSound, OnLevel;
        public event Action<WorldActionRequest,WorldActionResult> OnAction;

#if UNITY_EDITOR
        static bool runningFixture;
        public static bool IsTestRun
        {
            get => runningFixture || UnityEditor.SessionState.GetBool("Echoverse.QA.Offline", false);
            set => runningFixture = value;
        }
#endif
        void OnEnable()
        {
#if UNITY_EDITOR
            if(IsTestRun) { enabled=false; return; }
#endif
            market = GetComponent<VillageMarket>();
            audio = new ValleySocket(8765);
            int port=8766;
#if UNITY_EDITOR
            port=UnityEditor.SessionState.GetInt("Echoverse.QA.ResidentPort",port);
#endif
            villagers = new ValleySocket(port);
        }

        void OnDisable()
        {
            EndPlayerConversation();
            audio?.Dispose();
            villagers?.Dispose(); ResetTalk();
            Listening = false;
            Level = 0;
        }

        public bool Listen(bool enabled) => audio!=null && audio.Post(new { type="set_mode", mode=enabled?"mic_vad":"muted" });
        public bool Preset(string id, bool playback=false) => audio!=null && audio.Post(new { type="play_preset", clip_id=id, play_audio=playback });
        public bool Analyze(string path) => audio!=null && audio.Post(new { type="analyze_file", path, play_audio=false });

        static string State(WorldSimulationCore c) =>
            $"{c.ActiveWeatherPreset}/{c.Season}/{(c.TimeOfDayHours >= 6 && c.TimeOfDayHours < 21 ? "day" : "night")}";

        public bool Notify(string description, string source="world", string settlement=null)
        {
            var c = WorldEngineHub.Instance.Core;
            return villagers!=null && villagers.Post(new { type="world_event", payload=new {
                @event=description, settlement, weather=c.ActiveWeatherPreset.ToString(),
                hour=c.TimeOfDayHours, season=c.Season.ToString(), mood_score=mood,
                trigger_source=source, turns=2
            }});
        }

        void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (!hub || hub.Core == null) return;
            if (!AudioOnline) Listening = false;
            if (Keyboard.current?.f7Key.wasPressedThisFrame == true) Listen(!Listening);
            Level = Mathf.MoveTowards(Level,0,Time.unscaledDeltaTime*2);
            Drain(audio, true, hub);
            Drain(villagers, false, hub);
            // Timed English command support (e.g. "Let it drizzle until sunset, then clear up")
            if (_pendingClearTrigger && _scheduledClearAtHour >= 0f)
            {
                float h = hub.Core.TimeOfDayHours;
                if (h >= _scheduledClearAtHour && h < _scheduledClearAtHour + 2.5f)
                {
                    _pendingClearTrigger = false;
                    _scheduledClearAtHour = -1f;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_rain", Value = 0f });
                    LastActionSummary = "Scheduled clear-up executed at sunset";
                }
            }
            string current = State(hub.Core);
            if (previous != null && previous != current) Notify("Valley changed to " + current);
            previous = current; SocialTick(hub.Core); UpdateVoiceRouting(hub.Core);
        }

        void Drain(ValleySocket channel, bool sound, WorldEngineHub hub)
        {
            for (int i=0; i<32 && channel.Read(out string packet); i++)
            {
                try
                {
                    var msg = JObject.Parse(packet);
                    if (sound) Sound(msg,hub);
                    else ReceiveTalk(msg);
                }
                catch (Exception e) { Debug.LogWarning("Valley AI message: " + e.Message); }
            }
        }

        void Sound(JObject msg, WorldEngineHub hub)
        {
            switch ((string)msg["type"])
            {
                case "service_status":
                    Listening = (string)msg["mode"] == "mic_vad";
                    return;
                case "audio_level":
                    Level = Mathf.Clamp01(msg.Value<float>("rms"));
                    OnLevel?.Invoke(msg);
                    return;
                case "sound_event": break;
                default: return;
            }
            LastSound = (string)msg["label"];
            LastSoundTime = Time.unscaledTime;
            LastTranscript = (string)msg["transcript"];
            LastAudioTrack = (string)msg["track"];
            LastAudioLatencyMs = msg.Value<float>("latency_ms");
            mood = msg.Value<int>("mood_score");
            OnSound?.Invoke(msg);
            if ((string)msg["route"] == "npc")
            {
                HandleNpcRoutedSpeech(msg, hub.Core);
                return;
            }
            if (!msg.Value<bool>("applied") || msg["actions"] is not JArray actions) return;
            var executed = new List<string>();
            foreach (var item in actions)
            {
                var request = item.ToObject<WorldActionRequest>();
                if (request == null || !Allowed.Contains(request.CapabilityId) ||
                    !float.IsFinite(request.Value) || !float.IsFinite(request.SecondaryValue)) continue;
                var result = hub.ExecuteAction(request);
                OnAction?.Invoke(request,result);
                if (!result.Success) { Debug.LogWarning(request.CapabilityId+" rejected: "+result.Message); continue; }
                Applied++;
                executed.Add(request.CapabilityId+" "+request.Option);
            }
            if (executed.Count == 0) return;
            LastActionSummary = string.Join(", ", executed);
            // Schedule automatic follow-up clearing if utterance contained "until sunset" + "clear"
            if (!string.IsNullOrEmpty(LastTranscript))
            {
                string low = LastTranscript.ToLowerInvariant();
                if (low.Contains("until sunset") && low.Contains("clear"))
                {
                    _scheduledClearAtHour = 18.5f;
                    _pendingClearTrigger = true;
                    LastActionSummary += " (auto-clear @ 18:30)";
                }
            }
            previous = State(hub.Core);
            Notify(LastSound+": "+string.Join(", ",executed), (string)msg["track"]=="speech"?"voice_command":"nonverbal");
        }

        void ResidentMessage(JObject msg)
        {
            switch ((string)msg["type"])
            {
                case "npc_line":
                    LastLine = msg;
                    Lines++;
                    if (msg.Value<bool>("used_fallback")) Fallbacks++;
                    Apply(msg["directive"]);
                    OnLine?.Invoke(msg);
                    break;
                case "conversation_outcome":
                    Plans++;
                    if (msg["directives"] is JArray list) foreach (var d in list) Apply(d);
                    OnOutcome?.Invoke(msg);
                    break;
                case "player_reply":
                    HandlePlayerReply(msg);
                    break;
            }
        }

        void Apply(JToken token)
        {
            if (market && token is JObject obj && market.Direct(obj.ToObject<ValleyOrder>())) Directed++;
        }
    }

    public sealed class ValleyOrder
    {
        public string npc_id, action, target_location, speed_mode, gesture, follow_npc_id, look_at_npc_id;
        public float duration_sec, urgency;
    }
}
