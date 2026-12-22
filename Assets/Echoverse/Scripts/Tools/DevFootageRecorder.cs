using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Echoverse.Tools
{
    internal struct CapturedFrameEntry
    {
        public string FilePath;
        public double TimeSec;
    }

    /// <summary>
    /// Lightweight, opt-in runtime footage & audio preservation utility for Echoverse.
    /// Zero allocation when idle: captures only when activated via hotkeys
    /// ([F8] toggle continuous video+audio, [F9] 15s rolling buffer + post-event tail, [F10] instant screenshot)
    /// or programmatic QA/scenario/soak hooks.
    /// Uses background thread TGA frame writes + wall-clock ffconcat timing + live Unity AudioListener PCM muxing
    /// so PlayMode stays fluid and clips stay synced to real elapsed time & audio.
    /// Never overwrites existing files and keeps DevelopmentFootage/FOOTAGE_INDEX.{csv,md} synchronized.
    /// </summary>
    public sealed class DevFootageRecorder : MonoBehaviour
    {
        public static DevFootageRecorder Instance { get; private set; }

        [Header("Hotkeys (Unity InputSystem Keyboard - F8/F9/F10 Reserved)")]
        public bool enableHotkeys = true;

        [Header("Capture Settings")]
        public int targetFps = 30;
        public int maxCaptureWidth = 1920;
        public int maxCaptureHeight = 1080;
        public float rollingBufferSeconds = 15f;
        public float postEventTailSeconds = 5f;
        public int maxBufferedFrames = 900;

        public bool IsContinuousRecording { get; private set; }
        public bool IsRollingBufferActive { get; private set; }
        public bool IsCapturingPostTail => _tailActive;
        public bool HasPendingEncodes
        {
            get { lock (_procLock) return _pendingEncodeCount > 0; }
        }

        public string LastSavedPath { get; private set; } = string.Empty;
        public string LastAudioStatus { get; private set; } = "NotRecordedYet";
        public float LastAudioPeak { get; private set; }
        public int RollingBufferedFrameCount => _rollingFrames.Count;

        internal static void CaptureCamera(Camera camera, string path, int width = 1920, int height = 1080)
        {
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Destroy(pixels);
            }
        }

        private readonly Queue<CapturedFrameEntry> _rollingFrames = new Queue<CapturedFrameEntry>();
        private readonly List<CapturedFrameEntry> _continuousFrames = new List<CapturedFrameEntry>(512);
        private string _rollingSessionDir = string.Empty;
        private string _continuousSessionDir = string.Empty;
        private int _continuousFrameIndex;
        private int _rollingFrameIndex;
        private float _frameTimer;

        private RenderTexture _scaledRt;
        private Texture2D _readbackTex;
        private int _capWidth = 1920;
        private int _capHeight = 1080;

        private string _repoRootCache;
        private string _gitBranchCache;
        private string _gitCommitCache;

        // Rolling trigger with post-event continuation tail
        private bool _tailActive;
        private float _tailRemainingSeconds;
        private List<CapturedFrameEntry> _tailPreFrames;
        private float[] _tailPreAudio;
        private int _tailAudioRate = 48000;
        private int _tailAudioChannels = 2;
        private List<CapturedFrameEntry> _tailPostFrames;
        private string _tailPostDir = string.Empty;
        private string _tailCategory = "BLOOPER";
        private string _tailShortDesc = "RollingHighlight";
        private string _tailOutPath = string.Empty;

        private DevFootageAudioTap _audioTap;
        private bool _prevF8Down;
        private bool _prevF9Down;
        private bool _prevF10Down;

        private static readonly object _indexLock = new object();
        private static readonly object _procLock = new object();
        private static int _pendingEncodeCount;
        private static int _pendingDiskWrites;
        private static bool _suppressAutoBootstrapInTests;

        public static void SetTestSuppression(bool suppress) => _suppressAutoBootstrapInTests = suppress;

        private static bool IsAutomatedTestOrBatch()
        {
            if (_suppressAutoBootstrapInTests) return true;
            if (Application.isBatchMode) return true;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-runTests", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (IsAutomatedTestOrBatch()) return;
            EnsureInstance();
        }

        public static DevFootageRecorder EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<DevFootageRecorder>();
            if (existing != null)
            {
                Instance = existing;
                if (Application.isPlaying) DontDestroyOnLoad(existing.gameObject);
                return existing;
            }

            var go = new GameObject("Echoverse_DevFootageRecorder");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<DevFootageRecorder>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            _repoRootCache = ResolveRepoRoot();
            _gitBranchCache = RunGitShort("rev-parse --abbrev-ref HEAD", "unknown");
            _gitCommitCache = RunGitShort("rev-parse --short HEAD", "nogit");
        }

        private void OnDestroy()
        {
            if (_tailActive) FinalizePendingTailImmediately();
            if (Instance == this) Instance = null;
            if (_readbackTex != null) { Destroy(_readbackTex); _readbackTex = null; }
            if (_scaledRt != null) { _scaledRt.Release(); Destroy(_scaledRt); _scaledRt = null; }
        }

        private void Update()
        {
            if (enableHotkeys && Keyboard.current != null)
            {
                bool f8Down = Keyboard.current.f8Key.isPressed || Keyboard.current.f8Key.wasPressedThisFrame;
                bool f9Down = Keyboard.current.f9Key.isPressed || Keyboard.current.f9Key.wasPressedThisFrame;
                bool f10Down = Keyboard.current.f10Key.isPressed || Keyboard.current.f10Key.wasPressedThisFrame;

                if (f8Down && !_prevF8Down)
                {
                    ToggleContinuousRecording("BTS", "InteractiveF8Session");
                }
                else if (f9Down && !_prevF9Down)
                {
                    if (!IsRollingBufferActive) StartRollingBuffer();
                    else if (_tailActive) FinalizePendingTailImmediately();
                    else SaveRollingBufferClip("BLOOPER", "InteractiveF9RollingEvent", postEventTailSeconds);
                }
                else if (f10Down && !_prevF10Down)
                {
                    CaptureInstantScreenshot("01_Bloopers", "BLOOPER", "InteractiveF10BugCapture",
                        "Instant F10 capture during PlayMode.");
                }

                _prevF8Down = f8Down;
                _prevF9Down = f9Down;
                _prevF10Down = f10Down;
            }

            if (_tailActive)
            {
                _tailRemainingSeconds -= Time.unscaledDeltaTime;
                if (_tailRemainingSeconds <= 0f) FinalizePendingTailImmediately();
            }

            if (!IsContinuousRecording && !IsRollingBufferActive && !_tailActive) return;

            float interval = 1f / Mathf.Max(10, targetFps);
            _frameTimer += Time.unscaledDeltaTime;
            if (_frameTimer >= interval)
            {
                _frameTimer = Mathf.Min(_frameTimer - interval, interval);
                StartCoroutine(CaptureFrameAtEndOfFrame());
            }
        }

        private void EnsureAudioTapAttached()
        {
            if (_audioTap == null)
            {
                var listener = FindFirstObjectByType<AudioListener>();
                if (listener != null)
                {
                    _audioTap = listener.GetComponent<DevFootageAudioTap>();
                    if (_audioTap == null)
                    {
                        _audioTap = listener.gameObject.AddComponent<DevFootageAudioTap>();
                    }
                }
            }

            if (_audioTap != null)
            {
                _audioTap.enabled = true;
                _audioTap.Configure(rollingBufferSeconds, postEventTailSeconds);
            }
        }

        private void DisableAudioTapIfIdle()
        {
            if (!IsContinuousRecording && !IsRollingBufferActive && !_tailActive && _audioTap != null)
            {
                _audioTap.enabled = false;
            }
        }

        public void StartRollingBuffer()
        {
            if (IsRollingBufferActive) return;

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            _rollingSessionDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "rolling_" + stamp);
            Directory.CreateDirectory(_rollingSessionDir);
            _rollingFrames.Clear();
            _rollingFrameIndex = 0;
            _frameTimer = 0f;
            EnsureAudioTapAttached();
            IsRollingBufferActive = true;
            Debug.Log($"[DevFootage] Rolling {rollingBufferSeconds:0}s buffer started -> {_rollingSessionDir} (F9 saves ~15s before + {postEventTailSeconds:0}s after).");
        }

        public void StopRollingBuffer()
        {
            if (_tailActive) FinalizePendingTailImmediately();
            IsRollingBufferActive = false;
            ClearRollingFiles();
            DisableAudioTapIfIdle();
        }

        public string SaveRollingBufferClip(string category = "BLOOPER", string shortDesc = "RollingHighlight", float overridePostTailSeconds = -1f)
        {
            if (_rollingFrames.Count < 4)
            {
                Debug.LogWarning("[DevFootage] Rolling buffer has too few frames yet to export an MP4 clip.");
                return string.Empty;
            }

            if (_tailActive) FinalizePendingTailImmediately();

            float tailSec = overridePostTailSeconds >= 0f ? overridePostTailSeconds : postEventTailSeconds;
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string commit = CaptureRevision();
            string subfolder = CategoryToSubfolder(category);
            string outPath = BuildUniqueFilePath(subfolder, $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.mp4");

            _tailPreFrames = new List<CapturedFrameEntry>(_rollingFrames);
            _tailPreAudio = _audioTap != null
                ? _audioTap.SnapshotRollingSamplesAndBeginTail(rollingBufferSeconds, out _tailAudioRate, out _tailAudioChannels)
                : Array.Empty<float>();
            _tailPostFrames = new List<CapturedFrameEntry>();
            _tailPostDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "tail_" + stamp);
            Directory.CreateDirectory(_tailPostDir);
            _tailCategory = category;
            _tailShortDesc = shortDesc;
            _tailOutPath = outPath;
            _tailRemainingSeconds = tailSec;
            _tailActive = true;
            LastSavedPath = outPath;

            if (tailSec <= 0.01f) FinalizePendingTailImmediately();
            else Debug.Log($"[DevFootage] Captured {_tailPreFrames.Count} pre-event frames; recording {tailSec:0.0}s post-event tail -> {outPath}");

            return outPath;
        }

        public string FinalizePendingTailImmediately()
        {
            if (!_tailActive) return LastSavedPath;

            _tailActive = false;
            WaitForPendingDiskWrites(5000);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string exportDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "export_" + stamp);
            Directory.CreateDirectory(exportDir);

            var allFrames = new List<CapturedFrameEntry>((_tailPreFrames?.Count ?? 0) + (_tailPostFrames?.Count ?? 0));
            if (_tailPreFrames != null)
            {
                foreach (var f in _tailPreFrames)
                {
                    if (File.Exists(f.FilePath))
                    {
                        string dst = Path.Combine(exportDir, $"frame_{allFrames.Count:0000}.tga");
                        File.Copy(f.FilePath, dst, true);
                        allFrames.Add(new CapturedFrameEntry { FilePath = dst, TimeSec = f.TimeSec });
                    }
                }
            }
            if (_tailPostFrames != null)
            {
                foreach (var f in _tailPostFrames)
                {
                    if (File.Exists(f.FilePath))
                    {
                        string dst = Path.Combine(exportDir, $"frame_{allFrames.Count:0000}.tga");
                        File.Copy(f.FilePath, dst, true);
                        allFrames.Add(new CapturedFrameEntry { FilePath = dst, TimeSec = f.TimeSec });
                    }
                }
            }

            string tailDirToClean = _tailPostDir;
            _tailPostDir = string.Empty;
            _tailPreFrames = null;
            _tailPostFrames = null;

            float peak = 0f;
            float[] postAudio = _audioTap != null ? _audioTap.EndPostTailAndTakeSamples(out peak) : Array.Empty<float>();
            float[] combinedAudio = ConcatAudio(_tailPreAudio, postAudio);
            _tailPreAudio = null;

            if (allFrames.Count < 2)
            {
                TryDeleteDir(exportDir);
                TryDeleteDir(tailDirToClean);
                DisableAudioTapIfIdle();
                return string.Empty;
            }

            double realDur = Math.Max(0.2, allFrames[allFrames.Count - 1].TimeSec - allFrames[0].TimeSec + (1.0 / Math.Max(10, targetFps)));
            int outFps = Mathf.Max(10, targetFps);
            string outPath = _tailOutPath;
            string cat = _tailCategory;
            string desc = _tailShortDesc;
            int w = _capWidth;
            int h = _capHeight;

            string wavPath = WriteOptionalWav(exportDir, combinedAudio, _tailAudioRate, _tailAudioChannels, out bool hasAudio);
            LastAudioPeak = peak;
            LastAudioStatus = hasAudio
                ? string.Format(CultureInfo.InvariantCulture, "Captured ({0}Hz/{1}ch peak={2:0.0000})", _tailAudioRate, _tailAudioChannels, peak)
                : "SilentOrUnavailable";
            string durFormatted = realDur.ToString("0.0", CultureInfo.InvariantCulture) + "s";

            string concatPath = WriteFfconcatFile(exportDir, allFrames, outFps);
            EncodeConcatToMp4Async(exportDir, concatPath, wavPath, outPath, outFps, () =>
            {
                AppendIndexRow(
                    outPath,
                    cat,
                    "ORIGINAL",
                    $"Rolling {durFormatted} clip (pre+post event: {desc}; audio: {LastAudioStatus}).",
                    durationText: durFormatted,
                    resolutionText: $"{w}x{h}",
                    frameRateText: $"{outFps} fps");
            }, tailDirToClean);

            LastSavedPath = outPath;
            DisableAudioTapIfIdle();
            Debug.Log($"[DevFootage] Finalized rolling clip ({allFrames.Count} captured frames -> {durFormatted} @ {outFps}fps, audio={LastAudioStatus}) -> {outPath}");
            return outPath;
        }

        public string ToggleContinuousRecording(string category = "BTS", string shortDesc = "ContinuousSession")
        {
            if (!IsContinuousRecording)
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                _continuousSessionDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "continuous_" + stamp);
                Directory.CreateDirectory(_continuousSessionDir);
                _continuousFrames.Clear();
                _continuousFrameIndex = 0;
                _frameTimer = 0f;
                EnsureAudioTapAttached();
                _audioTap?.BeginContinuous();
                IsContinuousRecording = true;
                Debug.Log($"[DevFootage] Continuous recording STARTED -> {_continuousSessionDir} (F8 to stop & save MP4+Audio).");
                return _continuousSessionDir;
            }
            else
            {
                IsContinuousRecording = false;
                WaitForPendingDiskWrites(5000);

                float peak = 0f;
                int sr = 48000, ch = 2;
                float[] pcm = _audioTap != null ? _audioTap.EndContinuousAndTakeSamples(out sr, out ch, out peak) : Array.Empty<float>();
                DisableAudioTapIfIdle();

                if (_continuousFrames.Count < 4)
                {
                    Debug.LogWarning("[DevFootage] Continuous session stopped with fewer than 4 frames; discarding temp directory.");
                    TryDeleteDir(_continuousSessionDir);
                    return string.Empty;
                }

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string subfolder = CategoryToSubfolder(category);
                string commit = CaptureRevision();
                string outPath = BuildUniqueFilePath(subfolder, $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.mp4");
                string sessionCopy = _continuousSessionDir;
                int outFps = Mathf.Max(10, targetFps);
                double realDur = Math.Max(0.2, _continuousFrames[_continuousFrames.Count - 1].TimeSec - _continuousFrames[0].TimeSec + (1.0 / outFps));
                int w = _capWidth;
                int h = _capHeight;

                string wavPath = WriteOptionalWav(sessionCopy, pcm, sr, ch, out bool hasAudio);
                LastAudioPeak = peak;
                LastAudioStatus = hasAudio
                    ? string.Format(CultureInfo.InvariantCulture, "Captured ({0}Hz/{1}ch peak={2:0.0000})", sr, ch, peak)
                    : "SilentOrUnavailable";
                string durFormatted = realDur.ToString("0.0", CultureInfo.InvariantCulture) + "s";

                string concatPath = WriteFfconcatFile(sessionCopy, _continuousFrames, outFps);
                EncodeConcatToMp4Async(sessionCopy, concatPath, wavPath, outPath, outFps, () =>
                {
                    AppendIndexRow(
                        outPath,
                        category,
                        "ORIGINAL",
                        $"Continuous PlayMode recording ({shortDesc}; audio: {LastAudioStatus}).",
                        durationText: durFormatted,
                        resolutionText: $"{w}x{h}",
                        frameRateText: $"{outFps} fps");
                });

                LastSavedPath = outPath;
                Debug.Log($"[DevFootage] Continuous recording STOPPED ({_continuousFrames.Count} frames -> {durFormatted}, audio={LastAudioStatus}) -> {outPath}");
                return outPath;
            }
        }

        public string CaptureInstantScreenshot(string subfolder, string category, string shortDesc, string description, string relatedAfter = "")
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string commit = CaptureRevision();
            string fileName = $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.png";
            string fullPath = BuildUniqueFilePath(subfolder, fileName);

            CaptureCurrentViewImmediatePng(fullPath, out int capW, out int capH);

            AppendIndexRow(
                fullPath,
                category,
                "ORIGINAL",
                description,
                relatedBeforeAfter: relatedAfter,
                durationText: "N/A (Still)",
                resolutionText: $"{capW}x{capH}",
                frameRateText: "N/A (Still)");

            LastSavedPath = fullPath;
            Debug.Log($"[DevFootage] Saved immutable screenshot -> {fullPath}");
            return fullPath;
        }

        public string CaptureInterestingEvent(string category, string shortDesc, string description, string expectedBehavior = "", string actualBehavior = "", string cause = "", string relatedFiles = "")
        {
            string subfolder = CategoryToSubfolder(category);
            string shotPath = CaptureInstantScreenshot(subfolder, category, shortDesc, description);
            if (IsRollingBufferActive && _rollingFrames.Count >= 4)
            {
                SaveRollingBufferClip(category, shortDesc, postEventTailSeconds);
            }
            return shotPath;
        }

        public bool WaitForPendingEncodes(int timeoutMs = 30000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (!HasPendingEncodes) return true;
                Thread.Sleep(100);
            }
            return !HasPendingEncodes;
        }

        public string ArchiveExternalFile(string sourcePath, string subfolder, string category, string status, string shortDesc, string description, string durationText = "N/A (Still)", string resolutionText = "1920x1080", string frameRateText = "N/A (Still)", string resolved = "Yes")
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return string.Empty;

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string commit = CaptureRevision();
            string ext = Path.GetExtension(sourcePath);
            string fileName = $"{stamp}_{SanitizeToken(category)}_{SanitizeToken(status)}_{SanitizeToken(shortDesc)}_{commit}{ext}";
            string destPath = BuildUniqueFilePath(subfolder, fileName);
            File.Copy(sourcePath, destPath, false);

            AppendIndexRow(
                destPath,
                category,
                status,
                description,
                resolved: resolved,
                durationText: durationText,
                resolutionText: resolutionText,
                frameRateText: frameRateText);

            return destPath;
        }

        private void CaptureCurrentViewImmediatePng(string fullPath, out int w, out int h)
        {
            Camera cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                GetTargetCaptureSize(out w, out h);
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prevTarget = cam.targetTexture;
                var prevActive = RenderTexture.active;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    tex.Apply(false, false);
                    File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                    return;
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    RenderTexture.active = prevActive;
                    rt.Release();
                    DestroyImmediate(rt);
                    DestroyImmediate(tex);
                }
            }

            w = Mathf.Max(2, Screen.width);
            h = Mathf.Max(2, Screen.height);
            ScreenCapture.CaptureScreenshot(fullPath);
        }

        private void GetTargetCaptureSize(out int w, out int h)
        {
            int sw = Screen.width > 64 ? Screen.width : 1920;
            int sh = Screen.height > 64 ? Screen.height : 1080;
            float scale = Math.Min(1f, Math.Min((float)maxCaptureWidth / sw, (float)maxCaptureHeight / sh));
            w = Mathf.Max(2, ((int)(sw * scale)) & ~1);
            h = Mathf.Max(2, ((int)(sh * scale)) & ~1);
        }

        private IEnumerator CaptureFrameAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();

            GetTargetCaptureSize(out int w, out int h);
            if (_scaledRt == null || _capWidth != w || _capHeight != h)
            {
                if (_scaledRt != null) { _scaledRt.Release(); Destroy(_scaledRt); }
                if (_readbackTex != null) Destroy(_readbackTex);
                _scaledRt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _readbackTex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                _capWidth = w;
                _capHeight = h;
            }

            ScreenCapture.CaptureScreenshotIntoRenderTexture(_scaledRt);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = _scaledRt;
            _readbackTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = prevActive;

            byte[] rawRgba = _readbackTex.GetRawTextureData();
            double nowSec = Time.realtimeSinceStartupAsDouble;

            // Offload TGA writing completely off the main thread so gameplay runs fast
            void EnqueueTgaWrite(string path, byte[] bufferCopy)
            {
                Interlocked.Increment(ref _pendingDiskWrites);
                Task.Run(() =>
                {
                    try { WriteTgaRgba(path, w, h, bufferCopy); }
                    finally { Interlocked.Decrement(ref _pendingDiskWrites); }
                });
            }

            if (IsContinuousRecording && !string.IsNullOrEmpty(_continuousSessionDir))
            {
                string frameFile = Path.Combine(_continuousSessionDir, $"frame_{_continuousFrameIndex:0000}.tga");
                byte[] copy = (byte[])rawRgba.Clone();
                EnqueueTgaWrite(frameFile, copy);
                _continuousFrames.Add(new CapturedFrameEntry { FilePath = frameFile, TimeSec = nowSec });
                _continuousFrameIndex++;
            }

            if (_tailActive && !string.IsNullOrEmpty(_tailPostDir) && _tailPostFrames != null)
            {
                string postFile = Path.Combine(_tailPostDir, $"post_{_tailPostFrames.Count:0000}.tga");
                byte[] copy = (byte[])rawRgba.Clone();
                EnqueueTgaWrite(postFile, copy);
                _tailPostFrames.Add(new CapturedFrameEntry { FilePath = postFile, TimeSec = nowSec });
            }

            if (IsRollingBufferActive && !string.IsNullOrEmpty(_rollingSessionDir))
            {
                string frameFile = Path.Combine(_rollingSessionDir, $"frame_{_rollingFrameIndex:00000}.tga");
                byte[] copy = (byte[])rawRgba.Clone();
                EnqueueTgaWrite(frameFile, copy);
                _rollingFrames.Enqueue(new CapturedFrameEntry { FilePath = frameFile, TimeSec = nowSec });
                _rollingFrameIndex++;

                // Evict entries older than rollingBufferSeconds (preserving ~15s regardless of FPS)
                while (_rollingFrames.Count > maxBufferedFrames ||
                       (_rollingFrames.Count > 10 && (nowSec - _rollingFrames.Peek().TimeSec) > rollingBufferSeconds))
                {
                    var oldest = _rollingFrames.Dequeue();
                    if (File.Exists(oldest.FilePath))
                    {
                        try { File.Delete(oldest.FilePath); } catch { }
                    }
                }
            }
        }

        private static void WriteTgaRgba(string path, int w, int h, byte[] rgba)
        {
            byte[] header = new byte[18];
            header[2] = 2; // uncompressed true-color image
            header[12] = (byte)(w & 0xFF);
            header[13] = (byte)((w >> 8) & 0xFF);
            header[14] = (byte)(h & 0xFF);
            header[15] = (byte)((h >> 8) & 0xFF);
            header[16] = 24; // 24-bit BGR
            header[17] = 0x20; // top-left origin matches CaptureScreenshotIntoRenderTexture cleanly upright

            int pixels = w * h;
            byte[] bgr = new byte[pixels * 3];
            for (int i = 0, j = 0; i < pixels * 4; i += 4, j += 3)
            {
                bgr[j] = rgba[i + 2];
                bgr[j + 1] = rgba[i + 1];
                bgr[j + 2] = rgba[i];
            }

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
            {
                fs.Write(header, 0, header.Length);
                fs.Write(bgr, 0, bgr.Length);
            }
        }

        private static void WaitForPendingDiskWrites(int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (Volatile.Read(ref _pendingDiskWrites) > 0 && sw.ElapsedMilliseconds < timeoutMs)
            {
                Thread.Sleep(10);
            }
        }

        private void ClearRollingFiles()
        {
            WaitForPendingDiskWrites(2000);
            while (_rollingFrames.Count > 0)
            {
                var p = _rollingFrames.Dequeue();
                if (File.Exists(p.FilePath))
                {
                    try { File.Delete(p.FilePath); } catch { }
                }
            }
            TryDeleteDir(_rollingSessionDir);
        }

        private static float[] ConcatAudio(float[] pre, float[] post)
        {
            int a = pre != null ? pre.Length : 0;
            int b = post != null ? post.Length : 0;
            if (a + b == 0) return Array.Empty<float>();
            float[] merged = new float[a + b];
            if (a > 0) Array.Copy(pre, 0, merged, 0, a);
            if (b > 0) Array.Copy(post, 0, merged, a, b);
            return merged;
        }

        private static string WriteOptionalWav(string dir, float[] samples, int sampleRate, int channels, out bool hasAudio)
        {
            hasAudio = false;
            if (samples == null || samples.Length < 1024 || sampleRate <= 0 || channels <= 0) return string.Empty;

            float maxAbs = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float abs = samples[i] < 0f ? -samples[i] : samples[i];
                if (abs > maxAbs) maxAbs = abs;
            }
            if (maxAbs < 1e-6f) return string.Empty;

            string wavPath = Path.Combine(dir, "audio.wav");
            int dataBytes = samples.Length * 2;
            using (var fs = new FileStream(wavPath, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)channels);
                bw.Write(sampleRate);
                bw.Write(sampleRate * channels * 2);
                bw.Write((short)(channels * 2));
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write((short)(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
                }
            }

            hasAudio = true;
            return wavPath;
        }

        private static string WriteFfconcatFile(string dir, List<CapturedFrameEntry> frames, int targetFps)
        {
            string concatPath = Path.Combine(dir, "frames.ffconcat");
            var sb = new StringBuilder();
            sb.AppendLine("ffconcat version 1.0");
            double defaultDur = 1.0 / Math.Max(10, targetFps);
            for (int i = 0; i < frames.Count; i++)
            {
                string fname = Path.GetFileName(frames[i].FilePath);
                double dur = (i + 1 < frames.Count)
                    ? Math.Max(0.01, Math.Min(1.0, frames[i + 1].TimeSec - frames[i].TimeSec))
                    : defaultDur;
                sb.AppendLine($"file '{fname}'");
                sb.AppendLine($"duration {dur.ToString("F4", CultureInfo.InvariantCulture)}");
            }
            // ffmpeg concat demuxer requires repeating the final file without duration cleanly
            sb.AppendLine($"file '{Path.GetFileName(frames[frames.Count - 1].FilePath)}'");
            File.WriteAllText(concatPath, sb.ToString(), new UTF8Encoding(false));
            return concatPath;
        }

        private void EncodeConcatToMp4Async(string frameDir, string concatPath, string wavPath, string outputMp4Path, int outFps, Action onSuccess, string extraCleanupDir = null)
        {
            string concatNorm = concatPath.Replace('\\', '/');
            string outNorm = outputMp4Path.Replace('\\', '/');
            bool muxAudio = !string.IsNullOrEmpty(wavPath) && File.Exists(wavPath);
            string audioInput = muxAudio ? $"-i \"{wavPath.Replace('\\', '/')}\" " : string.Empty;
            string audioCodec = muxAudio ? "-c:a aac -b:a 192k -shortest " : "-an ";
            string args = $"-y -loglevel error -nostats -f concat -safe 0 -i \"{concatNorm}\" {audioInput}-vf \"scale=trunc(iw/2)*2:trunc(ih/2)*2,fps={outFps}\" -c:v libx264 -pix_fmt yuv420p -crf 20 -preset veryfast {audioCodec}\"{outNorm}\"";

            lock (_procLock) { _pendingEncodeCount++; }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "ffmpeg",
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };

                var proc = Process.Start(psi);
                if (proc != null)
                {
                    var errSb = new StringBuilder();
                    proc.OutputDataReceived += (_, __) => { };
                    proc.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) lock (errSb) errSb.AppendLine(e.Data); };
                    proc.EnableRaisingEvents = true;
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.Exited += (_, __) =>
                    {
                        int exitCode = proc.ExitCode;
                        string err;
                        lock (errSb) err = errSb.ToString();
                        proc.Dispose();

                        if (exitCode == 0 && File.Exists(outputMp4Path))
                        {
                            try { onSuccess?.Invoke(); } catch (Exception ex) { Debug.LogWarning("[DevFootage] Index append error: " + ex.Message); }
                        }
                        else
                        {
                            Debug.LogWarning($"[DevFootage] ffmpeg exited with code {exitCode} for {outputMp4Path}: {err}");
                        }

                        TryDeleteDir(frameDir);
                        TryDeleteDir(extraCleanupDir);
                        lock (_procLock) { _pendingEncodeCount = Math.Max(0, _pendingEncodeCount - 1); }
                    };
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DevFootage] Could not launch ffmpeg ({ex.Message}). Frames preserved in {frameDir}");
            }

            lock (_procLock) { _pendingEncodeCount = Math.Max(0, _pendingEncodeCount - 1); }
        }

        public string BuildUniqueFilePath(string subfolder, string desiredFilename)
        {
            string dir = Path.Combine(GetRepoRoot(), "DevelopmentFootage", subfolder);
            Directory.CreateDirectory(dir);
            string candidate = Path.Combine(dir, desiredFilename);
            if (!File.Exists(candidate)) return candidate;

            string stem = Path.GetFileNameWithoutExtension(desiredFilename);
            string ext = Path.GetExtension(desiredFilename);
            int suffix = 2;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(dir, $"{stem}_v{suffix}{ext}");
                suffix++;
            }
            return candidate;
        }

        public void AppendIndexRow(
            string absoluteFilePath,
            string category,
            string status,
            string description,
            string expectedBehavior = "",
            string actualBehavior = "",
            string cause = "",
            string relatedFiles = "",
            string relatedScenario = "Live PlayMode / Automated Hook",
            string resolved = "Pending",
            string relatedBeforeAfter = "",
            string durationText = "N/A (Still)",
            string resolutionText = "",
            string frameRateText = "N/A (Still)",
            string storytellingRelevance = "Captured via hardened Echoverse footage preservation workflow.")
        {
            lock (_indexLock)
            {
                string repoRoot = GetRepoRoot();
                string devDir = Path.Combine(repoRoot, "DevelopmentFootage");
                Directory.CreateDirectory(devDir);
                string csvPath = Path.Combine(devDir, "FOOTAGE_INDEX.csv");
                string mdPath = Path.Combine(devDir, "FOOTAGE_INDEX.md");

                string relPath = MakeRelativePath(repoRoot, absoluteFilePath);
                string fileName = Path.GetFileName(absoluteFilePath);
                string branch = GetGitBranch();
                string commit = GetGitCommitShort();
                // Encoding can finish after another capture or a new commit.
                var suffix = System.Text.RegularExpressions.Regex.Match(fileName,
                    @"_([a-f0-9]{7,40})(?:_\d+)?\.[^.]+$");
                if (suffix.Success) commit = suffix.Groups[1].Value;
                string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

                int maxId = 0;
                int originalCount = 0;
                int reproducedCount = 0;

                if (File.Exists(csvPath))
                {
                    foreach (string line in File.ReadAllLines(csvPath, Encoding.UTF8))
                    {
                        if (line.StartsWith("DF-", StringComparison.Ordinal))
                        {
                            int comma = line.IndexOf(',');
                            if (comma > 3 && int.TryParse(line.Substring(3, comma - 3), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
                            {
                                if (num > maxId) maxId = num;
                            }
                            if (line.IndexOf(",ORIGINAL,", StringComparison.OrdinalIgnoreCase) >= 0) originalCount++;
                            else if (line.IndexOf(",REPRODUCED,", StringComparison.OrdinalIgnoreCase) >= 0) reproducedCount++;
                        }
                    }
                }
                else
                {
                    File.WriteAllText(csvPath,
                        "UniqueID,Filename,FilePath,DateTime,DevelopmentStage,GitBranch,GitCommit,Category,Status,Description,ExpectedBehavior,ActualBehavior,Cause,RelatedFiles,RelatedTestOrScenario,Resolved,RelatedBeforeAfter,Duration,Resolution,FrameRate,StorytellingRelevance\n",
                        new UTF8Encoding(false));
                }

                string normStatus = string.Equals(status, "REPRODUCED", StringComparison.OrdinalIgnoreCase) ? "REPRODUCED" : "ORIGINAL";
                if (normStatus == "REPRODUCED") reproducedCount++;
                else originalCount++;
                int totalCount = originalCount + reproducedCount;

                string uid = $"DF-{maxId + 1:000}";
                const string stageLabel = "Stage 4+ - Active Development";
                string[] fields =
                {
                    uid, fileName, relPath, nowStr, stageLabel, branch, commit, category, normStatus,
                    description, expectedBehavior, actualBehavior, cause, relatedFiles, relatedScenario,
                    resolved, relatedBeforeAfter, durationText, resolutionText, frameRateText, storytellingRelevance
                };

                var sb = new StringBuilder();
                for (int i = 0; i < fields.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(CsvEscape(fields[i] ?? string.Empty));
                }
                sb.Append('\n');
                File.AppendAllText(csvPath, sb.ToString(), new UTF8Encoding(false));

                SyncMarkdownIndex(mdPath, uid, fileName, category, normStatus, resolutionText, durationText, frameRateText, commit, stageLabel, resolved, description, totalCount, originalCount, reproducedCount);
            }
        }

        private static void SyncMarkdownIndex(
            string mdPath,
            string uid,
            string fileName,
            string category,
            string status,
            string resolution,
            string duration,
            string frameRate,
            string commit,
            string stage,
            string resolved,
            string description,
            int totalCount,
            int originalCount,
            int reproducedCount)
        {
            string safeDesc = (description ?? string.Empty).Replace("|", "/").Replace("\r", " ").Replace("\n", " ");
            string newRow = $"| `{uid}` | `{fileName}` | {category} | **{status}** | `{resolution}` | `{duration}` / `{frameRate}` | `{commit}` | {stage} | {resolved} | {safeDesc} |";

            if (!File.Exists(mdPath))
            {
                var init = new StringBuilder();
                init.AppendLine("# Echoverse — Development Footage Archive Index\n");
                init.AppendLine($"Total Indexed Items: **{totalCount}** (`{originalCount}` **ORIGINAL**, `{reproducedCount}` **REPRODUCED**)\n");
                init.AppendLine("| ID | Filename | Category | Status | Resolution | Duration / FPS | Commit | Stage | Resolved | Story / Description |");
                init.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
                init.AppendLine(newRow);
                File.WriteAllText(mdPath, init.ToString(), new UTF8Encoding(false));
                return;
            }

            string text = File.ReadAllText(mdPath, Encoding.UTF8);
            text = Regex.Replace(
                text,
                @"Total Indexed Items:\s*\*\*\d+\*\*\s*\(`\d+`\s*\*\*ORIGINAL\*\*,\s*`\d+`\s*\*\*REPRODUCED\*\*\)",
                $"Total Indexed Items: **{totalCount}** (`{originalCount}` **ORIGINAL**, `{reproducedCount}` **REPRODUCED**)");

            text = text.TrimEnd('\r', '\n') + "\n" + newRow + "\n";
            File.WriteAllText(mdPath, text, new UTF8Encoding(false));
        }

        private static string ResolveRepoRoot()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!Directory.Exists(Path.Combine(root, "Assets")))
            {
                string upTwo = Path.GetFullPath(Path.Combine(root, "..", ".."));
                if (Directory.Exists(Path.Combine(upTwo, "Assets")))
                    return upTwo;
            }
            return root;
        }

        private string GetRepoRoot() => string.IsNullOrEmpty(_repoRootCache) ? (_repoRootCache = ResolveRepoRoot()) : _repoRootCache;
        private string CaptureRevision()
        {
            _gitBranchCache = RunGitShort("rev-parse --abbrev-ref HEAD", "unknown");
            _gitCommitCache = RunGitShort("rev-parse --short HEAD", "nogit");
            return _gitCommitCache;
        }

        private string GetGitBranch() => string.IsNullOrEmpty(_gitBranchCache) ? (_gitBranchCache = RunGitShort("rev-parse --abbrev-ref HEAD", "unknown")) : _gitBranchCache;
        private string GetGitCommitShort() => string.IsNullOrEmpty(_gitCommitCache) ? (_gitCommitCache = RunGitShort("rev-parse --short HEAD", "nogit")) : _gitCommitCache;

        private string RunGitShort(string arguments, string fallback)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = GetRepoRoot(),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return fallback;
                    string output = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(1500);
                    return string.IsNullOrEmpty(output) ? fallback : output;
                }
            }
            catch { return fallback; }
        }

        private static string CategoryToSubfolder(string category)
        {
            switch ((category ?? string.Empty).ToUpperInvariant())
            {
                case "BLOOPER": return "01_Bloopers";
                case "VISUAL": return "02_VisualBugs";
                case "PHYSICS": return "03_PhysicsFails";
                case "ANIMATION": return "04_AnimationFails";
                case "EXPERIMENT": return "05_FailedExperiments";
                case "BTS": return "06_BehindTheScenes";
                case "SUCCESS": return "07_FirstSuccesses";
                case "BEFOREAFTER": return "08_BeforeAfter";
                case "TIMELAPSE": return "09_Timelapses";
                case "GAMEPLAY": return "09_RawGameplay";
                default: return "06_BehindTheScenes";
            }
        }

        private static string SanitizeToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Clip";
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "Clip";
        }

        private static string MakeRelativePath(string root, string target)
        {
            string normRoot = root.Replace('\\', '/').TrimEnd('/') + "/";
            string normTarget = target.Replace('\\', '/');
            if (normTarget.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase))
                return normTarget.Substring(normRoot.Length);
            return normTarget;
        }

        private static string CsvEscape(string s) =>
            s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

        private static void TryDeleteDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
