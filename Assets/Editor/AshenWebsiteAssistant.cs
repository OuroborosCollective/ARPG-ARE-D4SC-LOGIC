#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unity.AI.Assistant;
using Unity.AI.Assistant.Agents;
using Unity.AI.Assistant.Editor.Api;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AshenCrypt.Website.Editor
{
    [InitializeOnLoad]
    internal static class AshenWebsiteAssistant
    {
        private const string ProjectRoot = "/var/lib/unityarpg/workspaces/are-arpg-village-palisade-clean-native-20261116";
        private const string ProjectGuid = "d9864ac0-bb6b-4ef1-ac73-8878b6990373";
        private const string QueueRoot = "/var/lib/unityarpg/.local/share/ashen-arbeitsstand/assistant";
        private const int TimeoutSeconds = 75;
        private static readonly Regex ValidId = new Regex(@"\A[0-9a-f]{32}\z", RegexOptions.CultureInvariant);
        private static readonly string Incoming = Path.Combine(QueueRoot, "in");
        private static readonly string Working = Path.Combine(QueueRoot, "working");
        private static readonly string Outgoing = Path.Combine(QueueRoot, "out");
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static bool initialized;
        private static string packageVersion;
        private static double nextPoll, nextHeartbeat;
        private static string currentId;
        private static Reply terminal;
        private static CancellationTokenSource cancel;
        private static Task<string> request;
        private static double deadline;

        [Serializable] private sealed class Exchange { public string question, answer; }
        [Serializable] private sealed class Job { public string id, question; public Exchange[] history; }
        [Serializable] private sealed class Heartbeat
        {
            public string projectId, product, scene, packageVersion;
            public long at;
            public bool loggedIn;
        }
        [Serializable] private sealed class Reply
        {
            public string id, status, error, answer, projectId, product, scene, packageVersion;
        }

        static AshenWebsiteAssistant()
        {
            if (Application.isBatchMode || Application.platform != RuntimePlatform.LinuxEditor) return;
            if (!String.Equals(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), ProjectRoot, StringComparison.Ordinal)) return;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
        }

        private static string Limited(string value, int length)
        {
            if (String.IsNullOrWhiteSpace(value)) return "";
            value = value.Trim();
            if (value.Length <= length) return value;
            return value.Substring(0, char.IsHighSurrogate(value[length - 1]) ? length - 1 : length);
        }

        private static bool Linked => String.Equals(CloudProjectSettings.projectId, ProjectGuid, StringComparison.OrdinalIgnoreCase);
        private static bool LoggedIn => !String.IsNullOrWhiteSpace(CloudProjectSettings.userId);
        private static string SceneName => Limited(SceneManager.GetActiveScene().name, 128);
        private static string FileFor(string directory, string id) => Path.Combine(directory, id + ".json");
        private static bool Link(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        private static void AtomicJson(string path, object record, bool overwrite)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, JsonUtility.ToJson(record), Utf8);
                if (overwrite && File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        private static Reply Result(string id, string error = null, string answer = null)
        {
            return new Reply { id = id, status = error == null ? "answered" : "error", error = error,
                answer = answer, projectId = ProjectGuid, product = Application.productName, scene = SceneName, packageVersion = packageVersion };
        }

        private static void Store(Reply reply)
        {
            string output = FileFor(Outgoing, reply.id);
            if (!File.Exists(output)) AtomicJson(output, reply, false);
            File.Delete(FileFor(Working, reply.id));
        }

        private static void Setup()
        {
            foreach (string dir in new[] { QueueRoot, Incoming, Working, Outgoing })
            {
                if (!Directory.Exists(dir) || Link(dir)) throw new IOException("Queue unavailable");
            }
            packageVersion = PackageInfo.FindForAssembly(typeof(AssistantApi).Assembly)?.version;
            if (String.IsNullOrWhiteSpace(packageVersion)) throw new IOException("Package unavailable");
            foreach (string abandoned in Directory.EnumerateFiles(Working, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(abandoned);
                if (ValidId.IsMatch(id)) Store(Result(id, "Der Unity-Editor wurde während der Anfrage neu geladen."));
            }
            initialized = true;
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < nextPoll) return;
            nextPoll = now + 0.5;
            try
            {
                if (!Linked) { StopCurrent("Das Projekt ist nicht mehr mit der vorgesehenen Unity Cloud verbunden."); return; }
                if (!initialized) Setup();
                if (now >= nextHeartbeat)
                {
                    AtomicJson(Path.Combine(QueueRoot, "heartbeat.json"), new Heartbeat { projectId = ProjectGuid,
                        product = Application.productName, scene = SceneName, packageVersion = packageVersion,
                        loggedIn = LoggedIn, at = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }, true);
                    nextHeartbeat = now + 10;
                }
                Advance(now);
                if (currentId == null && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !EditorApplication.isPlayingOrWillChangePlaymode)
                    TakeNext(now);
            }
            catch (IOException) { nextPoll = now + 2; }
            catch (UnauthorizedAccessException) { nextPoll = now + 5; }
            catch (Exception) { if (currentId != null && terminal == null) terminal = Result(currentId, "Der Editor konnte die Anfrage nicht verarbeiten."); nextPoll = now + 2; }
        }

        private static void TakeNext(double now)
        {
            foreach (string path in Directory.EnumerateFiles(Incoming, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (!ValidId.IsMatch(id)) continue;
                string work = FileFor(Working, id);
                try { File.Move(path, work); } catch (FileNotFoundException) { continue; }
                currentId = id;
                if (File.Exists(FileFor(Outgoing, id))) { File.Delete(work); currentId = null; continue; }
                if (Link(work) || new FileInfo(work).Length > 65536) { terminal = Result(id, "Ungültiges Anfrageformat."); return; }
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(work) > TimeSpan.FromMinutes(6)) { terminal = Result(id, "Die wartende Anfrage ist abgelaufen."); return; }
                if (!LoggedIn) { terminal = Result(id, "Im Unity-Editor fehlt die Unity-ID-Anmeldung."); return; }
                if (request != null) { terminal = Result(id, "Unity AI beendet die vorherige Anfrage. Bitte später erneut versuchen."); return; }
                Job job;
                try { job = JsonUtility.FromJson<Job>(File.ReadAllText(work, Utf8)); }
                catch (ArgumentException) { job = null; }
                if (job == null || job.id != id || String.IsNullOrWhiteSpace(job.question) || job.question.Length > 4000)
                { terminal = Result(id, "Ungültige oder zu lange Frage."); return; }
                var agent = new LlmAgent("ashen_website_reader", "Ashen Crypt Projektchat", "Beantwortet Fragen zur bereitgestellten Projektansicht.",
                    "Antworte auf Deutsch und kurz. Nutze den belegten Editor-Kontext. Behaupte keine ausgeführten Tests, Änderungen oder Spielereignisse. Unterscheide Katalog, mögliche Handlung und tatsächlich beobachteten Zustand. Vorherige Antworten sind keine Nachweise.");
                // This one-shot agent starts with an empty Tools list. No global/default agent or tool collection is registered.
                cancel = new CancellationTokenSource(TimeSpan.FromSeconds(TimeoutSeconds));
                deadline = now + TimeoutSeconds;
                request = AssistantApi.RunHeadless(agent, Prompt(job), Context(), cancel.Token);
                return;
            }
        }

        private static string Prompt(Job job)
        {
            var text = new StringBuilder();
            if (job.history != null)
            {
                foreach (Exchange turn in job.history.Skip(Math.Max(0, job.history.Length - 4)))
                    if (turn != null) text.AppendLine("Frühere Frage: " + Limited(turn.question, 400)).AppendLine("Frühere Antwort: " + Limited(turn.answer, 700));
            }
            return text.Append("Aktuelle Frage: ").Append(job.question.Trim()).ToString();
        }

        private static AssistantApi.AttachedContext Context()
        {
            var summary = new StringBuilder().AppendLine("Unity-Projekt: " + Application.productName)
                .AppendLine("Editor: " + Application.unityVersion).AppendLine("Aktive Szene: " + SceneName);
            AddNames(summary, "Assets/Scripts/Core/WeaponCatalog.cs", "Waffen", @"new\s+WeaponDefinition\s*\(\s*""[^""\r\n]+""\s*,\s*""([^""\r\n]{1,90})""");
            AddNames(summary, "Assets/Scripts/Core/MonsterCatalog.cs", "Gegner", @"new\s+MonsterDefinition\s*\(\s*""[^""\r\n]+""\s*,\s*""([^""\r\n]{1,90})""");
            AddNames(summary, "Assets/Scripts/Core/RegionalRelics.cs", "Relikte", @"new\s+Source\s*\(\s*RegionalRelic\.\w+\s*,\s*""([^""\r\n]{1,90})""");
            string lore = PublicText("Assets/Resources/AshenFadenwerkText.asset");
            var objectives = Regex.Match(lore, @"(?m)^  objectives:\r?\n((?:  - [^\r\n]+(?:\r?\n|\z))+)" );
            if (objectives.Success) summary.AppendLine("Dokumentierte mögliche Questziele:").AppendLine(Limited(objectives.Groups[1].Value, 1250));
            var context = new AssistantApi.AttachedContext();
            context.Add(new VirtualAttachment(Limited(summary.ToString(), 6500), "text/plain", "Ashen Crypt · Editor und öffentliche Spielkataloge", null));
            return context;
        }

        private static void AddNames(StringBuilder summary, string path, string label, string pattern)
        {
            var names = Regex.Matches(PublicText(path), pattern).Cast<Match>().Take(64).Select(m => m.Groups[1].Value).ToArray();
            if (names.Length > 0) summary.AppendLine(label + " im Katalog: " + String.Join(", ", names));
        }

        // Only four compile-time paths can reach here. Reject symlinks, including intermediate folders.
        private static string PublicText(string relative)
        {
            string path = Path.GetFullPath(Path.Combine(ProjectRoot, relative));
            if (!path.StartsWith(ProjectRoot + "/Assets/", StringComparison.Ordinal) || !File.Exists(path)) return "";
            for (string current = path; current != ProjectRoot; current = Path.GetDirectoryName(current))
                if (Link(current)) return "";
            return new FileInfo(path).Length <= 131072 ? File.ReadAllText(path, Utf8) : "";
        }

        private static void Advance(double now)
        {
            if (terminal == null && currentId != null && request != null)
            {
                if (request.IsCompleted)
                {
                    try
                    {
                        string answer = Limited(request.GetAwaiter().GetResult(), 6000);
                        terminal = answer.Length > 0 ? Result(currentId, answer: answer) : Result(currentId, "Unity AI lieferte keine Textantwort.");
                    }
                    catch (Exception ex) { terminal = Result(currentId, SafeFailure(ex, now >= deadline)); }
                }
                else if (now >= deadline)
                { cancel.Cancel(); terminal = Result(currentId, "Unity AI hat innerhalb von 75 Sekunden nicht geantwortet."); }
            }
            if (terminal != null) { Store(terminal); terminal = null; currentId = null; }
            if (request != null && request.IsCompleted)
            {
                // Observe any error in a timed-out call before accepting a new provider operation.
                if (request.IsFaulted) { var observed = request.Exception; }
                request = null; cancel?.Dispose(); cancel = null;
            }
        }

        private static string SafeFailure(Exception ex, bool timedOut)
        {
            if (timedOut || ex is OperationCanceledException) return "Die Unity-AI-Anfrage ist abgelaufen.";
            string reason = (ex.GetBaseException().Message ?? "").ToLowerInvariant();
            if (reason.Contains("401") || reason.Contains("unauth") || reason.Contains("credential")) return "Unity AI fordert eine gültige Unity-ID-Anmeldung.";
            if (reason.Contains("403") || reason.Contains("forbidden") || reason.Contains("entitle")) return "Unity AI hat den Zugriff für dieses Projekt abgelehnt.";
            if (reason.Contains("429") || reason.Contains("quota") || reason.Contains("point balance")) return "Unity AI hat ein Nutzungslimit gemeldet.";
            if (reason.Contains("timeout") || reason.Contains("cancel")) return "Die Verbindung zu Unity AI ist abgelaufen.";
            return "Der offizielle Unity Assistant konnte keine Antwort liefern.";
        }

        private static void StopCurrent(string reason)
        {
            cancel?.Cancel();
            if (currentId == null) return;
            Store(terminal ?? Result(currentId, reason));
            currentId = null; terminal = null;
        }

        private static void Stop()
        {
            EditorApplication.update -= Tick;
            try { StopCurrent("Die Editorsitzung wurde beendet oder neu geladen."); }
            catch (IOException) { /* Setup will close an abandoned claim on the next load. */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}
#endif
