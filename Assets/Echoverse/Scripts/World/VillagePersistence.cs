using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Echoverse.Exploration;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Echoverse.World
{
    public static class WorldSlotFiles
    {
        static string Location(string directory, string slot)
        {
            if (string.IsNullOrWhiteSpace(slot) || slot != slot.Trim() ||
                slot.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                slot.Contains("/") || slot.Contains("\\") || slot.EndsWith("."))
                throw new ArgumentException("Invalid world slot name");
            return Path.Combine(directory, slot + ".json");
        }

        static WorldSaveData Decode(string path, string slot)
        {
            var raw = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
            if (raw["version"] == null || raw["residents"] == null)
                throw new InvalidDataException("Incomplete world snapshot");
            var data = raw.ToObject<WorldSaveData>();
            if (data.version > 2) throw new NotSupportedException("Newer world format");
            if (data.version < 1 || data.slotName != slot || data.residents == null)
                throw new InvalidDataException("Invalid world or mismatched slot");
            return data;
        }

        public static string Write(string directory, WorldSaveData data)
        {
            string path = Location(directory, data.slotName);
            Directory.CreateDirectory(directory);
            string tmp = path + ".tmp";
            if (File.Exists(tmp)) File.Move(tmp, tmp + "." + Guid.NewGuid().ToString("N"));
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data, Formatting.Indented));
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            Decode(tmp, data.slotName);
            if (!File.Exists(path)) File.Move(tmp, path);
            else
            {
                string backup = path + ".bak";
                try { Decode(path, data.slotName); }
                catch (Exception e) when (e is JsonException || e is InvalidDataException)
                {
                    backup = path + ".damaged." + Guid.NewGuid().ToString("N");
                }
                File.Replace(tmp, path, backup);
            }
            return path;
        }

        public static WorldSaveData Read(string directory, string slot, out string source)
        {
            string path = Location(directory, slot);
            foreach (string suffix in new[] { "", ".tmp", ".bak" })
            {
                source = path + suffix;
                if (!File.Exists(source)) continue;
                try { return Decode(source, slot); }
                catch (Exception e) when (e is JsonException || e is InvalidDataException) { }
            }
            throw new InvalidDataException("No readable snapshot for " + slot);
        }
    }

    [Serializable]
    public sealed class ResidentSaveRecord
    {
        public string npcId;
        public float[] position;
        public float yaw;
        public float hunger, thirst, fatigue, health, stress, safety, social, happiness, financialNeed, warmth, sleepNeed;
        public int raw, meals, coins, debt, wheat, flour, bread, fish, meat, herbs, wood, water;
        public bool inside;
        public string activity;
    }

    [Serializable]
    public sealed class WorldSaveData
    {
        public int version = 2;
        public string savedAtIso;
        public string slotName;
        public float timeOfDayHours;
        public string season;
        public string weatherPreset;
        public float rainIntensity, snowIntensity, hailIntensity, windStrength, fogDensity;
        public float waterGate, tempOffset;
        public float[] playerPosition;
        public float playerYaw;
        public float[] horsePosition;
        public float horseYaw;
        public VillageEconomyState economy;
        public List<ResidentSaveRecord> residents = new();
        public string npcBrainSnapshotJson; // Exact Python NPCAIService snapshot synced atomically!
    }

    /// <summary>
    /// Phase 5: Multi-slot Save/Load, Auto Save, crash recovery (.tmp atomic replace), and Unity<->Python state sync.
    /// </summary>
    public sealed class VillagePersistence : MonoBehaviour
    {
        public static VillagePersistence Instance { get; private set; }
        public string SaveDirectory =>
#if UNITY_EDITOR
            ValleyAI.IsTestRun ? Path.Combine(Application.temporaryCachePath,"EchoverseTestSaves") :
#endif
            Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "Echoverse", "Saves");
        public string LastSaveStatus { get; private set; } = "No save yet";
        public string LastSavePath { get; private set; } = "";
        public bool AutoSaveEnabled = true;
        public float AutoSaveIntervalSeconds = 180f;
        float _autoTimer;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
#if UNITY_EDITOR
            if(ValleyAI.IsTestRun) { AutoSaveEnabled=false; enabled=false; return; }
