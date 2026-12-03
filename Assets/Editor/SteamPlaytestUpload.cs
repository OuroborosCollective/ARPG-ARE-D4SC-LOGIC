#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Wireframe;
using Debug = UnityEngine.Debug;

namespace AreArpg.EditorTools
{
    /// <summary>
    /// Sends only a sealed Windows player to the separately configured Steam Playtest app.
    /// A transport report is never independent Steam readback or a Windows runtime acceptance.
    /// </summary>
    public static class SteamPlaytestUpload
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex FullSha = new Regex("\\A[0-9a-f]{40}\\z", RegexOptions.CultureInvariant);
        private static readonly Regex BuildUser = new Regex("\\A[A-Za-z0-9_.-]{1,64}\\z", RegexOptions.CultureInvariant);
        private static readonly string[] ConfigurationKeys = { "playtestAppId", "windowsDepotId", "sdkPath", "buildUsername" };
        private static bool active;

        public sealed class Configuration
        {
            public int PlaytestAppId { get; internal set; }
            public int WindowsDepotId { get; internal set; }
            public string SdkPath { get; internal set; }
            public string BuildUsername { get; internal set; }
        }

        [Serializable]
        private sealed class Attempt
        {
            public string schema = "ashen.steam-upload-attempt.v1";
            public string sourceSha, manifestSha256, mode, observedAtUtc, status;
            public int playtestAppId, windowsDepotId;
            public string setLive = "";
            public bool transportReportedSuccess, completionLineObserved, candidateVerifiedAfterTransport;
            public bool steamReadbackVerified = false;
            public bool windowsRuntimeVerified = false;
            public string error = "";
        }

        [MenuItem("ARE ARPG/Steam Playtest/Preview Sealed Windows Candidate")]
        public static async void Preview() => await EntryAsync(true, false);

        [MenuItem("ARE ARPG/Steam Playtest/Upload Sealed Windows Candidate")]
        public static async void Upload() => await EntryAsync(false, false);

        /// <summary>Batch entrypoint. Unity must stay alive until all async work has finished: omit -quit.</summary>
        public static async void PreviewBatch() => await EntryAsync(true, true);

        /// <summary>Explicit upload entrypoint; always uploads without setting a branch live.</summary>
        public static async void UploadBatch() => await EntryAsync(false, true);

