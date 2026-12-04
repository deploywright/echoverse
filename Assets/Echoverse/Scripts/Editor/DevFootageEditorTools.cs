using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Echoverse.Tools;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Echoverse.EditorTools
{
    /// <summary>
    /// Editor menu commands & non-destructive archive verifier for Echoverse DevelopmentFootage/.
    /// Supports the Capture-Before-Fix workflow directly from the Unity top menu bar.
    /// </summary>
    public static class DevFootageEditorTools
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string ArchiveRoot => Path.Combine(RepoRoot, "DevelopmentFootage");
        private static string IndexCsvPath => Path.Combine(ArchiveRoot, "FOOTAGE_INDEX.csv");

        [MenuItem("Echoverse/Dev Footage/Capture Bug Before Fix (Game View PNG)", false, 100)]
        public static void CaptureBugBeforeFix()
        {
            CaptureGameViewStill("01_Bloopers", "BLOOPER", "PreFixBugCapture",
                "Capture-Before-Fix preserved bug screenshot from Unity Editor.");
        }

        [MenuItem("Echoverse/Dev Footage/Capture Fix After Verification (Game View PNG)", false, 101)]
        public static void CaptureFixAfterVerification()
        {
            CaptureGameViewStill("08_BeforeAfter", "BEFOREAFTER", "PostFixVerifiedCapture",
                "Verified post-fix after screenshot from Unity Editor.");
        }

        [MenuItem("Echoverse/Dev Footage/Toggle Continuous PlayMode Recording [F8]", false, 120)]
        public static void ToggleContinuousRecordingMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[DevFootage] Enter PlayMode first (or press F8 while playing) to start continuous recording.");
                return;
            }
            DevFootageRecorder.EnsureInstance().ToggleContinuousRecording("BTS", "EditorMenuSession");
        }

        [MenuItem("Echoverse/Dev Footage/Start Rolling 15s Buffer (PlayMode)", false, 121)]
        public static void StartRollingBufferMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[DevFootage] Enter PlayMode first to start the 15s rolling buffer.");
                return;
            }
            DevFootageRecorder.EnsureInstance().StartRollingBuffer();
        }

        [MenuItem("Echoverse/Dev Footage/Save Last 15s Rolling Buffer Clip [F9]", false, 122)]
        public static void SaveRollingBufferMenu()
        {
            if (!Application.isPlaying || DevFootageRecorder.Instance == null)
            {
                Debug.LogWarning("[DevFootage] Start the rolling buffer in PlayMode first (or press F9 twice while playing).");
                return;
            }
            DevFootageRecorder.Instance.SaveRollingBufferClip("BLOOPER", "MenuRollingHighlight");
        }

        [MenuItem("Echoverse/Dev Footage/Open DevelopmentFootage Archive", false, 140)]
        public static void OpenArchiveFolder()
        {
            Directory.CreateDirectory(ArchiveRoot);
            EditorUtility.RevealInFinder(ArchiveRoot);
        }

        [MenuItem("Echoverse/Dev Footage/Verify Archive Integrity", false, 141)]
        public static void VerifyArchiveIntegrityMenu()
        {
            string summary = VerifyArchiveIntegrity();
            Debug.Log(summary);
        }

        /// <summary>
        /// Verifies that every entry in DevelopmentFootage/FOOTAGE_INDEX.csv resolves to an existing
        /// non-empty file on disk and returns a machine/human-readable summary.
        /// </summary>
        public static string VerifyArchiveIntegrity()
        {
            if (!File.Exists(IndexCsvPath))
            {
                return "ARCHIVE_ERROR: Missing FOOTAGE_INDEX.csv";
            }

            string csvText = File.ReadAllText(IndexCsvPath, Encoding.UTF8);
            List<List<string>> rows = ParseCsv(csvText);
            if (rows.Count <= 1)
            {
                return "ARCHIVE_ERROR: FOOTAGE_INDEX.csv contains no data rows";
            }

            int total = 0;
            int missing = 0;
            int originals = 0;
            int reproduced = 0;
            var missingPaths = new List<string>();
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i < rows.Count; i++)
            {
                List<string> row = rows[i];
                if (row.Count < 9) continue;
                total++;

                string relPath = row[2].Trim();
                string status = row[8].Trim();
                if (string.Equals(status, "ORIGINAL", StringComparison.OrdinalIgnoreCase)) originals++;
                else if (string.Equals(status, "REPRODUCED", StringComparison.OrdinalIgnoreCase)) reproduced++;

                uniquePaths.Add(relPath);
                string fullPath = Path.Combine(RepoRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath) || new FileInfo(fullPath).Length == 0)
                {
                    missing++;
                    missingPaths.Add(relPath);
                }
            }

            return $"ARCHIVE_VERIFIED: indexed={total}, uniqueFiles={uniquePaths.Count}, originals={originals}, reproduced={reproduced}, missing={missing}" +
                   (missingPaths.Count > 0 ? $", missingList=[{string.Join(", ", missingPaths)}]" : string.Empty);
        }

        private static string CaptureGameViewStill(string subfolder, string category, string shortDesc, string description)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string commit = GetGitCommitShort();
            string dir = Path.Combine(ArchiveRoot, subfolder);
            Directory.CreateDirectory(dir);

            string fileName = $"{stamp}_{category}_ORIGINAL_{shortDesc}_{commit}.png";
            string fullPath = Path.Combine(dir, fileName);
            int suffix = 2;
            while (File.Exists(fullPath))
            {
                fileName = $"{stamp}_{category}_ORIGINAL_{shortDesc}_v{suffix}_{commit}.png";
                fullPath = Path.Combine(dir, fileName);
                suffix++;
            }

            if (Application.isPlaying)
            {
                return DevFootageRecorder.EnsureInstance().CaptureInstantScreenshot(subfolder, category, shortDesc, description);
            }

            Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogWarning("[DevFootage] No camera found in scene to capture EditMode screenshot.");
                return string.Empty;
            }

            const int w = 1920;
            const int h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false, false);
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rt);
            }

            DevFootageRecorder temp = DevFootageRecorder.EnsureInstance();
            temp.AppendIndexRow(fullPath, category, "ORIGINAL", description,
                durationText: "N/A (Still)", resolutionText: $"{w}x{h}", frameRateText: "N/A (Still)");
            UnityEngine.Object.DestroyImmediate(temp.gameObject);

            Debug.Log($"[DevFootage] Saved EditMode camera capture -> {fullPath}");
            return fullPath;
        }

        private static string GetGitCommitShort()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "rev-parse --short HEAD",
                    WorkingDirectory = RepoRoot,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "nogit";
                    string s = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(1500);
                    return string.IsNullOrEmpty(s) ? "nogit" : s;
                }
            }
            catch
            {
                return "nogit";
            }
        }

        private static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        row.Add(field.ToString());
                        field.Clear();
                    }
                    else if (c == '\r')
                    {
                        continue;
                    }
                    else if (c == '\n')
                    {
                        row.Add(field.ToString());
                        field.Clear();
                        if (row.Count > 1 || (row.Count == 1 && !string.IsNullOrEmpty(row[0])))
                        {
                            rows.Add(row);
                        }
                        row = new List<string>();
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
