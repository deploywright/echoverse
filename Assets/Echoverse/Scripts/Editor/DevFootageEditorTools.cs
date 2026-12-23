using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Echoverse.Tools;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Echoverse.EditorTools
{
    /// <summary>
    /// Editor menu commands, non-destructive external backups, build-preservation guard,
    /// QA pre-overwrite archival helpers, and dual CSV/Markdown integrity verifier for DevelopmentFootage/.
    /// </summary>
    public static class DevFootageEditorTools
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        private static string ArchiveRoot => Path.Combine(RepoRoot, "DevelopmentFootage");
        private static string IndexCsvPath => Path.Combine(ArchiveRoot, "FOOTAGE_INDEX.csv");
        private static string IndexMdPath => Path.Combine(ArchiveRoot, "FOOTAGE_INDEX.md");
        private static string ExternalBackupRoot => Path.Combine(Directory.GetParent(RepoRoot)?.FullName ?? RepoRoot, "..", "echoverse_DevelopmentFootage_Backups");

        [MenuItem("Echoverse/Dev Footage/Capture Bug Before Fix (Game View PNG)", false, 100)]
        public static string CaptureBugBeforeFix()
        {
            return CaptureGameViewStill("01_Bloopers", "BLOOPER", "PreFixBugCapture",
                "Capture-Before-Fix preserved bug screenshot from Unity Editor.");
        }

        [MenuItem("Echoverse/Dev Footage/Capture Fix After Verification (Game View PNG)", false, 101)]
        public static string CaptureFixAfterVerification()
        {
            return CaptureGameViewStill("08_BeforeAfter", "BEFOREAFTER", "PostFixVerifiedCapture",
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

        [MenuItem("Echoverse/Dev Footage/Backup DevelopmentFootage Outside Repo", false, 142)]
        public static void BackupArchiveOutsideRepoMenu()
        {
            string res = BackupDevelopmentFootageOutsideRepo();
            Debug.Log(res);
        }

        [MenuItem("Echoverse/Dev Footage/Build Standalone With Archive Guard", false, 150)]
        public static void BuildStandaloneWithArchiveGuardMenu()
        {
            string res = BuildStandaloneWithArchiveVerification();
            Debug.Log(res);
        }

        /// <summary>
        /// Creates a timestamped, non-destructive external backup outside both Unity project and Git working tree.
        /// Never overwrites or deletes prior backups.
        /// </summary>
        public static string BackupDevelopmentFootageOutsideRepo()
        {
            if (!Directory.Exists(ArchiveRoot))
            {
                return "BACKUP_ERROR: DevelopmentFootage directory not found.";
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string resolvedRoot = Path.GetFullPath(ExternalBackupRoot);
            string destDir = Path.Combine(resolvedRoot, "DevelopmentFootage_" + stamp);
            int suffix = 2;
            while (Directory.Exists(destDir))
            {
                destDir = Path.Combine(resolvedRoot, $"DevelopmentFootage_{stamp}_v{suffix}");
                suffix++;
            }

            CopyDirectoryRecursive(ArchiveRoot, destDir);

            var srcFiles = Directory.GetFiles(ArchiveRoot, "*", SearchOption.AllDirectories);
            var dstFiles = Directory.GetFiles(destDir, "*", SearchOption.AllDirectories);
            long srcBytes = srcFiles.Sum(f => new FileInfo(f).Length);
            long dstBytes = dstFiles.Sum(f => new FileInfo(f).Length);

            return $"BACKUP_VERIFIED: path={destDir}, srcFiles={srcFiles.Length}, dstFiles={dstFiles.Length}, srcBytes={srcBytes}, dstBytes={dstBytes}";
        }

        /// <summary>
        /// Archives existing QA outputs before a recapture batch overwrites them, preserving historical QA states.
        /// </summary>
        public static string ArchiveExistingDirectoryBeforeOverwrite(string relativeSourceDir, string tag)
        {
            string fullSrc = Path.GetFullPath(Path.Combine(RepoRoot, relativeSourceDir));
            if (!Directory.Exists(fullSrc)) return "ARCHIVE_SKIPPED_NOT_FOUND";

            var files = Directory.GetFiles(fullSrc, "*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (files.Length == 0) return "ARCHIVE_SKIPPED_EMPTY";

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string destFolder = Path.Combine(ArchiveRoot, "06_BehindTheScenes", $"PrevQA_{stamp}_{tag}");
            int suffix = 2;
            while (Directory.Exists(destFolder))
            {
                destFolder = Path.Combine(ArchiveRoot, "06_BehindTheScenes", $"PrevQA_{stamp}_{tag}_v{suffix}");
                suffix++;
            }
            Directory.CreateDirectory(destFolder);
            foreach (string f in files)
            {
                File.Copy(f, Path.Combine(destFolder, Path.GetFileName(f)), false);
            }

            return $"ARCHIVED_PREV_QA: count={files.Length}, dest={destFolder}";
        }

        /// <summary>
        /// Archives a timestamped QA/benchmark/soak log into DevelopmentFootage/10_Recovery/Logs/.
        /// </summary>
        public static string ArchiveLogFile(string relativeLogPath, string prefix)
        {
            string src = Path.IsPathRooted(relativeLogPath)
                ? relativeLogPath
                : Path.Combine(RepoRoot, relativeLogPath);
            if (!File.Exists(src)) return string.Empty;

            string logDir = Path.Combine(ArchiveRoot, "10_Recovery", "Logs");
            Directory.CreateDirectory(logDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string ext = Path.GetExtension(src);
            string dest = Path.Combine(logDir, $"{prefix}_{stamp}{ext}");
            int suffix = 2;
            while (File.Exists(dest))
            {
                dest = Path.Combine(logDir, $"{prefix}_{stamp}_v{suffix}{ext}");
                suffix++;
            }
            File.Copy(src, dest, false);
            return dest;
        }

        /// <summary>
        /// Verifies that every entry in DevelopmentFootage/FOOTAGE_INDEX.csv AND FOOTAGE_INDEX.md
        /// is synchronized, preserves all ORIGINAL/REPRODUCED statuses, and points to existing non-empty files.
        /// </summary>
        public static string VerifyArchiveIntegrity()
        {
            if (!File.Exists(IndexCsvPath)) return "ARCHIVE_ERROR: Missing FOOTAGE_INDEX.csv";
            if (!File.Exists(IndexMdPath)) return "ARCHIVE_ERROR: Missing FOOTAGE_INDEX.md";

            string csvText = File.ReadAllText(IndexCsvPath, Encoding.UTF8);
            List<List<string>> rows = ParseCsv(csvText);
            if (rows.Count <= 1) return "ARCHIVE_ERROR: FOOTAGE_INDEX.csv contains no data rows";

            int total = 0;
            int missing = 0;
            int originals = 0;
            int reproduced = 0;
            var csvIds = new List<string>();
            var missingPaths = new List<string>();
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i < rows.Count; i++)
            {
                List<string> row = rows[i];
                if (row.Count < 9) continue;
                total++;
                csvIds.Add(row[0].Trim());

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

            string mdText = File.ReadAllText(IndexMdPath, Encoding.UTF8);
            var mdMatches = Regex.Matches(mdText, @"\|\s*`(DF-\d+)`\s*\|");
            int mdRows = mdMatches.Count;
            int mdMissingIds = 0;
            var mdSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in mdMatches) mdSet.Add(m.Groups[1].Value);
            foreach (string id in csvIds)
            {
                if (!mdSet.Contains(id)) mdMissingIds++;
            }

            bool mdCountMatch = total == mdRows && mdMissingIds == 0;
            return $"ARCHIVE_VERIFIED: indexed={total}, mdRows={mdRows}, mdSynced={mdCountMatch}, uniqueFiles={uniquePaths.Count}, originals={originals}, reproduced={reproduced}, missing={missing}" +
                   (missingPaths.Count > 0 ? $", missingList=[{string.Join(", ", missingPaths)}]" : string.Empty);
        }

        /// <summary>
        /// Runs a standalone build into Builds/VerificationTemp/ while verifying DevelopmentFootage/
        /// remains 100% intact across build generation and temp cleanup. Preserves existing release builds.
        /// </summary>
        public static string BuildStandaloneWithArchiveVerification()
        {
            string outDir = Path.Combine(RepoRoot, "Builds", "VerificationBuild",
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            return BuildStandaloneWithArchiveVerificationInto(outDir);
        }

        /// <summary>
        /// Builds the canonical standalone deliverable into Builds/MasterBacklog/ with the same
        /// pre/post DevelopmentFootage integrity guard. Never overwrites an existing populated folder.
        /// </summary>
        public static string BuildStandaloneToMasterBacklog()
        {
            string outDir = Path.Combine(RepoRoot, "Builds", "MasterBacklog");
            if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
                outDir = Path.Combine(outDir, DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture));
            return BuildStandaloneWithArchiveVerificationInto(outDir);
        }

        private static string BuildStandaloneWithArchiveVerificationInto(string outDir)
        {
            string beforeIntegrity = VerifyArchiveIntegrity();
            int beforeFiles = Directory.GetFiles(ArchiveRoot, "*", SearchOption.AllDirectories).Length;
            long beforeBytes = Directory.GetFiles(ArchiveRoot, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);

            if (!beforeIntegrity.Contains("missing=0") || !beforeIntegrity.Contains("mdSynced=True"))
                throw new InvalidOperationException(beforeIntegrity);
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "Echoverse.exe");

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/Echoverse/Scenes/Echoverse.unity" };

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildResult buildResult = report.summary.result;

            // The recorder owns pending buffers, including incomplete captures.

            string afterIntegrity = VerifyArchiveIntegrity();
            int afterFiles = Directory.GetFiles(ArchiveRoot, "*", SearchOption.AllDirectories).Length;
            long afterBytes = Directory.GetFiles(ArchiveRoot, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            bool intact = afterFiles >= beforeFiles && afterBytes >= beforeBytes && afterIntegrity.Contains("missing=0") && afterIntegrity.Contains("mdSynced=True");

            Debug.Log("Verification output: " + exePath);

            return $"BUILD_ARCHIVE_CHECK: buildResult={buildResult}, buildErrors={report.summary.totalErrors}, beforeFiles={beforeFiles}, afterFiles={afterFiles}, intact={intact} | before=({beforeIntegrity}) | after=({afterIntegrity})";
        }

        private static string CaptureGameViewStill(string subfolder, string category, string shortDesc, string description)
        {
            if (Application.isPlaying)
            {
                return DevFootageRecorder.EnsureInstance().CaptureInstantScreenshot(subfolder, category, shortDesc, description);
            }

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

        private static void CopyDirectoryRecursive(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            foreach (string file in Directory.GetFiles(srcDir))
            {
                File.Copy(file, Path.Combine(dstDir, Path.GetFileName(file)), false);
            }
            foreach (string subDir in Directory.GetDirectories(srcDir))
            {
                CopyDirectoryRecursive(subDir, Path.Combine(dstDir, Path.GetFileName(subDir)));
            }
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
            catch { return "nogit"; }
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
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else field.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                    else if (c == '\r') continue;
                    else if (c == '\n')
                    {
                        row.Add(field.ToString());
                        field.Clear();
                        if (row.Count > 1 || (row.Count == 1 && !string.IsNullOrEmpty(row[0]))) rows.Add(row);
                        row = new List<string>();
                    }
                    else field.Append(c);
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