        private static async Task EntryAsync(bool preview, bool batchEntry)
        {
            int exitCode = 1;
            try
            {
                if (batchEntry != Application.isBatchMode)
                    throw new InvalidOperationException("Use PreviewBatch or UploadBatch only with -batchmode; use the menu in an interactive editor.");
                if (Environment.GetCommandLineArgs().Any(arg => string.Equals(arg, "-quit", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Remove -quit: this entrypoint exits Unity only after the Steam task finishes.");
                await ExecuteAsync(preview);
                exitCode = 0;
            }
            catch (Exception error)
            {
                Debug.LogError("Steam Playtest: " + error.Message);
            }
            finally
            {
                if (Application.isBatchMode) EditorApplication.Exit(exitCode);
            }
        }

        private static async Task ExecuteAsync(bool preview)
        {
            if (active) throw new InvalidOperationException("A Steam Playtest operation is already running.");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Leave Play Mode and finish script compilation before uploading.");
            active = true;
            bool reloadLocked = false;
            bool preferencesCaptured = false;
            string previousSdk = null, previousUser = null;
            bool previousEnabled = false, previousSkipNumbers = false, previousOpenFolders = false;
            AuthStatus previousLogin = AuthStatus.Unknown;
            string candidate = null, attemptDirectory = null;
            Configuration configuration = null;
            UploadTask uploadTask = null;
            Attempt attempt = null;
            try
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string sha = ValidateSourceSha((await RunProcessChecked("git", projectRoot,
                    new[] { "rev-parse", "--verify", "HEAD" })).Trim());
                if (!string.IsNullOrWhiteSpace(await RunProcessChecked("git", projectRoot,
                    new[] { "status", "--porcelain", "--untracked-files=no" })))
                    throw new InvalidOperationException("Commit or restore tracked changes before uploading a revision-bound candidate.");

                string configuredCandidate = Environment.GetEnvironmentVariable("ARE_WINDOWS_CANDIDATE_DIR");
                candidate = ValidateCandidateDirectory(string.IsNullOrEmpty(configuredCandidate)
                    ? Path.Combine(projectRoot, "Builds", "Windows64", sha) : configuredCandidate);
                configuration = ReadConfiguration(Environment.GetEnvironmentVariable("ARE_STEAM_CONFIG"), projectRoot, candidate);
                string manifestHash = HashFile(Path.Combine(candidate, "manifest.json"));
                attemptDirectory = ReserveAttemptDirectory(candidate, Guid.NewGuid().ToString("N"));
                Debug.Log("Steam Playtest attempt evidence: " + attemptDirectory);
                attempt = new Attempt {
                    sourceSha = sha, manifestSha256 = manifestHash, mode = preview ? "preview" : "upload",
                    playtestAppId = configuration.PlaytestAppId, windowsDepotId = configuration.WindowsDepotId,
                    status = "validating-candidate"
                };
                WriteAttempt(attemptDirectory, attempt);
                await VerifyCandidateAsync(projectRoot, candidate, sha);

                // Uploading an existing player needs no script reload. Keep the wrapper and its final
                // evidence write alive instead of allowing an automatic task resume after a reload.
                EditorApplication.LockReloadAssemblies();
                reloadLocked = true;
                previousSdk = SteamSDK.SteamSDKPath;
                previousUser = SteamSDK.UserName;
                previousEnabled = SteamSDK.Enabled;
                previousLogin = SteamSDK.CachedStatus;
                previousSkipNumbers = BuildUploaderProjectSettings.Instance.SkipBuildAndUploadNumberUpdates;
                previousOpenFolders = Preferences.OpenBuildFoldersAfterUpload;
                preferencesCaptured = true;
                BuildUploaderProjectSettings.Instance.SkipBuildAndUploadNumberUpdates = true;
                Preferences.OpenBuildFoldersAfterUpload = false;
                SteamSDK.Enabled = true;
                SteamSDK.SteamSDKPath = configuration.SdkPath;
                SteamSDK.UserName = configuration.BuildUsername;
                SteamSDK.Instance.Initialize();
                if (!SteamSDK.Instance.IsInitialized)
                    throw new InvalidOperationException("The external Steamworks SDK has no usable ContentBuilder for this editor host.");
                RejectReparsePoints(SteamSDK.SteamSDKEXEPath);
                RejectReparsePoints(SteamSDK.SteamScriptPath);
                RejectReparsePoints(Path.Combine(Path.GetDirectoryName(SteamSDK.SteamSDKEXEPath), "config"));
                if (Application.platform == RuntimePlatform.LinuxEditor)
                {
                    string steamHome = Path.Combine(Path.GetDirectoryName(SteamSDK.SteamSDKEXEPath), "home");
                    RejectReparsePoints(Path.Combine(steamHome, ".steam", "steam"));
                    RejectReparsePoints(Path.Combine(steamHome, "Steam", "config"));
                }

                attempt.status = "checking-steam-login";
                WriteAttempt(attemptDirectory, attempt);
                SteamSDK.InvalidateLoginStatus();
                if (await SteamSDK.ProbeLoginAsync() != AuthStatus.Authorized)
                    throw new InvalidOperationException("SteamCMD has no verified cached login for the configured build account. Complete Steam Guard authentication on this build host first.");

                // Authentication may take time. Recheck the sealed bytes immediately before staging.
                await VerifyCandidateAsync(projectRoot, candidate, sha);
                if (HashFile(Path.Combine(candidate, "manifest.json")) != manifestHash)
                    throw new InvalidDataException("The candidate manifest changed during preparation.");
                await RequireRevisionAsync(projectRoot, sha);
                var config = new UploadConfig();
                config.AddSource(new FolderSource(Path.Combine(candidate, "player")));
                var destination = new SteamUploadDestination(configuration.PlaytestAppId, "none", configuration.WindowsDepotId);
                destination.SetDryRun(preview);
                config.AddDestination(destination);
                uploadTask = new UploadTask("Ashen Crypt Steam Playtest", config);
                uploadTask.SetBuildDescription("Ashen Crypt source=" + sha + ";manifest=" + manifestHash);
                uploadTask.SetDryRun(preview);
                attempt.status = "transport-running";
                WriteAttempt(attemptDirectory, attempt);
                await uploadTask.StartAsync(false);

                string report = uploadTask.Report == null ? "No transport report was produced." : uploadTask.Report.GetReport();
                WriteReport(attemptDirectory, report, configuration.BuildUsername);
                attempt.transportReportedSuccess = uploadTask.IsSuccessful && uploadTask.Report != null && uploadTask.Report.Successful;
                attempt.completionLineObserved = Regex.IsMatch(report, @"\bSuccessfully finished AppID " +
                    configuration.PlaytestAppId.ToString(CultureInfo.InvariantCulture) + @"\b", RegexOptions.CultureInvariant);
                if (!attempt.transportReportedSuccess || !attempt.completionLineObserved)
                    throw new InvalidOperationException("SteamCMD transport did not provide a complete success report. Inspect upload-report.txt and Steam before retrying.");

                await VerifyCandidateAsync(projectRoot, candidate, sha);
                if (HashFile(Path.Combine(candidate, "manifest.json")) != manifestHash)
                    throw new InvalidDataException("The candidate manifest changed during transport; its original provenance is not confirmed.");
                await RequireRevisionAsync(projectRoot, sha);
                attempt.candidateVerifiedAfterTransport = true;
                attempt.status = "transport-complete-readback-unverified";
                WriteAttempt(attemptDirectory, attempt);
                Debug.Log("Steam Playtest " + (preview ? "preview" : "upload") +
                    " transport completed. Independent Steam readback and Windows client acceptance remain unverified. No branch was promoted.");
            }
            catch (Exception error)
            {
                if (attempt != null)
                {
                    attempt.status = "failed-readback-unverified";
                    attempt.error = Redact(error.Message, configuration?.BuildUsername);
                    WriteAttempt(attemptDirectory, attempt);
                    if (uploadTask?.Report != null)
                        WriteReport(attemptDirectory, uploadTask.Report.GetReport(), configuration?.BuildUsername);
                }
                throw;
            }
            finally
            {
                try
                {
                    if (preferencesCaptured)
                    {
                        BuildUploaderProjectSettings.Instance.SkipBuildAndUploadNumberUpdates = previousSkipNumbers;
                        Preferences.OpenBuildFoldersAfterUpload = previousOpenFolders;
                        SteamSDK.SteamSDKPath = previousSdk;
                        SteamSDK.UserName = previousUser;
                        SteamSDK.Enabled = previousEnabled;
                        SteamSDK.Instance.Initialize();
                        if (!string.IsNullOrEmpty(previousUser)) SteamSDK.CachedStatus = previousLogin;
                    }
                }
                finally
                {
                    if (reloadLocked) EditorApplication.UnlockReloadAssemblies();
                    active = false;
                }
            }
        }

        public static string ValidateSourceSha(string sha)
        {
            if (sha == null || !FullSha.IsMatch(sha))
                throw new InvalidDataException("A full lowercase Git commit SHA is required.");
            return sha;
        }

        /// <summary>Early layout checks only. The Python verifier owns PE, file hashes and build provenance.</summary>
        public static string ValidateCandidateDirectory(string path)
        {
            string candidate = AbsolutePath(path, "Windows candidate");
            if (!Directory.Exists(candidate)) throw new DirectoryNotFoundException("Build and seal the Windows candidate first.");
            RejectReparsePoints(candidate);
            foreach (string relative in new[] { "build-report.json", "manifest.json", "player/AshenCrypt.exe", "player/UnityPlayer.dll" })
            {
                string file = Path.Combine(candidate, relative);
                if (!File.Exists(file)) throw new InvalidDataException("Candidate is missing " + relative + ".");
                RejectReparsePoints(file);
            }
            string data = Path.Combine(candidate, "player", "AshenCrypt_Data");
            if (!Directory.Exists(data)) throw new InvalidDataException("Candidate is missing player/AshenCrypt_Data.");
            RejectReparsePoints(data);
            return candidate;
        }

        /// <summary>Reserve new per-operation evidence without replacing any previous or legacy reports.</summary>
        public static string ReserveAttemptDirectory(string candidateRoot, string attemptId)
        {
            if (!Guid.TryParseExact(attemptId, "N", out Guid id) || attemptId != id.ToString("N"))
                throw new InvalidDataException("An attempt requires one canonical GUID directory name.");
            string candidate = ValidateCandidateDirectory(candidateRoot);
            string attempts = Path.Combine(candidate, "attempts");
            RejectReparsePoints(attempts);
            if (File.Exists(attempts)) throw new InvalidDataException("The attempts directory is occupied by a file.");
            Directory.CreateDirectory(attempts);
            RejectReparsePoints(attempts);
            string result = Path.Combine(attempts, attemptId);
            RejectReparsePoints(result);
            if (File.Exists(result) || Directory.Exists(result))
                throw new IOException("Attempt evidence already exists; it must not be reused.");

            Directory.CreateDirectory(result);
            RejectReparsePoints(result);
            if (Directory.GetFileSystemEntries(result).Length != 0)
                throw new IOException("Attempt reservation is not empty.");
            // CreateNew decides ownership even if concurrent callers both observed no directory.
            // Keep the reservation; a failed caller must not delete another attempt's evidence.
            using (new FileStream(Path.Combine(result, "attempt.reservation"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None)) { }
            return result;
        }

        /// <summary>Strict nonsecret config. Authentication remains in SteamCMD's external credential cache.</summary>
        public static Configuration ReadConfiguration(string path, string projectRoot, string candidateRoot)
        {
            string configPath = AbsolutePath(path, "ARE_STEAM_CONFIG");
            string project = AbsolutePath(projectRoot, "Project root");
            string candidate = AbsolutePath(candidateRoot, "Candidate root");
            if (IsWithin(configPath, project) || IsWithin(configPath, candidate))
                throw new InvalidDataException("ARE_STEAM_CONFIG must be outside the repository and candidate.");
            RejectReparsePoints(configPath);
            var file = new FileInfo(configPath);
            if (!file.Exists || file.Length == 0 || file.Length > 16384)
                throw new InvalidDataException("ARE_STEAM_CONFIG must be an existing JSON file of at most 16 KiB.");
            JObject value;
            try
            {
                value = JObject.Parse(File.ReadAllText(configPath, Utf8), new JsonLoadSettings {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
            }
            catch (JsonException)
            {
                throw new InvalidDataException("ARE_STEAM_CONFIG must be one JSON object with no duplicate properties.");
            }
            if (value.Properties().Count() != ConfigurationKeys.Length ||
                value.Properties().Any(property => !ConfigurationKeys.Contains(property.Name, StringComparer.Ordinal)))
                throw new InvalidDataException("Steam config accepts only playtestAppId, windowsDepotId, sdkPath and buildUsername. Passwords and tokens are not accepted.");
            int app = PositiveId(value["playtestAppId"]), depot = PositiveId(value["windowsDepotId"]);
            string username = value["buildUsername"]?.Type == JTokenType.String ? (string)value["buildUsername"] : null;
            if (username == null || !BuildUser.IsMatch(username))
                throw new InvalidDataException("buildUsername must contain 1–64 letters, digits, underscores, dots or hyphens.");
            string sdk = AbsolutePath(value["sdkPath"]?.Type == JTokenType.String ? (string)value["sdkPath"] : null, "sdkPath");
            if (PathsOverlap(sdk, project) || PathsOverlap(sdk, candidate))
                throw new InvalidDataException("Steamworks SDK and its credential cache must be outside the repository and candidate.");
            if (!Directory.Exists(sdk)) throw new DirectoryNotFoundException("The configured external Steamworks SDK directory does not exist.");
            RejectReparsePoints(sdk);
            return new Configuration { PlaytestAppId = app, WindowsDepotId = depot, SdkPath = sdk, BuildUsername = username };
        }

        private static int PositiveId(JToken token)
        {
            if (token?.Type != JTokenType.Integer || !long.TryParse(token.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out long value)
                || value <= 0 || value > int.MaxValue)
                throw new InvalidDataException("Playtest App ID and Windows Depot ID must be positive integers supported by the uploader.");
            return (int)value;
        }

        private static async Task VerifyCandidateAsync(string projectRoot, string candidate, string sha)
        {
            string verifier = Path.Combine(projectRoot, "scripts", "ci", "steam_playtest.py");
            if (!File.Exists(verifier)) throw new FileNotFoundException("The canonical Steam candidate verifier is missing.");
            await RunProcessChecked(PythonExecutable(), projectRoot,
                new[] { verifier, "verify", "--candidate", candidate, "--source-sha", sha });
        }

        private static async Task RequireRevisionAsync(string projectRoot, string sha)
        {
            string current = (await RunProcessChecked("git", projectRoot, new[] { "rev-parse", "--verify", "HEAD" })).Trim();
            if (current != sha || !string.IsNullOrWhiteSpace(await RunProcessChecked("git", projectRoot,
                new[] { "status", "--porcelain", "--untracked-files=no" })))
                throw new InvalidOperationException("Git revision or tracked sources changed during this attempt. Review it before taking further action.");
        }

        public static string PythonExecutable()
        {
            string configured = Environment.GetEnvironmentVariable("ARE_PYTHON");
            return string.IsNullOrWhiteSpace(configured)
                ? (Application.platform == RuntimePlatform.WindowsEditor ? "python" : "python3") : configured;
        }

        /// <summary>Direct process execution, never a command shell. Also used by native argv round-trip tests.</summary>
        public static async Task<string> RunProcessChecked(string executable, string workingDirectory, string[] arguments)
        {
            if (string.IsNullOrWhiteSpace(executable) || executable.Any(char.IsControl))
                throw new InvalidDataException("A process executable is required.");
            var start = new ProcessStartInfo {
                FileName = executable, WorkingDirectory = workingDirectory,
                // Unity's Mono versions do not consistently consume ArgumentList. Quote the
                // Arguments string for the editor host's parser; no shell interprets it.
                Arguments = string.Join(" ", arguments.Select(QuoteProcessArgument)),
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = new Process { StartInfo = start })
            {
                if (!process.Start()) throw new InvalidOperationException("Could not start the required process.");
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> errors = process.StandardError.ReadToEndAsync();
                bool exited = await Task.Run(() => process.WaitForExit(300000));
                if (!exited)
                {
                    process.Kill();
                    throw new TimeoutException("The required local process exceeded five minutes. Review the existing attempt before retrying.");
                }
                string stdout = await output, stderr = await errors;
                if (process.ExitCode != 0)
                    throw new InvalidOperationException("Required local process exited " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ": " +
                        (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr).Trim());
                return stdout;
            }
        }

        public static string QuoteProcessArgument(string argument)
        {
            if (argument == null || argument.Any(char.IsControl))
                throw new InvalidDataException("Process arguments cannot contain control characters.");
            // Mono's Unix process launcher uses g_shell_parse_argv, whose double-quoted
            // parser consumes every backslash escape. Windows C argv keeps ordinary ones.
            if (Application.platform != RuntimePlatform.WindowsEditor)
                return "\"" + argument.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            var result = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in argument)
            {
                if (character == '\\') { slashes++; continue; }
                if (character == '"')
                {
                    result.Append('\\', slashes * 2 + 1);
                    result.Append('"');
                }
                else
                {
                    result.Append('\\', slashes);
                    result.Append(character);
                }
                slashes = 0;
            }
            result.Append('\\', slashes * 2);
            result.Append('"');
            return result.ToString();
        }

        private static string AbsolutePath(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value) || value.Any(char.IsControl) || value.IndexOf('"') >= 0)
                throw new InvalidDataException(name + " must be an absolute path without quotes or control characters.");
            string full = Path.GetFullPath(value);
            return full.Length == Path.GetPathRoot(full).Length ? full : full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool IsWithin(string child, string parent)
        {
            var comparison = Application.platform == RuntimePlatform.WindowsEditor ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            string prefix = parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return string.Equals(child, parent, comparison) || child.StartsWith(prefix, comparison);
        }

        private static bool PathsOverlap(string first, string second) => IsWithin(first, second) || IsWithin(second, first);

        private static void RejectReparsePoints(string path)
        {
            for (string part = path; !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
                if ((File.Exists(part) || Directory.Exists(part)) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Symlinks and junctions are not accepted for upload inputs or report destinations.");
        }

        private static string HashFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static string Redact(string text, string username) => string.IsNullOrEmpty(username) ? text : text.Replace(username, "<steam-build-user>");

        private static void WriteReport(string attemptDirectory, string report, string username)
        {
            string path = Path.Combine(attemptDirectory, "upload-report.txt");
            RejectReparsePoints(path);
            File.WriteAllText(path, Redact(report, username), Utf8);
        }

        private static void WriteAttempt(string attemptDirectory, Attempt attempt)
        {
            attempt.observedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            string path = Path.Combine(attemptDirectory, "upload-attempt.json");
            RejectReparsePoints(path);
            File.WriteAllText(path, JsonUtility.ToJson(attempt, true) + "\n", Utf8);
        }
    }
}
#endif
