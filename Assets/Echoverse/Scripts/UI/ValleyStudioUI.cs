using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.World;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace Echoverse.UI
{
    /// <summary>
    /// Phase 6 Unified Studio UI Suite:
    ///   [I]   NPC Inspector Panel (traits, 11 needs, inventory, relations, memories, LLM rationale)
    ///   [U]   Audio AI Panel (connection, mic, sensitivity, English text test, voice routing, presets, latency)
    ///   [F11] AI Management Dashboard + Economy Chain + Multi-slot Save/Load
    ///   [O]   Persistent Settings & Accessibility (Graphics, Audio, Camera, Bubble/UI, Restore Defaults)
    /// Never conflicts with [F8]/[F9]/[F10] (DevFootageRecorder), [H] (horse whistle), or [E] (interact).
    /// </summary>
    public sealed class ValleyStudioUI : MonoBehaviour
    {
        public static ValleyStudioUI Instance { get; private set; }
        public enum OpenPanel { None, Inspector, AudioAI, Dashboard, Settings }
        public OpenPanel ActivePanel { get; private set; } = OpenPanel.None;
        public bool IsAnyPanelOpen => ActivePanel != OpenPanel.None;

        VillageMarket _market;
        ValleyAI _ai;
        Vector2 _scrollList, _scrollDetail, _scrollDash;
        string _selectedNpcId = "bell_vendor_1";
        JObject _inspectorData;
        JObject _npcMetrics;
        JObject _audioMetrics;
        float _pollTimer;
        string _textCommand = "Make it rain until sunset";
        string _lastTextReply = "";
        float _sensitivity = 0.65f;
        float _masterVol = 1f;
        float _fov = 60f;
        bool _bubbleExtras = true;
        bool _hideAllUI;
        string _slotName = "slot_1";
        bool _prevCursorLocked;
        bool _hasSavedCursor;
        GUIStyle _titleStyle, _subStyle, _bodyStyle, _btnStyle, _btnActiveStyle, _cardStyle;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            LoadPrefs();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            _market = FindFirstObjectByType<VillageMarket>();
            _ai = FindFirstObjectByType<ValleyAI>();
            ApplySettings();
            StartCoroutine(RefreshAllData());
        }

        void LoadPrefs()
        {
            _sensitivity = PlayerPrefs.GetFloat("EV_AudioSens", 0.65f);
            _masterVol = PlayerPrefs.GetFloat("EV_MasterVol", 1f);
            _fov = PlayerPrefs.GetFloat("EV_CameraFov", 60f);
            _bubbleExtras = PlayerPrefs.GetInt("EV_BubbleExtras", 1) == 1;
        }

        void SavePrefs()
        {
            PlayerPrefs.SetFloat("EV_AudioSens", _sensitivity);
            PlayerPrefs.SetFloat("EV_MasterVol", _masterVol);
            PlayerPrefs.SetFloat("EV_CameraFov", _fov);
            PlayerPrefs.SetInt("EV_BubbleExtras", _bubbleExtras ? 1 : 0);
            PlayerPrefs.Save();
            ApplySettings();
        }

        void RestoreDefaults()
        {
            _sensitivity = 0.65f;
            _masterVol = 1f;
            _fov = 60f;
            _bubbleExtras = true;
            _hideAllUI = false;
            QualitySettings.SetQualityLevel(Mathf.Min(2, QualitySettings.names.Length - 1));
            SavePrefs();
        }

        void ApplySettings()
        {
            AudioListener.volume = _masterVol;
            if (Camera.main) Camera.main.fieldOfView = _fov;
            if (_ai) { _ai.ShowBubbleExtras = _bubbleExtras; _ai.HideAllWorldUI = _hideAllUI; }
        }

        void TogglePanel(OpenPanel panel)
        {
            var next = ActivePanel == panel ? OpenPanel.None : panel;
            SetPanel(next);
        }

        public void SetPanel(OpenPanel panel)
        {
            bool wasOpen = ActivePanel != OpenPanel.None;
            ActivePanel = panel;
            bool nowOpen = ActivePanel != OpenPanel.None;
            if (nowOpen && !wasOpen)
            {
                _prevCursorLocked = Cursor.lockState == CursorLockMode.Locked;
                _hasSavedCursor = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                StartCoroutine(RefreshAllData());
            }
            else if (!nowOpen && wasOpen && _hasSavedCursor)
            {
                Cursor.lockState = _prevCursorLocked ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !_prevCursorLocked;
                _hasSavedCursor = false;
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.iKey.wasPressedThisFrame) TogglePanel(OpenPanel.Inspector);
                else if (kb.uKey.wasPressedThisFrame) TogglePanel(OpenPanel.AudioAI);
                else if (kb.f11Key.wasPressedThisFrame) TogglePanel(OpenPanel.Dashboard);
                else if (kb.oKey.wasPressedThisFrame) TogglePanel(OpenPanel.Settings);
                else if (kb.escapeKey.wasPressedThisFrame && ActivePanel != OpenPanel.None) SetPanel(OpenPanel.None);
            }
            if (ActivePanel != OpenPanel.None)
            {
                _pollTimer += Time.unscaledDeltaTime;
                if (_pollTimer >= 2.0f) { _pollTimer = 0f; StartCoroutine(RefreshAllData()); }
            }
        }

        IEnumerator RefreshAllData()
        {
            if (!_market) _market = FindFirstObjectByType<VillageMarket>();
            if (!_ai) _ai = FindFirstObjectByType<ValleyAI>();
            if (ActivePanel == OpenPanel.Inspector && !string.IsNullOrEmpty(_selectedNpcId))
                yield return FetchJson($"http://127.0.0.1:8766/npcs/{_selectedNpcId}/inspector", j => _inspectorData = j);
            if (ActivePanel == OpenPanel.Dashboard)
                yield return FetchJson("http://127.0.0.1:8766/metrics", j => _npcMetrics = j);
            if (ActivePanel == OpenPanel.AudioAI || ActivePanel == OpenPanel.Dashboard)
                yield return FetchJson("http://127.0.0.1:8765/metrics", j => _audioMetrics = j);
        }

        IEnumerator FetchJson(string url, Action<JObject> onDone)
        {
            using var req = UnityWebRequest.Get(url);
            req.timeout = 2;
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                try { onDone?.Invoke(JObject.Parse(req.downloadHandler.text)); } catch { }
            }
        }

        IEnumerator PostJson(string url, string json, Action<string> onDone = null)
        {
            using var req = new UnityWebRequest(url, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 4;
            yield return req.SendWebRequest();
            onDone?.Invoke(req.result == UnityWebRequest.Result.Success ? req.downloadHandler.text : ("ERR: " + req.error));
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.98f, .86f, .55f) } };
            _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.72f, .86f, .92f) } };
            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(.94f, .95f, .92f) } };
            _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, padding = new RectOffset(8, 8, 5, 5) };
            _btnActiveStyle = new GUIStyle(_btnStyle) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, .88f, .50f) } };
            _cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
        }

        void OnGUI()
        {
            if (_hideAllUI && ActivePanel == OpenPanel.None) return;
            EnsureStyles();

            // Minimal always-visible hotkey hint pill in empty bottom-right corner (zero overlap at any resolution)
            if (ActivePanel == OpenPanel.None)
            {
                float pw = 408f, ph = 24f;
                float px = Screen.width - pw - 14f;
                float py = Screen.height - ph - 12f;
                GUI.color = new Color(.045f, .07f, .09f, .76f);
                GUI.DrawTexture(new Rect(px, py, pw, ph), Texture2D.whiteTexture);
                GUI.color = new Color(.95f, .81f, .46f, .85f);
                GUI.DrawTexture(new Rect(px, py, 3f, ph), Texture2D.whiteTexture);
                GUI.color = new Color(.98f, .92f, .76f, .95f);
                GUI.Label(new Rect(px + 10, py + 2, pw - 14, ph - 2), "[I] Inspector  [U] Audio AI  [F11] Dashboard  [F12] Director  [O] Settings");
                GUI.color = Color.white;
                return;
            }

            float w = Mathf.Min(940f, Screen.width - 40f);
            float h = ActivePanel == OpenPanel.AudioAI ? 360f : (ActivePanel == OpenPanel.Settings ? 340f : Mathf.Min(640f, Screen.height - 80f));
            var box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.color = new Color(.045f, .07f, .09f, .95f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = new Color(.95f, .81f, .46f, .85f);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 3f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(box.x + 14, box.y + 12, box.width - 28, box.height - 24));
            GUILayout.BeginHorizontal();
            GUILayout.Label("ECHOVERSE STUDIO", _titleStyle, GUILayout.Width(210));
            if (GUILayout.Button("NPC Inspector [I]", ActivePanel == OpenPanel.Inspector ? _btnActiveStyle : _btnStyle)) SetPanel(OpenPanel.Inspector);
            if (GUILayout.Button("Audio AI [U]", ActivePanel == OpenPanel.AudioAI ? _btnActiveStyle : _btnStyle)) SetPanel(OpenPanel.AudioAI);
            if (GUILayout.Button("Dashboard [F11]", ActivePanel == OpenPanel.Dashboard ? _btnActiveStyle : _btnStyle)) SetPanel(OpenPanel.Dashboard);
            if (GUILayout.Button("Settings [O]", ActivePanel == OpenPanel.Settings ? _btnActiveStyle : _btnStyle)) SetPanel(OpenPanel.Settings);
            if (GUILayout.Button("Close [Esc]", _btnStyle, GUILayout.Width(96))) SetPanel(OpenPanel.None);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            switch (ActivePanel)
            {
                case OpenPanel.Inspector: DrawInspector(); break;
                case OpenPanel.AudioAI: DrawAudioAI(); break;
                case OpenPanel.Dashboard: DrawDashboard(); break;
                case OpenPanel.Settings: DrawSettings(); break;
            }
            GUILayout.EndArea();
        }

        void DrawBar(string label, float value01, Color tint)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _bodyStyle, GUILayout.Width(95));
            var r = GUILayoutUtility.GetRect(140, 14, GUILayout.ExpandWidth(true));
            GUI.color = new Color(.15f, .19f, .22f, 1f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = tint;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value01), r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.Label($"{Mathf.RoundToInt(value01 * 100)}%", _bodyStyle, GUILayout.Width(38));
            GUILayout.EndHorizontal();
        }

        void DrawInspector()
        {
            if (!_market) { GUILayout.Label("VillageMarket not active in this scene.", _bodyStyle); return; }
            var list = _market.GetResidentSummaries();
            GUILayout.BeginHorizontal();
            _scrollList = GUILayout.BeginScrollView(_scrollList, GUILayout.Width(250));
            foreach (var r in list)
            {
                bool sel = r.npcId == _selectedNpcId;
                if (GUILayout.Button($"{r.npcId}\n{r.settlement} | {r.activity}", sel ? _btnActiveStyle : _btnStyle, GUILayout.Height(42)))
                {
                    _selectedNpcId = r.npcId;
                    StartCoroutine(RefreshAllData());
                }
            }
            GUILayout.EndScrollView();

            var active = list.Find(x => x.npcId == _selectedNpcId) ?? (list.Count > 0 ? list[0] : null);
            _scrollDetail = GUILayout.BeginScrollView(_scrollDetail, _cardStyle);
            if (active != null)
            {
                var prof = _inspectorData?["profile"];
                var st = _inspectorData?["state"];
                GUILayout.Label($"{(string)prof?["name"] ?? active.npcId} — {(string)prof?["trade"] ?? active.trade} ({active.settlement})", _titleStyle);
                GUILayout.Label($"Age: {(string)prof?["age"] ?? "?"} | Gender: {(string)prof?["gender"] ?? "?"} | Home: {(string)prof?["home_id"] ?? "?"} | Activity: {active.activity} | Emotion: {active.emotion}", _subStyle);
                GUILayout.Label($"Decision Rationale: {(!string.IsNullOrEmpty(active.reason) ? active.reason : "Autonomous routine")}", _bodyStyle);
                if (active.planSteps.Count > 0)
                    GUILayout.Label("Plan Steps: " + string.Join(" → ", active.planSteps), _bodyStyle);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Follow NPC", _btnStyle)) SmartDirector.Instance?.FollowNpc(active.npcId);
                if (GUILayout.Button("Snap Camera", _btnStyle)) SmartDirector.Instance?.FocusPoint(active.position);
                if (GUILayout.Button("Group Chat (3)", _btnStyle) && list.Count >= 3)
                    _ai?.StartGroupChat(new List<string> { list[0].npcId, list[1].npcId, list[2].npcId }, "Discuss village weather and bread prices.");
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                GUILayout.Label("HUMAN NEEDS", _subStyle);
                DrawBar("Hunger", active.hunger / 100f, new Color(.92f, .52f, .24f));
                DrawBar("Thirst", active.thirst / 100f, new Color(.28f, .68f, .92f));
                DrawBar("Fatigue", active.fatigue / 100f, new Color(.68f, .48f, .86f));
                DrawBar("Health", active.health / 100f, new Color(.34f, .86f, .46f));
                DrawBar("Warmth", active.warmth / 100f, new Color(.96f, .76f, .28f));
                DrawBar("Happiness", active.happiness / 100f, new Color(.28f, .90f, .72f));
                GUILayout.Label($"Inventory: Coins={active.coins}  Debt={active.debt}  Meals={active.meals}  Raw={active.raw}  Wheat={active.wheat}  Flour={active.flour}  Bread={active.bread}  Fish={active.fish}", _bodyStyle);

                if (st?["traits"] is JObject traits)
                {
                    GUILayout.Space(6);
                    GUILayout.Label("PERSONALITY TRAITS", _subStyle);
                    foreach (var kv in traits) DrawBar(kv.Key, (float)kv.Value, new Color(.52f, .78f, .96f));
                }
                if (_inspectorData?["friends"] is JArray fr && _inspectorData["enemies"] is JArray en)
                    GUILayout.Label($"Friends: {string.Join(", ", fr)} | Enemies: {string.Join(", ", en)}", _bodyStyle);
                if (st?["memories"] is JArray mems)
                {
                    GUILayout.Space(6);
                    GUILayout.Label($"RECENT MEMORIES ({mems.Count})", _subStyle);
                    int start = Mathf.Max(0, mems.Count - 8);
                    for (int i = mems.Count - 1; i >= start; i--)
                    {
                        var m = mems[i];
                        string src = (string)m["source_type"] ?? (string)m["source"] ?? "obs";
                        GUILayout.Label($"[{src}] {(string)m["text"]}", _bodyStyle);
                    }
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndHorizontal();
        }

        void DrawAudioAI()
        {
            GUILayout.Label("AUDIO AI & ECHO STATUS", _subStyle);
            bool online = _ai && _ai.AudioOnline;
            GUILayout.Label($"Service: {(online ? "ONLINE (127.0.0.1:8765)" : "OFFLINE")} | Mic: {(_ai && _ai.Listening ? "LISTENING" : "MUTED")} | Latency: {(_ai ? _ai.LastAudioLatencyMs : 0):F0} ms", _bodyStyle);
            DrawBar("Level", _ai ? Mathf.Clamp01(_ai.Level * 6f) : 0f, new Color(.14f, .86f, .96f));
            GUILayout.Label($"Last Sound: {_ai?.LastSound ?? "-"} | Transcript: {_ai?.LastTranscript ?? "-"} | Action: {_ai?.LastActionSummary ?? "-"}", _bodyStyle);
            string focusLabel = "-";
            if (_ai)
            {
                if (!string.IsNullOrEmpty(_ai.LockedNpcId))
                    focusLabel = $"{(_market ? _market.ResidentDisplayName(_ai.LockedNpcId) : _ai.LockedNpcId)} (LOCKED [T])";
                else if (!string.IsNullOrEmpty(_ai.ActivePlayerNpcId))
                    focusLabel = $"{(_market ? _market.ResidentDisplayName(_ai.ActivePlayerNpcId) : _ai.ActivePlayerNpcId)} (ACTIVE)";
                else if (!string.IsNullOrEmpty(_ai.FocusedNpcName))
                    focusLabel = $"{_ai.FocusedNpcName} ({_ai.FocusedNpcDistance:F1}m)";
                else
                    focusLabel = "Echo (World)";
            }
            GUILayout.Label($"Voice Route: {focusLabel} | Settlement: {_ai?.CurrentSettlement ?? "-"} | Approaching: {_ai?.ApproachingSettlement ?? "-"}", _bodyStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_ai && _ai.Listening ? "Mute Mic [F7]" : "Start Mic [F7]", _btnStyle)) _ai?.Listen(!_ai.Listening);
            GUILayout.Label($"Sensitivity: {_sensitivity:F2}", _bodyStyle, GUILayout.Width(115));
            float nextSens = GUILayout.HorizontalSlider(_sensitivity, 0.1f, 1f, GUILayout.Width(180));
            if (Mathf.Abs(nextSens - _sensitivity) > 0.01f)
            {
                _sensitivity = nextSens;
                SavePrefs();
                StartCoroutine(PostJson("http://127.0.0.1:8765/sensitivity", $"{{\"sensitivity\":{_sensitivity:F2}}}"));
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("ENGLISH NLU TEST (INDIRECT / MULTI-COMMAND)", _subStyle);
            GUILayout.BeginHorizontal();
            _textCommand = GUILayout.TextField(_textCommand, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Send Command", _btnStyle, GUILayout.Width(130)))
                StartCoroutine(PostJson("http://127.0.0.1:8765/analyze_text", $"{{\"text\":\"{_textCommand.Replace("\"", "\\\"")}\",\"loudness\":\"normal\"}}", r => _lastTextReply = r));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Test NPC Question", _btnStyle, GUILayout.Width(150)))
                StartCoroutine(PostJson("http://127.0.0.1:8765/analyze_text", "{\"text\":\"How's the weather today?\",\"loudness\":\"normal\"}", r => _lastTextReply = r));
            if (GUILayout.Button("Unlock [T] / End Chat", _btnStyle, GUILayout.Width(160)))
                _ai?.EndPlayerConversation();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_lastTextReply)) GUILayout.Label("Response: " + _lastTextReply, _bodyStyle);

            GUILayout.Space(8);
            GUILayout.Label("PRESET NON-VERBAL CUES", _subStyle);
            GUILayout.BeginHorizontal();
            foreach (var p in new[] { "clap", "whistle", "thunder", "rain", "wind", "fire_crackle" })
                if (GUILayout.Button(p, _btnStyle)) _ai?.Preset(p, true);
            GUILayout.EndHorizontal();
        }

        void DrawDashboard()
        {
            _scrollDash = GUILayout.BeginScrollView(_scrollDash, _cardStyle);
            var llm = _npcMetrics?["llm"];
            var sch = _npcMetrics?["scheduler"];
            var engine = _npcMetrics?["engine"];
            var tts = _npcMetrics?["tts"];
            string provider = (string)engine?["provider"] ?? (string)llm?["provider"] ?? "unknown";
            string lifecycle = (string)engine?["managed_lifecycle"] ?? "-";
            bool llmReachable = llm?["reachable"] != null && llm.Value<bool>("reachable");
            string ttsName = (string)tts?["engine"] ?? "-";
            string ttsVoices = (string)tts?["loaded_voices"] ?? (string)tts?["voices_loaded"] ?? (tts?["voices"] is JArray va ? va.Count.ToString() : "?");
            string ttsHits = (string)tts?["cache_hits"] ?? "0";
            GUILayout.Label("AI SERVICES HEALTH", _subStyle);
            GUILayout.Label($"AudioAIService: {(_ai && _ai.AudioOnline ? "ONLINE" : "OFFLINE")} | Model: {(string)_audioMetrics?["whisper_model"] ?? "?"} ({(string)_audioMetrics?["whisper_device"] ?? "?"})", _bodyStyle);
            GUILayout.Label($"NPCAIService: {(_ai && _ai.ResidentsOnline ? "ONLINE" : "OFFLINE")} | Engine: {provider} ({lifecycle}) | Reachable: {llmReachable} | Model: {(string)llm?["model"] ?? "?"}", _bodyStyle);
            GUILayout.Label($"TTS: {ttsName} | Voices: {ttsVoices} | Cache Hits: {ttsHits} | Player Replies: {(string)sch?["total_player_turns"] ?? "0"} | KV Prewarms: {(string)sch?["total_prewarms"] ?? "0"}", _bodyStyle);
            GUILayout.Label($"Slots Free: {(string)sch?["free_slots"] ?? "?"}/{(string)sch?["max_parallel_slots"] ?? "?"} | Active Chats: {(string)sch?["active_conversations"] ?? "0"} | Turns: {(string)sch?["total_turns"] ?? "0"} | Intentions: {(string)sch?["total_intentions"] ?? "0"} | Fallbacks: {(string)sch?["fallback_turns"] ?? "0"} | Stale Canceled: {(string)sch?["stale_canceled"] ?? "0"}", _bodyStyle);
            GUILayout.Label($"Avg LLM Latency: {(string)llm?["avg_latency_ms"] ?? "0"} ms | LLM Errors: {(string)llm?["total_errors"] ?? "0"}", _bodyStyle);

            if (_market)
            {
                var e = _market.Economy;
                GUILayout.Space(8);
                GUILayout.Label("ECONOMY & PRODUCTION CHAIN (Farmer → Wheat → Mill → Flour → Baker → Bread)", _subStyle);
                GUILayout.Label($"Stocks — Wheat: {e.wheatStock} | Flour: {e.flourStock} | Bread: {e.breadStock} | Fish: {e.fishStock} | Wood: {e.woodStock} | Crop Health: {Mathf.RoundToInt(e.cropHealth * 100)}%", _bodyStyle);
                GUILayout.Label($"Dynamic Prices — Wheat: {e.wheatPrice}c | Flour: {e.flourPrice}c | Bread: {e.breadPrice}c | Fish: {e.fishPrice}c", _bodyStyle);
                GUILayout.Label($"Latest: {e.lastEconomyNote}", _bodyStyle);
            }

            GUILayout.Space(8);
            GUILayout.Label("WORLD PERSISTENCE & MULTI-SLOT SAVE (Unity + Python Sync)", _subStyle);
            GUILayout.BeginHorizontal();
            _slotName = GUILayout.TextField(_slotName, GUILayout.Width(160));
            if (GUILayout.Button("Save Slot", _btnStyle)) VillagePersistence.Instance?.SaveSlot(_slotName);
            if (GUILayout.Button("Load Slot", _btnStyle)) VillagePersistence.Instance?.LoadSlot(_slotName);
            if (GUILayout.Button("Load Autosave", _btnStyle)) VillagePersistence.Instance?.LoadSlot("autosave");
            GUILayout.EndHorizontal();
            if (VillagePersistence.Instance)
                GUILayout.Label($"Status: {VillagePersistence.Instance.LastSaveStatus} | AutoSave: {(VillagePersistence.Instance.AutoSaveEnabled ? "ON" : "OFF")}", _bodyStyle);

            if (sch?["recent_events"] is JArray evts)
            {
                GUILayout.Space(8);
                GUILayout.Label("RECENT AI EVENTS", _subStyle);
                for (int i = evts.Count - 1; i >= Mathf.Max(0, evts.Count - 10); i--)
                    GUILayout.Label($"[{(string)evts[i]["kind"]}] {(string)evts[i]["summary"]} ({(string)evts[i]["latency_ms"]} ms)", _bodyStyle);
            }
            GUILayout.EndScrollView();
        }

        void DrawSettings()
        {
            GUILayout.Label("GRAPHICS, AUDIO, CAMERA & ACCESSIBILITY", _subStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Master Audio: {Mathf.RoundToInt(_masterVol * 100)}%", _bodyStyle, GUILayout.Width(180));
            float nv = GUILayout.HorizontalSlider(_masterVol, 0f, 1f);
            if (Mathf.Abs(nv - _masterVol) > 0.01f) { _masterVol = nv; SavePrefs(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Camera FOV: {Mathf.RoundToInt(_fov)}°", _bodyStyle, GUILayout.Width(180));
            float nf = GUILayout.HorizontalSlider(_fov, 40f, 90f);
            if (Mathf.Abs(nf - _fov) > 0.5f) { _fov = nf; SavePrefs(); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Quality Preset:", _bodyStyle, GUILayout.Width(180));
            for (int q = 0; q < QualitySettings.names.Length; q++)
                if (GUILayout.Button(QualitySettings.names[q], QualitySettings.GetQualityLevel() == q ? _btnActiveStyle : _btnStyle))
                    QualitySettings.SetQualityLevel(q);
            GUILayout.EndHorizontal();

            bool nextBub = GUILayout.Toggle(_bubbleExtras, "Show NPC names & metadata in speech bubbles");
            if (nextBub != _bubbleExtras) { _bubbleExtras = nextBub; SavePrefs(); }
            bool nextHide = GUILayout.Toggle(_hideAllUI, "Hide all world UI for clean filming");
            if (nextHide != _hideAllUI) { _hideAllUI = nextHide; ApplySettings(); }
            if (VillagePersistence.Instance)
                VillagePersistence.Instance.AutoSaveEnabled = GUILayout.Toggle(VillagePersistence.Instance.AutoSaveEnabled, "Enable periodic Auto-Save (180s)");

            GUILayout.Space(12);
            if (GUILayout.Button("Restore Default Settings", _btnStyle, GUILayout.Width(220))) RestoreDefaults();
        }
    }
}
