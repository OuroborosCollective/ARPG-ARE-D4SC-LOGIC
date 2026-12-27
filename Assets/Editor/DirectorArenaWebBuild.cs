#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AreArpg.EditorTools
{
    /// <summary>Local Director artifact only. Never switches targets, installs a player or deploys.</summary>
    public static class DirectorArenaWebBuild
    {
        private const string Menu = "Tools/Ashen Crypt Director Studio/Kampfarena/Unity Web bauen";
        private const string Entry = "Assets/Scenes/AshenEntry.unity";
        private const string Workspace = "/var/lib/unityarpg/workspaces/are-arpg-village-palisade-clean-native-20261116";
        private static bool _queued;

        [MenuItem(Menu)]
        public static void Build()
        {
            RequireReady();
            _queued = true;
            EditorApplication.delayCall += Execute;
        }

        private static void RequireReady()
        {
            if (Directory.GetCurrentDirectory() != Workspace)
                throw new InvalidOperationException("Die Kampfarena darf nur in Pallisade gebaut werden.");
            if (_queued || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Vor dem Web-Build muss der Editor im Bearbeitungsmodus bereit sein.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL || EditorUserBuildSettings.development)
                throw new InvalidOperationException("Unity Web muss bereits aktiv und Development Build ausgeschaltet sein.");
            Scene scene = SceneManager.GetActiveScene();
            if (SceneManager.sceneCount != 1 || !scene.isLoaded || scene.path != Entry || scene.isDirty || !File.Exists(Entry))
                throw new InvalidOperationException("Nur die gespeicherte Szene AshenEntry darf geöffnet sein.");
        }

        private static void Execute()
        {
            _queued = false;
            RequireReady();
            string evidence = Path.Combine(Workspace, "Logs/DirectorArena");
            string reportPath = Path.Combine(evidence, "build-result.txt");
            Directory.CreateDirectory(evidence);
            File.WriteAllText(reportPath, "Started\n");
            try
            {
                BuildReport report = BuildPlayer();
                var summary = report.summary;
                File.AppendAllText(reportPath, $"{summary.result} size={summary.totalSize} duration={summary.totalTime} " +
                    $"errors={summary.totalErrors} warnings={summary.totalWarnings} guid={summary.guid}\n" +
                    UrpBuildProjectionGuard.LastReceiptDirectory + "\n");
                File.WriteAllLines(Path.Combine(evidence, "build-errors.txt"), report.steps.SelectMany(step => step.messages)
                    .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                    .Select(message => message.content));
                if (summary.result == BuildResult.Succeeded)
                    File.WriteAllLines(Path.Combine(evidence, "packed.tsv"), report.packedAssets
                        .SelectMany(pack => pack.contents).OrderByDescending(asset => asset.packedSize)
                        .Select(asset => asset.packedSize + "\t" + asset.sourceAssetPath));
            }
            catch (Exception error)
            {
                File.AppendAllText(reportPath, error.ToString());
                Debug.LogException(error);
            }
        }

        private static BuildReport BuildPlayer()
        {
            bool cache = PlayerSettings.WebGL.dataCaching;
            var memory = PlayerSettings.WebGL.initialMemorySize;
            var compression = PlayerSettings.WebGL.compressionFormat;
            try
            {
                PlayerSettings.WebGL.dataCaching = false;
                PlayerSettings.WebGL.initialMemorySize = 128;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                BuildReport report = null;
                UrpBuildProjectionGuard.Run(() => report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Entry },
                    locationPathName = Path.Combine(Workspace, "Builds/DirectorArena"),
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    extraScriptingDefines = new[] { "ASHEN_DIRECTOR_ARENA" },
                    options = BuildOptions.DetailedBuildReport
                }));
                return report ?? throw new InvalidOperationException("Unity hat keinen Build-Bericht geliefert.");
            }
            finally
            {
                PlayerSettings.WebGL.dataCaching = cache;
                PlayerSettings.WebGL.initialMemorySize = memory;
                PlayerSettings.WebGL.compressionFormat = compression;
            }
        }
    }
}
#endif
