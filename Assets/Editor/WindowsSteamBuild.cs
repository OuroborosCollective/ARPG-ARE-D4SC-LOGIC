#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AreArpg.EditorTools
{
    /// <summary>A separate Windows player candidate, using the existing scenes and simulation.</summary>
    public static class WindowsSteamBuild
    {
        public const string UnityVersion = "6000.6.8f1";
        public const string Executable = "AshenCrypt.exe";
        public const string CandidateVariable = "ARE_WINDOWS_CANDIDATE_DIR";
        public const string PrivateInputsVariable = "ARE_WINDOWS_PRIVATE_INPUTS";
        private static readonly Regex Commit = new Regex(@"\A[0-9a-f]{40}\z");

        [Serializable]
        private sealed class Report
        {
            public string schema = "ashen.windows-build.v1";
            public string sourceSha, sourceTreeSha, unityVersion, packageLockSha256;
            public string buildInputsSha256, settingsProjectionReceiptSha256;
            public string target = "StandaloneWindows64", scriptingBackend = "Mono2x";
            public string result, outputPath = "player/AshenCrypt.exe";
            public string companyName, productName;
            public string[] scenes;
            public int totalErrors, totalWarnings;
            public ulong totalSize;
            public bool windowsRuntimeVerified, steamReadbackVerified;
        }

        [MenuItem("ARE ARPG/Steam Playtest/1. Build Windows x64 candidate")]
        public static void BuildWindows64()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Finish Play Mode and compilation before building.");
            ValidateProfile(EditorUserBuildSettings.activeBuildTarget,
                PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone),
                PlayerSettings.companyName, PlayerSettings.productName);
            if (Application.unityVersion != UnityVersion)
                throw new InvalidOperationException("Use the pinned Unity " + UnityVersion + " editor.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Install Windows Build Support (Mono) for the pinned editor.");

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string sha = Git(root, "rev-parse HEAD");
            ValidateRevision(sha);
            string expected = Environment.GetEnvironmentVariable("ARE_BUILD_SOURCE_SHA");
            if (!string.IsNullOrEmpty(expected) && !string.Equals(expected, sha, StringComparison.Ordinal))
                throw new InvalidOperationException("ARE_BUILD_SOURCE_SHA differs from the checked-out commit.");

            // A public source-only checkout is not the provisioned game intended for Steam testers.
            string[] scenes = ArpgBuildTools.EntryBuildScenes();
            if (scenes.Length != 3 || AssetDatabase.LoadMainAssetAtPath("Assets/Resources/ARE/Visuals/EntryHero.prefab") == null)
                throw new InvalidOperationException("Provision the existing licensed player art and complete Wildwood scene/data before building the Playtest.");
            foreach (string scene in scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    throw new InvalidDataException("Required scene missing: " + scene);

            string candidate = CandidateDirectory(root, sha, Environment.GetEnvironmentVariable(CandidateVariable));
            ReserveCandidate(candidate);
            using (var inputs = WindowsBuildInputs.Begin(root, sha, Environment.GetEnvironmentVariable(PrivateInputsVariable)))
            {
                string player = Path.Combine(candidate, "player");
                Directory.CreateDirectory(player);
                string lockHash = HashFile(Path.Combine(root, "Packages/packages-lock.json"));
                BuildReport native = ArpgBuildTools.BuildPlayerPreservingUrpSources(scenes,
                    Path.Combine(player, Executable), BuildTarget.StandaloneWindows64, BuildOptions.DetailedBuildReport);
                if (native == null) throw new InvalidOperationException("Unity returned no Windows BuildReport.");
                var report = new Report {
                    sourceSha = sha, sourceTreeSha = Git(root, "rev-parse HEAD^{tree}"),
                    unityVersion = Application.unityVersion, packageLockSha256 = lockHash,
                    companyName = PlayerSettings.companyName, productName = PlayerSettings.productName,
                    scenes = scenes, result = native.summary.result.ToString(),
                    totalErrors = checked((int)native.summary.totalErrors),
                    totalWarnings = checked((int)native.summary.totalWarnings), totalSize = native.summary.totalSize
                };
                if (native.summary.result != BuildResult.Succeeded || native.summary.totalErrors != 0)
                    throw new InvalidOperationException("Windows build failed: " + native.summary.result);
                if (Git(root, "rev-parse HEAD") != sha || HashFile(Path.Combine(root, "Packages/packages-lock.json")) != lockHash)
                    throw new InvalidOperationException("Source or package lock changed during the Windows build.");
                // The input transaction checks every tracked source and the actual declared private
                // asset/generated-setting bytes again. Only literal Unity settings projections may be restored.
                inputs.Complete();
                report.buildInputsSha256 = inputs.InputManifestSha256;
                report.settingsProjectionReceiptSha256 = inputs.ReceiptSha256;
                File.WriteAllText(Path.Combine(candidate, "build-report.json"), JsonUtility.ToJson(report, true) + "\n", new UTF8Encoding(false));
                Debug.Log("Private Windows input provenance: " + inputs.EvidenceDirectory);
                Debug.Log("Windows candidate built. Seal and verify with scripts/ci/steam_playtest.py before upload: " + candidate);
            }
        }

        public static void ValidateProfile(BuildTarget target, ScriptingImplementation backend, string company, string product)
        {
            if (target != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Switch to Windows x64 first (batch: -buildTarget Win64). Android remains a separate build target.");
            if (backend != ScriptingImplementation.Mono2x)
                throw new InvalidOperationException("The initial Windows Playtest profile requires Mono. IL2CPP needs its own Windows toolchain and verification.");
            if (company != "OuroborosCollective" || product != "ARE Ashen Crypt")
                throw new InvalidOperationException("Keep the existing company/product identity to preserve the player save location.");
        }

        public static void ValidateRevision(string sha)
        {
            if (sha == null || !Commit.IsMatch(sha)) throw new InvalidDataException("A full lowercase Git commit SHA is required.");
        }

        public static string CandidateDirectory(string projectRoot, string sha, string configuredPath)
        {
            ValidateRevision(sha);
            string result = string.IsNullOrEmpty(configuredPath)
                ? Path.Combine(projectRoot, "Builds", "Windows64", sha) : configuredPath;
            if (!Path.IsPathRooted(result)) throw new InvalidDataException(CandidateVariable + " must be an absolute path.");
            result = Path.GetFullPath(result);
            string project = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(result.TrimEnd(Path.DirectorySeparatorChar), project, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The project root cannot be a player candidate.");
            string prefix = project + Path.DirectorySeparatorChar;
            string builds = Path.Combine(project, "Builds") + Path.DirectorySeparatorChar;
            if (result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                !result.StartsWith(builds, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("In-project candidates must be below Builds, outside Unity source inputs.");
            for (var item = new DirectoryInfo(result); item != null; item = item.Parent)
                if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Candidate directories must not traverse symlinks or junctions.");
            return result;
        }

        public static void ReserveCandidate(string candidate)
        {
            if (File.Exists(candidate) || (Directory.Exists(candidate) && Directory.GetFileSystemEntries(candidate).Length != 0))
                throw new IOException("Candidate directory must be empty. Preserve the previous candidate and choose a new output directory.");
            Directory.CreateDirectory(candidate);
        }

        private static string Git(string root, string arguments)
        {
            using (var process = Process.Start(new ProcessStartInfo("git", arguments) {
                WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30000)) { process.Kill(); throw new TimeoutException("Git source readback timed out."); }
                if (process.ExitCode != 0) throw new InvalidOperationException("Git source readback failed.");
                return output.GetAwaiter().GetResult().Trim();
            }
        }

        private static string HashFile(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif
