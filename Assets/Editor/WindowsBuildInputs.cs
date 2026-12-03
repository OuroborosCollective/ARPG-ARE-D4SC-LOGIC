#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AreArpg.EditorTools
{
    /// <summary>Explicit Windows build input transaction; never a player/runtime success claim.</summary>
    public static class WindowsBuildInputs
    {
        private const string Settings = "ProjectSettings/ProjectSettings.asset";
        private const int MaximumListBytes = 32 * 1024 * 1024;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly string[] ProjectionFields = { "ps4NPTitleSecret", "ps4Passcode", "metroCertificatePassword" };
        private static readonly HashSet<string> GeneratedSettings = new HashSet<string>(new[] {
            "AudioManager.asset", "ClusterInputManager.asset", "DynamicsManager.asset", "EditorSettings.asset",
            "InputManager.asset", "MemorySettings.asset", "MultiplayerManager.asset", "NavMeshAreas.asset",
            "Packages/com.unity.probuilder/Settings.json", "Physics2DSettings.asset", "PhysicsCoreProjectSettings2D.asset",
            "PresetManager.asset", "ProjectAuditorSettings.asset", "SceneTemplateSettings.json", "ShaderGraphSettings.asset",
            "TagManager.asset", "TimeManager.asset", "UnityConnectSettings.asset", "VFXManager.asset", "VersionControlSettings.asset"
        }.Select(p => "ProjectSettings/" + p), StringComparer.Ordinal);

        [Serializable] private sealed class InputFile { public string path, sha256, kind; public long size; }
        [Serializable] private sealed class InputManifest
        {
            public string schema = "ashen.windows-build-inputs.v1";
            public string sourceSha, sourceTreeSha, unityVersion, packageLockSha256, declaredPrivatePathsSha256, gitInfoExcludeSha256;
            public List<InputFile> files = new List<InputFile>();
        }
        [Serializable] private sealed class Projection
        {
            public string phase, beforeSha256, canonicalSha256, restoredSha256;
            public string[] fields;
            public bool projectionAllowed, restored;
        }
        [Serializable] private sealed class Receipt
        {
            public string schema = "ashen.windows-build-input-receipt.v1", evidenceKind = "SOURCE_INPUT_BYTES";
            public string sourceSha, sourceTreeSha, status = "capturing", inputManifestSha256, afterInputManifestSha256, errorType;
            public bool inputsUnchanged, trackedSourcesRestored, windowsRuntimeVerified, steamReadbackVerified;
            public List<Projection> settings = new List<Projection>();
        }

        public static Scope Begin(string projectRoot, string sourceSha, string absoluteExternalNulPrivatePathsFile)
            => new Scope(projectRoot, sourceSha, absoluteExternalNulPrivatePathsFile);

        /// <summary>Only the three observed Unity serialization deltas are reversible. No YAML reserialization.</summary>
        public static byte[] ValidateSettingsProjection(byte[] canonical, byte[] serialized)
        {
            if (canonical == null || serialized == null || canonical.Length > 1024 * 1024 || serialized.Length > 1024 * 1024)
                throw new InvalidDataException("Invalid or oversized player settings.");
            string original = Utf8.GetString(canonical), projected = Utf8.GetString(serialized);
            foreach (string key in ProjectionFields)
            {
                string pattern = @"(?m)^  " + key + @":([^\r\n]*)";
                if (Regex.Matches(original, @"(?m)^[ \t]*" + key + ":").Count != 1 ||
                    Regex.Matches(projected, @"(?m)^[ \t]*" + key + ":").Count != 1)
                    throw new InvalidDataException("Missing or duplicate settings projection field: " + key);
                Match before = Regex.Match(original, pattern), after = Regex.Match(projected, pattern);
                if (!before.Success || !after.Success || before.Groups[1].Value != "")
                    throw new InvalidDataException("Canonical projection fields must be exactly empty: " + key);
                string value = after.Groups[1].Value;
                bool allowed = value == "" || (key == "ps4Passcode"
                    ? Regex.IsMatch(value, @"\A [A-Za-z0-9]{32}\z") : value == " ");
                if (!allowed) throw new InvalidDataException("Unsupported settings projection value: " + key);
                projected = projected.Remove(after.Groups[1].Index, after.Groups[1].Length);
            }
            if (!string.Equals(original, projected, StringComparison.Ordinal))
                throw new InvalidDataException("Player settings contain a change outside the literal projection allowlist.");
            return (byte[])canonical.Clone();
        }

        public sealed class Scope : IDisposable
        {
            private readonly string root, sourceSha, sourceTreeSha, privateList, privateListHash, excludePath, excludeHash, lockHash, pending;
            private readonly byte[] canonical;
            private readonly HashSet<string> declared;
            private readonly Receipt receipt;
            private string initialManifest, receiptHash;
            private bool completed, failed, disposed;
            public string EvidenceDirectory { get; }
            public string InputManifestSha256 => completed ? receipt.inputManifestSha256 : throw new InvalidOperationException("Build inputs have not completed verification.");
            public string ReceiptSha256 => completed ? receiptHash : throw new InvalidOperationException("Build inputs have not completed verification.");

            internal Scope(string projectRoot, string sha, string declaration)
            {
                if (string.IsNullOrEmpty(projectRoot) || !Path.IsPathRooted(projectRoot) ||
                    sha == null || !Regex.IsMatch(sha, @"\A[0-9a-f]{40}\z"))
                    throw new InvalidDataException("An absolute project path and full source SHA are required.");
                root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                RequirePhysical(root);
                sourceSha = sha;
                if (GitText(root, "rev-parse HEAD") != sha) throw new InvalidDataException("Source HEAD differs from the requested revision.");
                sourceTreeSha = GitText(root, "rev-parse HEAD^{tree}");
                if (string.IsNullOrEmpty(declaration) || !Path.IsPathRooted(declaration))
                    throw new InvalidDataException("ARE_WINDOWS_PRIVATE_INPUTS must name an absolute external NUL-separated file.");
                privateList = Path.GetFullPath(declaration);
                if (privateList.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                    privateList.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The private input declaration must be outside the project.");
                byte[] listBytes = ReadBounded(privateList, MaximumListBytes);
                privateListHash = Hash(listBytes);
                declared = ParsePaths(listBytes, true);
                excludePath = Path.GetFullPath(Path.Combine(root, GitText(root, "rev-parse --git-path info/exclude")));
                excludeHash = OptionalHash(excludePath);
                lockHash = HashFile(Path.Combine(root, "Packages/packages-lock.json"));
                canonical = Git(root, "show HEAD:" + Settings);
                // Validate before creating a journal or changing any bytes.
                ValidateSettingsProjection(canonical, ReadBounded(Path.Combine(root, Settings), 1024 * 1024));
                RequireTrackedProjectionOnly();
                string journal = Path.Combine(root, "Library/WindowsBuildInputs");
                RequirePhysical(journal);
                Directory.CreateDirectory(journal);
                pending = Path.Combine(journal, "pending.json");
                if (File.Exists(pending)) throw new InvalidOperationException("An unfinished Windows input journal requires explicit review: " + pending);
                EvidenceDirectory = Path.Combine(journal, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(EvidenceDirectory);
                receipt = new Receipt { sourceSha = sha, sourceTreeSha = sourceTreeSha };
                using (var marker = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] pointer = Utf8.GetBytes(Path.GetFileName(EvidenceDirectory) + "\n");
                    marker.Write(pointer, 0, pointer.Length);
                    marker.Flush(true);
                }
                try
                {
                    NormalizeSettings("before");
                    RequireTrackedClean();
                    initialManifest = CaptureManifest();
                    receipt.inputManifestSha256 = Hash(Utf8.GetBytes(initialManifest));
                    WriteAtomic(Path.Combine(EvidenceDirectory, "input-manifest.json"), Utf8.GetBytes(initialManifest));
                    receipt.status = "captured";
                    SaveReceipt();
                }
                catch (Exception error) { RecordFailure(error); throw; }
            }

            public string Complete()
            {
                if (disposed || failed || completed) throw new InvalidOperationException("Windows input transaction is no longer open.");
                try
                {
                    RequireTrackedProjectionOnly();
                    NormalizeSettings("after");
                    RequireTrackedClean();
                    if (HashFile(privateList) != privateListHash || OptionalHash(excludePath) != excludeHash ||
                        HashFile(Path.Combine(root, "Packages/packages-lock.json")) != lockHash)
                        throw new InvalidDataException("Input declaration, ignore provenance or package lock changed during the build.");
                    string after = CaptureManifest();
                    receipt.afterInputManifestSha256 = Hash(Utf8.GetBytes(after));
                    WriteAtomic(Path.Combine(EvidenceDirectory, "after-input-manifest.json"), Utf8.GetBytes(after));
                    if (!string.Equals(initialManifest, after, StringComparison.Ordinal))
                        throw new InvalidDataException("Private inputs or generated project settings changed during the build.");
                    RequireTrackedClean();
                    receipt.inputsUnchanged = true;
                    receipt.trackedSourcesRestored = true;
                    receipt.status = "inputs-verified";
                    SaveReceipt();
                    File.Delete(pending);
                    completed = true;
                    return InputManifestSha256;
                }
                catch (Exception error) { RecordFailure(error); throw; }
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                if (completed || failed) return;
                try
                {
                    RequireTrackedProjectionOnly();
                    NormalizeSettings("aborted");
                    RequireTrackedClean();
                    receipt.trackedSourcesRestored = true;
                    receipt.status = "aborted";
                    SaveReceipt();
                    File.Delete(pending);
                }
                catch (Exception error)
                {
                    RecordFailure(error);
                    // Preserve the original build exception. No verified digest can be read from this scope.
                    UnityEngine.Debug.LogError("Windows input cleanup failed; private journal retained: " + EvidenceDirectory);
                }
            }

            private void RequireTrackedProjectionOnly()
            {
                if (GitText(root, "rev-parse HEAD") != sourceSha || GitText(root, "rev-parse HEAD^{tree}") != sourceTreeSha)
                    throw new InvalidDataException("Source revision changed during the Windows build.");
                string status = Utf8.GetString(Git(root, "status --porcelain=v1 -z --untracked-files=no"));
                if (status != "" && status != " M " + Settings + "\0")
                    throw new InvalidDataException("Tracked sources or staged settings differ from the requested revision.");
            }

            private void RequireTrackedClean()
            {
                RequireTrackedProjectionOnly();
                if (Git(root, "status --porcelain=v1 -z --untracked-files=no").Length != 0)
                    throw new InvalidDataException("Tracked sources did not return to the requested revision.");
            }

            private void NormalizeSettings(string phase)
            {
                string path = Path.Combine(root, Settings);
                byte[] current = ReadBounded(path, 1024 * 1024);
                var row = new Projection {
                    phase = phase, beforeSha256 = Hash(current), canonicalSha256 = Hash(canonical), fields = ProjectionFields
                };
                receipt.settings.Add(row);
                // Raw settings copies stay in the local Library journal, never the player or public report.
                WriteAtomic(Path.Combine(EvidenceDirectory, phase + "-settings.asset"), current);
                byte[] restored = ValidateSettingsProjection(canonical, current);
                row.projectionAllowed = true;
                if (HashFile(path) != row.beforeSha256) throw new InvalidDataException("Settings changed while validating their projection.");
                if (!current.SequenceEqual(restored)) WriteAtomic(path, restored);
                row.restoredSha256 = HashFile(path);
                row.restored = row.restoredSha256 == row.canonicalSha256;
                if (!row.restored) throw new InvalidDataException("Settings projection restoration did not verify.");
            }

            private string CaptureManifest()
            {
                // Deliberately omit --exclude-standard: ignored inputs must not disappear from provenance.
                HashSet<string> actual = ParsePaths(Git(root, "ls-files --others -z -- Assets Packages ProjectSettings"), false);
                var manifest = new InputManifest {
                    sourceSha = sourceSha, sourceTreeSha = sourceTreeSha, unityVersion = Application.unityVersion,
                    packageLockSha256 = lockHash, declaredPrivatePathsSha256 = privateListHash, gitInfoExcludeSha256 = excludeHash
                };
                var actualPrivate = new HashSet<string>(StringComparer.Ordinal);
                foreach (string path in actual.OrderBy(p => p, StringComparer.Ordinal))
                {
                    bool asset = path.StartsWith("Assets/", StringComparison.Ordinal);
                    if (asset ? !declared.Contains(path) : !GeneratedSettings.Contains(path))
                        throw new InvalidDataException("Undeclared Unity input: " + path);
                    if (asset) actualPrivate.Add(path);
                    string absolute = Path.Combine(root, path);
                    RequirePhysical(absolute);
                    var info = new FileInfo(absolute);
                    long size = info.Length;
                    DateTime written = info.LastWriteTimeUtc;
                    string hash = HashFile(absolute);
                    info.Refresh();
                    if (!info.Exists || info.Length != size || info.LastWriteTimeUtc != written)
                        throw new InvalidDataException("An input changed while being hashed: " + path);
                    manifest.files.Add(new InputFile { path = path, size = size, sha256 = hash, kind = asset ? "declared-private-input" : "generated-project-settings" });
                }
                if (!actualPrivate.SetEquals(declared)) throw new InvalidDataException("Declared private input files are missing or have become tracked.");
                return JsonUtility.ToJson(manifest, true) + "\n";
            }

            private void SaveReceipt()
            {
                byte[] bytes = Utf8.GetBytes(JsonUtility.ToJson(receipt, true) + "\n");
                WriteAtomic(Path.Combine(EvidenceDirectory, "receipt.json"), bytes);
                receiptHash = Hash(bytes);
            }

            private void RecordFailure(Exception error)
            {
                failed = true;
                receipt.status = "failed";
                receipt.inputsUnchanged = false;
                receipt.errorType = error.GetType().FullName;
                try { SaveReceipt(); } catch { /* The pending marker prevents another transaction hiding this failure. */ }
            }
        }

        private static HashSet<string> ParsePaths(byte[] bytes, bool assetsOnly)
        {
            string text = Utf8.GetString(bytes);
            if (text.Length != 0 && !text.EndsWith("\0", StringComparison.Ordinal))
                throw new InvalidDataException("Input paths must be NUL terminated.");
            var result = new HashSet<string>(StringComparer.Ordinal);
            var portable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in text.Length == 0 ? new string[0] : text.Substring(0, text.Length - 1).Split('\0'))
            {
                if (path.Length == 0 || path.IndexOfAny(new[] { '\\', ':', '\r', '\n' }) >= 0 || path.Any(c => c < 32) ||
                    path.Split('/').Any(p => p == "" || p == "." || p == "..") ||
                    !(path.StartsWith("Assets/", StringComparison.Ordinal) || (!assetsOnly &&
                    (path.StartsWith("Packages/", StringComparison.Ordinal) || path.StartsWith("ProjectSettings/", StringComparison.Ordinal)))) ||
                    !result.Add(path) || !portable.Add(path))
                    throw new InvalidDataException("Noncanonical, duplicate or ambiguous input path.");
            }
            return result;
        }

        private static void RequirePhysical(string path)
        {
            for (string current = Path.GetFullPath(path); current != null; current = Path.GetDirectoryName(current))
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("Input or journal path traverses a symlink or junction.");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
        }
        private static byte[] ReadBounded(string path, int maximum)
        {
            RequirePhysical(path);
            if (!File.Exists(path) || new FileInfo(path).Length > maximum) throw new InvalidDataException("Missing or oversized input declaration/settings.");
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length > maximum) throw new InvalidDataException("Input grew beyond its allowed size.");
            return bytes;
        }
        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        private static string HashFile(string path)
        {
            RequirePhysical(path);
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
        private static string OptionalHash(string path) => File.Exists(path) ? HashFile(path) : "";
        private static void WriteAtomic(string path, byte[] bytes)
        {
            RequirePhysical(path);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".new";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
                if (HashFile(path) != Hash(bytes)) throw new IOException("Input journal/source write did not verify.");
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        private static string GitText(string root, string arguments) => Utf8.GetString(Git(root, arguments)).Trim();
        private static byte[] Git(string root, string arguments)
        {
            var start = new ProcessStartInfo("git", "-c core.fsmonitor=false " + arguments) {
                WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            start.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            using (var process = Process.Start(start))
            using (var output = new MemoryStream())
            {
                var copy = process.StandardOutput.BaseStream.CopyToAsync(output);
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30000)) { process.Kill(); throw new TimeoutException("Git input inspection timed out."); }
                copy.GetAwaiter().GetResult();
                error.GetAwaiter().GetResult();
                if (process.ExitCode != 0) throw new InvalidOperationException("Git input inspection failed.");
                if (output.Length > MaximumListBytes) throw new InvalidDataException("Git input inventory exceeds its bound.");
                return output.ToArray();
            }
        }
    }
}
#endif