#endif
            Directory.CreateDirectory(SaveDirectory);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!AutoSaveEnabled) return;
            _autoTimer += Time.unscaledDeltaTime;
            if (_autoTimer >= AutoSaveIntervalSeconds)
            {
                _autoTimer = 0f;
                SaveSlot("autosave");
            }
        }

        public string[] ListSlots()
        {
            Directory.CreateDirectory(SaveDirectory);
            var files = Directory.GetFiles(SaveDirectory, "*.json");
            var names = new List<string>();
            foreach (var f in files)
            {
                if (!f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    names.Add(Path.GetFileNameWithoutExtension(f));
            }
            names.Sort();
            return names.ToArray();
        }

        public void SaveSlot(string slotName = "slot_1")
        {
            StartCoroutine(SaveRoutine(string.IsNullOrWhiteSpace(slotName) ? "slot_1" : slotName.Trim()));
        }

        public void LoadSlot(string slotName = "slot_1")
        {
            StartCoroutine(LoadRoutine(string.IsNullOrWhiteSpace(slotName) ? "slot_1" : slotName.Trim()));
        }

        public bool SaveSyncLocalOnly(string slotName = "slot_1", string brainJson = null)
        {
            try
            {
                Directory.CreateDirectory(SaveDirectory);
                var data = CaptureWorldData(slotName, brainJson);
                LastSavePath = WorldSlotFiles.Write(SaveDirectory, data);
                LastSaveStatus = $"Saved '{slotName}' at {DateTime.Now:HH:mm:ss}";
                return true;
            }
            catch (Exception ex)
            {
                LastSaveStatus = "Save error: " + ex.Message;
                Debug.LogWarning(LastSaveStatus);
                return false;
            }
        }

        public bool LoadSyncLocalOnly(string slotName, out string brainJson)
        {
            brainJson = null;
            try
            {
                var data = WorldSlotFiles.Read(SaveDirectory, slotName, out string path);
                LastSavePath = path;
                ApplyWorldData(data);
                brainJson = data.npcBrainSnapshotJson;
                LastSaveStatus = (path.EndsWith(".json") ? "" : "Recovered: ") + $"Loaded '{slotName}' ({data.savedAtIso})";
                return true;
            }
            catch (Exception ex)
            {
                LastSaveStatus = "Load error: " + ex.Message;
                Debug.LogWarning(LastSaveStatus);
                return false;
            }
        }

        IEnumerator SaveRoutine(string slotName)
        {
#if UNITY_EDITOR
            if(ValleyAI.IsTestRun) yield break;
#endif
            string brainJson = null;
            using (var req = UnityWebRequest.Get("http://127.0.0.1:8766/snapshot"))
            {
                req.timeout = 4;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    brainJson = req.downloadHandler.text;
            }
            SaveSyncLocalOnly(slotName, brainJson);
        }

        IEnumerator LoadRoutine(string slotName)
        {
#if UNITY_EDITOR
            if(ValleyAI.IsTestRun) yield break;
#endif
            if (!LoadSyncLocalOnly(slotName, out var brainJson)) yield break;
            if (!string.IsNullOrEmpty(brainJson))
            {
                using var req = new UnityWebRequest("http://127.0.0.1:8766/snapshot/restore", "POST");
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(brainJson));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 5;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    LastSaveStatus += " + AI synced";
                else
                    LastSaveStatus += " (AI offline)";
            }
        }

        WorldSaveData CaptureWorldData(string slotName, string brainJson)
        {
            var hub = WorldEngineHub.Instance;
            var core = hub?.Core;
            var data = new WorldSaveData
            {
                slotName = slotName,
                savedAtIso = DateTime.UtcNow.ToString("o"),
                npcBrainSnapshotJson = brainJson,
            };
            if (core != null)
            {
                data.timeOfDayHours = core.TimeOfDayHours;
                data.season = core.Season.ToString();
                data.weatherPreset = core.ActiveWeatherPreset.ToString();
                data.rainIntensity = core.RainIntensity;
                data.snowIntensity = core.SnowIntensity;
                data.hailIntensity = core.HailIntensity;
                data.windStrength = core.WindStrength;
                data.fogDensity = core.FogDensity;
                data.waterGate = core.WaterGateOpening;
                data.tempOffset = core.ManualTempOffsetC;
            }
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (player)
            {
                var p = player.transform.position;
                data.playerPosition = new[] { p.x, p.y, p.z };
                data.playerYaw = player.transform.eulerAngles.y;
            }
            var horse = FindFirstObjectByType<HorseMountSystem>();
            if (horse)
            {
                var h = horse.transform.position;
                data.horsePosition = new[] { h.x, h.y, h.z };
                data.horseYaw = horse.transform.eulerAngles.y;
            }
            var market = FindFirstObjectByType<VillageMarket>();
            if (market)
            {
                data.economy = market.Economy;
                data.residents = market.ExportResidentStates();
            }
            return data;
        }

        void ApplyWorldData(WorldSaveData data)
        {
            var hub = WorldEngineHub.Instance;
            if (hub?.Core != null)
            {
                hub.Core.SetTimeOfDay(data.timeOfDayHours);
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = data.season });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = data.weatherPreset });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = data.waterGate });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = data.tempOffset });
            }
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (player && data.playerPosition != null && data.playerPosition.Length == 3)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.SetPositionAndRotation(
                    new Vector3(data.playerPosition[0], data.playerPosition[1], data.playerPosition[2]),
                    Quaternion.Euler(0, data.playerYaw, 0));
                if (cc) cc.enabled = true;
            }
            var horse = FindFirstObjectByType<HorseMountSystem>();
            if (horse && data.horsePosition != null && data.horsePosition.Length == 3)
            {
                horse.transform.SetPositionAndRotation(
                    new Vector3(data.horsePosition[0], data.horsePosition[1], data.horsePosition[2]),
                    Quaternion.Euler(0, data.horseYaw, 0));
            }
            var market = FindFirstObjectByType<VillageMarket>();
            if (market) market.ImportResidentStates(data.economy, data.residents);
        }
    }
}
