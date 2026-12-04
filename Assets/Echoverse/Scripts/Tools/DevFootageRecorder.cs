using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Echoverse.Tools
{
    /// <summary>
    /// Lightweight, opt-in runtime footage preservation utility for Echoverse.
    /// Zero allocation when idle: activates capture/rolling ring-buffer only when toggled via
    /// hotkeys ([F8] continuous clip, [F9] save rolling 15s buffer, [F10] instant bug screenshot)
    /// or Echoverse/Dev Footage menu commands.
    /// Never overwrites existing files in DevelopmentFootage/.
    /// </summary>
    public sealed class DevFootageRecorder : MonoBehaviour
    {
        public static DevFootageRecorder Instance { get; private set; }

        [Header("Hotkeys (Unity InputSystem Keyboard)")]
        public bool enableHotkeys = true;

        [Header("Capture Settings")]
        public int targetFps = 30;
        public float rollingBufferSeconds = 15f;
        public int maxBufferedFrames = 450;

        public bool IsContinuousRecording { get; private set; }
        public bool IsRollingBufferActive { get; private set; }
        public string LastSavedPath { get; private set; } = string.Empty;

        private readonly Queue<string> _rollingFramePaths = new Queue<string>();
        private string _rollingSessionDir = string.Empty;
        private string _continuousSessionDir = string.Empty;
        private int _continuousFrameIndex;
        private int _rollingFrameIndex;
        private float _frameTimer;
        private Texture2D _readbackTex;
        private int _texWidth;
        private int _texHeight;
        private string _gitBranchCache;
        private string _gitCommitCache;

        private static bool IsAutomatedTestOrBatch()
        {
            if (Application.isBatchMode)
            {
                return true;
            }
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-runTests", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (IsAutomatedTestOrBatch())
            {
                return;
            }
            EnsureInstance();
        }

        public static DevFootageRecorder EnsureInstance()
        {
            if (Instance != null)
            {
                return Instance;
            }

            var existing = FindFirstObjectByType<DevFootageRecorder>();
            if (existing != null)
            {
                Instance = existing;
                DontDestroyOnLoad(existing.gameObject);
                return existing;
            }

            var go = new GameObject("Echoverse_DevFootageRecorder");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DevFootageRecorder>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (_readbackTex != null)
            {
                Destroy(_readbackTex);
                _readbackTex = null;
            }
        }

        private void Update()
        {
            if (enableHotkeys && Keyboard.current != null)
            {
                if (Keyboard.current.f8Key.wasPressedThisFrame)
                {
                    ToggleContinuousRecording("BTS", "ContinuousSession");
                }
                else if (Keyboard.current.f9Key.wasPressedThisFrame)
                {
                    if (!IsRollingBufferActive)
                    {
                        StartRollingBuffer();
                    }
                    else
                    {
                        SaveRollingBufferClip("BLOOPER", "RollingHighlight");
                    }
                }
                else if (Keyboard.current.f10Key.wasPressedThisFrame)
                {
                    CaptureInstantScreenshot("01_Bloopers", "BLOOPER", "InstantBugCapture",
                        "Instant manual F10 capture during PlayMode.");
                }
            }

            if (!IsContinuousRecording && !IsRollingBufferActive)
            {
                return;
            }

            float interval = 1f / Mathf.Max(10, targetFps);
            _frameTimer += Time.unscaledDeltaTime;
            if (_frameTimer >= interval)
            {
                _frameTimer -= interval;
                StartCoroutine(CaptureFrameAtEndOfFrame());
            }
        }

        public void StartRollingBuffer()
        {
            if (IsRollingBufferActive) return;

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            _rollingSessionDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "rolling_" + stamp);
            Directory.CreateDirectory(_rollingSessionDir);
            _rollingFramePaths.Clear();
            _rollingFrameIndex = 0;
            _frameTimer = 0f;
            IsRollingBufferActive = true;
            Debug.Log($"[DevFootage] Rolling {rollingBufferSeconds:0}s buffer started -> {_rollingSessionDir} (Press F9 to save clip).");
        }

        public void StopRollingBuffer()
        {
            IsRollingBufferActive = false;
            ClearRollingFiles();
        }

        public string SaveRollingBufferClip(string category = "BLOOPER", string shortDesc = "RollingHighlight")
        {
            if (_rollingFramePaths.Count < 6)
            {
                Debug.LogWarning("[DevFootage] Rolling buffer has too few frames yet to export an MP4 clip.");
                return string.Empty;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string exportDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "export_" + stamp);
            Directory.CreateDirectory(exportDir);

            int idx = 0;
            foreach (string src in _rollingFramePaths)
            {
                if (File.Exists(src))
                {
                    string dst = Path.Combine(exportDir, $"frame_{idx:0000}.png");
                    File.Copy(src, dst, true);
                    idx++;
                }
            }

            string subfolder = CategoryToSubfolder(category);
            string commit = GetGitCommitShort();
            string outPath = BuildUniqueFilePath(subfolder, $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.mp4");
            float durationSec = idx / (float)Mathf.Max(10, targetFps);

            EncodeFramesToMp4Async(exportDir, outPath, Mathf.Max(10, targetFps), () =>
            {
                AppendIndexRow(
                    outPath,
                    category,
                    "ORIGINAL",
                    $"Rolling {durationSec:0.0}s PlayMode buffer clip ({shortDesc}).",
                    durationText: $"{durationSec:0.0}s",
                    resolutionText: $"{Screen.width}x{Screen.height}",
                    frameRateText: $"{Mathf.Max(10, targetFps)} fps");
            });

            LastSavedPath = outPath;
            Debug.Log($"[DevFootage] Exporting {idx} rolling frames ({durationSec:0.1}s) -> {outPath}");
            return outPath;
        }

        public void ToggleContinuousRecording(string category = "BTS", string shortDesc = "ContinuousSession")
        {
            if (!IsContinuousRecording)
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                _continuousSessionDir = Path.Combine(GetRepoRoot(), "Temp", "DevFootageBuffer", "continuous_" + stamp);
                Directory.CreateDirectory(_continuousSessionDir);
                _continuousFrameIndex = 0;
                _frameTimer = 0f;
                IsContinuousRecording = true;
                Debug.Log($"[DevFootage] Continuous recording STARTED -> {_continuousSessionDir} (Press F8 again to stop & save MP4).");
            }
            else
            {
                IsContinuousRecording = false;
                if (_continuousFrameIndex < 6)
                {
                    Debug.LogWarning("[DevFootage] Continuous session stopped with fewer than 6 frames; discarding temp directory.");
                    TryDeleteDir(_continuousSessionDir);
                    return;
                }

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string subfolder = CategoryToSubfolder(category);
                string commit = GetGitCommitShort();
                string outPath = BuildUniqueFilePath(subfolder, $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.mp4");
                string sessionCopy = _continuousSessionDir;
                int capturedFrames = _continuousFrameIndex;
                float durationSec = capturedFrames / (float)Mathf.Max(10, targetFps);

                EncodeFramesToMp4Async(sessionCopy, outPath, Mathf.Max(10, targetFps), () =>
                {
                    AppendIndexRow(
                        outPath,
                        category,
                        "ORIGINAL",
                        $"Continuous PlayMode recording ({shortDesc}).",
                        durationText: $"{durationSec:0.0}s",
                        resolutionText: $"{Screen.width}x{Screen.height}",
                        frameRateText: $"{Mathf.Max(10, targetFps)} fps");
                });

                LastSavedPath = outPath;
                Debug.Log($"[DevFootage] Continuous recording STOPPED. Encoding {capturedFrames} frames -> {outPath}");
            }
        }

        public string CaptureInstantScreenshot(string subfolder, string category, string shortDesc, string description, string relatedAfter = "")
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string commit = GetGitCommitShort();
            string fileName = $"{stamp}_{SanitizeToken(category)}_ORIGINAL_{SanitizeToken(shortDesc)}_{commit}.png";
            string fullPath = BuildUniqueFilePath(subfolder, fileName);
            ScreenCapture.CaptureScreenshot(fullPath);

            AppendIndexRow(
                fullPath,
                category,
                "ORIGINAL",
                description,
                relatedBeforeAfter: relatedAfter,
                durationText: "N/A (Still)",
                resolutionText: $"{Screen.width}x{Screen.height}",
                frameRateText: "N/A (Still)");

            LastSavedPath = fullPath;
            Debug.Log($"[DevFootage] Saved immutable screenshot -> {fullPath}");
            return fullPath;
        }

        private IEnumerator CaptureFrameAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();

            int w = Mathf.Max(2, Screen.width);
            int h = Mathf.Max(2, Screen.height);
            if (_readbackTex == null || _texWidth != w || _texHeight != h)
            {
                if (_readbackTex != null) Destroy(_readbackTex);
                _readbackTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                _texWidth = w;
                _texHeight = h;
            }

            _readbackTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            _readbackTex.Apply(false, false);
            byte[] png = _readbackTex.EncodeToPNG();

            if (IsContinuousRecording && !string.IsNullOrEmpty(_continuousSessionDir))
            {
                string frameFile = Path.Combine(_continuousSessionDir, $"frame_{_continuousFrameIndex:0000}.png");
                File.WriteAllBytes(frameFile, png);
                _continuousFrameIndex++;
            }

            if (IsRollingBufferActive && !string.IsNullOrEmpty(_rollingSessionDir))
            {
                string frameFile = Path.Combine(_rollingSessionDir, $"frame_{_rollingFrameIndex:00000}.png");
                File.WriteAllBytes(frameFile, png);
                _rollingFrameIndex++;
                _rollingFramePaths.Enqueue(frameFile);

                int limit = Mathf.Clamp(Mathf.RoundToInt(rollingBufferSeconds * targetFps), 30, maxBufferedFrames);
                while (_rollingFramePaths.Count > limit)
                {
                    string oldest = _rollingFramePaths.Dequeue();
                    if (File.Exists(oldest))
                    {
                        try { File.Delete(oldest); } catch { }
                    }
                }
            }
        }

        private void ClearRollingFiles()
        {
            while (_rollingFramePaths.Count > 0)
            {
                string p = _rollingFramePaths.Dequeue();
                if (File.Exists(p))
                {
                    try { File.Delete(p); } catch { }
                }
            }
            TryDeleteDir(_rollingSessionDir);
        }

        private void EncodeFramesToMp4Async(string frameDir, string outputMp4Path, int fps, Action onSuccess)
        {
            string pattern = Path.Combine(frameDir, "frame_%04d.png").Replace('\\', '/');
            string outNorm = outputMp4Path.Replace('\\', '/');
            string args = $"-y -framerate {fps} -i \"{pattern}\" -vf \"scale=trunc(iw/2)*2:trunc(ih/2)*2\" -c:v libx264 -pix_fmt yuv420p -crf 20 -preset veryfast \"{outNorm}\"";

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
                    proc.EnableRaisingEvents = true;
                    proc.Exited += (_, __) =>
                    {
                        int exitCode = proc.ExitCode;
                        proc.Dispose();
                        if (exitCode == 0 && File.Exists(outputMp4Path))
                        {
                            try { onSuccess?.Invoke(); } catch (Exception ex) { Debug.LogWarning("[DevFootage] Index append error: " + ex.Message); }
                        }
                        else
                        {
                            Debug.LogWarning($"[DevFootage] ffmpeg exited with code {exitCode} for {outputMp4Path}");
                        }
                        TryDeleteDir(frameDir);
                    };
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DevFootage] Could not launch ffmpeg ({ex.Message}). Frames preserved in {frameDir}");
            }
        }

        public string BuildUniqueFilePath(string subfolder, string desiredFilename)
        {
            string dir = Path.Combine(GetRepoRoot(), "DevelopmentFootage", subfolder);
            Directory.CreateDirectory(dir);
            string candidate = Path.Combine(dir, desiredFilename);
            if (!File.Exists(candidate))
            {
                return candidate;
            }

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
            string relatedScenario = "Manual / PlayMode Capture",
            string resolved = "Pending",
            string relatedBeforeAfter = "",
            string durationText = "N/A (Still)",
            string resolutionText = "",
            string frameRateText = "N/A (Still)",
            string storytellingRelevance = "Captured during live development for Echoverse devlog.")
        {
            string repoRoot = GetRepoRoot();
            string csvPath = Path.Combine(repoRoot, "DevelopmentFootage", "FOOTAGE_INDEX.csv");
            string relPath = MakeRelativePath(repoRoot, absoluteFilePath);
            string fileName = Path.GetFileName(absoluteFilePath);
            string branch = GetGitBranch();
            string commit = GetGitCommitShort();
            string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            int maxId = 0;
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
                    }
                }
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(csvPath));
                File.WriteAllText(csvPath,
                    "UniqueID,Filename,FilePath,DateTime,DevelopmentStage,GitBranch,GitCommit,Category,Status,Description,ExpectedBehavior,ActualBehavior,Cause,RelatedFiles,RelatedTestOrScenario,Resolved,RelatedBeforeAfter,Duration,Resolution,FrameRate,StorytellingRelevance\n",
                    new UTF8Encoding(false));
            }

            string uid = $"DF-{maxId + 1:000}";
            string[] fields =
            {
                uid,
                fileName,
                relPath,
                nowStr,
                "Stage 4+ - Active Development",
                branch,
                commit,
                category,
                status,
                description,
                expectedBehavior,
                actualBehavior,
                cause,
                relatedFiles,
                relatedScenario,
                resolved,
                relatedBeforeAfter,
                durationText,
                resolutionText,
                frameRateText,
                storytellingRelevance
            };

            var sb = new StringBuilder();
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(CsvEscape(fields[i] ?? string.Empty));
            }
            sb.Append('\n');
            File.AppendAllText(csvPath, sb.ToString(), new UTF8Encoding(false));
        }

        private string GetRepoRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        private string GetGitBranch()
        {
            if (!string.IsNullOrEmpty(_gitBranchCache)) return _gitBranchCache;
            _gitBranchCache = RunGitShort("rev-parse --abbrev-ref HEAD", "unknown");
            return _gitBranchCache;
        }

        private string GetGitCommitShort()
        {
            if (!string.IsNullOrEmpty(_gitCommitCache)) return _gitCommitCache;
            _gitCommitCache = RunGitShort("rev-parse --short HEAD", "nogit");
            return _gitCommitCache;
        }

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
            catch
            {
                return fallback;
            }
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
                default: return "06_BehindTheScenes";
            }
        }

        private static string SanitizeToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Clip";
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                {
                    sb.Append(c);
                }
            }
            return sb.Length > 0 ? sb.ToString() : "Clip";
        }

        private static string MakeRelativePath(string root, string target)
        {
            string normRoot = root.Replace('\\', '/').TrimEnd('/') + "/";
            string normTarget = target.Replace('\\', '/');
            if (normTarget.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase))
            {
                return normTarget.Substring(normRoot.Length);
            }
            return normTarget;
        }

        private static string CsvEscape(string s)
        {
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
            {
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            }
            return s;
        }

        private static void TryDeleteDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
