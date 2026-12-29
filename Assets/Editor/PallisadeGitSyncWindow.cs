using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AreArpg.Editor
{
    // Linux VPS editor only. The CLI owns validation and mutation; this is a thin UI.
    public sealed class PallisadeGitSyncWindow : EditorWindow
    {
        private string baseline = "";
        private string paths = "";
        private string prTitle = "";
        private string currentPlan = "";
        private string operation = "";
        private string currentResult = "";
        private string output = "";
        private Vector2 scroll;
        private Process running;
        private bool queuedUntilClose;

        [MenuItem("ARELogic/Director/GitHub Synchronisation")]
        private static void Open() => GetWindow<PallisadeGitSyncWindow>("Pallisade GitHub");

        private static string Root => Directory.GetParent(Application.dataPath).FullName;
        private static string Receipts => Path.Combine(Root, "Library", "PallisadeGitSync");
        private static string NewReceipt(string suffix) =>
            Path.Combine(Receipts, DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") +
                "-" + Guid.NewGuid().ToString("N") + suffix);
        private static string Quote(string value) =>
            "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Review exact source differences against merged origin/main. " +
                "No pull, reset, forced push or automatic changes to private assets. " +
                "Linux Pallisade only. Close Unity before applying incoming changes.", MessageType.Info);
            baseline = EditorGUILayout.TextField("Base commit (optional)", baseline);
            EditorGUILayout.LabelField("Explicit source paths (one per line)");
            paths = EditorGUILayout.TextArea(paths, GUILayout.MinHeight(70));
            prTitle = EditorGUILayout.TextField("Draft PR title", prTitle);
            using (new EditorGUI.DisabledScope(running != null || queuedUntilClose ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating))
            {
                if (GUILayout.Button("Fetch and analyze incoming diff")) Analyze(false);
                if (GUILayout.Button("Prepare selected source files for PR")) Analyze(true);
                using (new EditorGUI.DisabledScope(operation != "incoming" ||
                    string.IsNullOrEmpty(currentPlan) || !File.Exists(currentPlan)))
                {
                    if (GUILayout.Button("Apply reviewed plan after editor closes") &&
                        EditorUtility.DisplayDialog("Queue reviewed import",
                            "The CLI rechecks every file and writes only after Unity and its workers exit. " +
                            "Save and close Unity yourself. Conflicting or protected files block application.",
                            "Queue import", "Cancel"))
                        StartCommand("apply", new[] {"--plan", currentPlan, "--after-editor",
                            Process.GetCurrentProcess().Id.ToString()}, true);
                }
                using (new EditorGUI.DisabledScope(operation != "outgoing" ||
                    !File.Exists(currentPlan) || prTitle.Length < 8))
                {
                    if (GUILayout.Button("Publish selected files to a draft PR") &&
                        EditorUtility.DisplayDialog("Publish draft PR",
                            "Only the reviewed source paths will be committed to a new branch. " +
                            "The current Git index and main remain untouched. Review the full diff for private content.",
                            "Publish draft PR", "Cancel"))
                        StartCommand("publish-pr", new[] {"--plan", currentPlan, "--title", prTitle}, false);
                }
                if (GUILayout.Button("Read latest receipt")) ReadLatest();
            }
            if (queuedUntilClose)
                EditorGUILayout.HelpBox("Import queued. Save and close Unity; reopen to inspect latest receipt.",
                    MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.SelectableLabel(output, EditorStyles.wordWrappedLabel,
                GUILayout.Height(Mathf.Max(300, EditorStyles.wordWrappedLabel.CalcHeight(
                    new GUIContent(output), Mathf.Max(250, position.width - 35)))));
            EditorGUILayout.EndScrollView();
        }

        private void Analyze(bool outgoing)
        {
            currentPlan = NewReceipt("-plan.json");
            operation = outgoing ? "outgoing" : "incoming";
            var args = new List<string> {"--fetch", "--out", currentPlan};
            if (!outgoing && !string.IsNullOrWhiteSpace(baseline))
            {
                args.Add("--base");
                args.Add(baseline.Trim());
            }
            var selected = paths.Split(new[] {'\n', '\r'}, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim()).Where(p => p.Length != 0).Distinct().ToArray();
            if (outgoing && selected.Length == 0)
            {
                output = "Select explicit source paths before preparing a PR.";
                currentPlan = "";
                return;
            }
            foreach (var path in selected) { args.Add("--path"); args.Add(path); }
            StartCommand(outgoing ? "prepare-pr" : "analyze", args, false);
        }

        private void StartCommand(string command, IEnumerable<string> arguments, bool detached)
        {
            if (Application.platform != RuntimePlatform.LinuxEditor)
            {
                output = "This workflow requires the Linux Pallisade host.";
                return;
            }
            Directory.CreateDirectory(Receipts);
            currentResult = NewReceipt("-result.json");
            var list = new List<string> {Path.Combine(Root, "Tools/Director/pallisade_sync.py"),
                "--repo", Root, "--result", currentResult, command};
            list.AddRange(arguments);
            var psi = new ProcessStartInfo
            {
                FileName = "python3",
                Arguments = string.Join(" ", list.Select(Quote)),
                WorkingDirectory = Root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = !detached,
                RedirectStandardError = !detached
            };
            try
            {
                var process = Process.Start(psi);
                if (process == null) throw new InvalidOperationException("No process started.");
                if (detached)
                {
                    process.Dispose();
                    queuedUntilClose = true;
                    output = "Queued. Close Unity normally within 30 minutes.";
                    return;
                }
                process.OutputDataReceived += (_, __) => {};
                process.ErrorDataReceived += (_, __) => {};
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                running = process;
                output = "Working…";
                EditorApplication.update += Poll;
            }
            catch (Exception ex) { output = "Unable to start synchronization: " + ex.GetType().Name; }
        }

        private void Poll()
        {
            if (running == null || !running.HasExited) return;
            int exit = running.ExitCode;
            running.Dispose();
            running = null;
            EditorApplication.update -= Poll;
            output = exit == 3 ? "Result handoff failed; the operation may have completed. Inspect the publication or apply receipt before retrying." :
                File.Exists(currentResult) ? File.ReadAllText(currentResult) :
                "Process ended (exit " + exit + "); no verified receipt. Inspect before retrying.";
            Repaint();
        }

        private void ReadLatest()
        {
            if (!Directory.Exists(Receipts)) return;
            var latest = Directory.GetFiles(Receipts, "*-result.json")
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            output = latest == null ? "No receipt yet." : File.ReadAllText(latest);
        }

        private void OnDisable()
        {
            EditorApplication.update -= Poll;
            // Do not kill an in-flight Git operation or silently retry it.
            if (running != null) { running.Dispose(); running = null; }
        }
    }
}
