using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace AshenCrypt.WorldForge.EditorTools
{
    public sealed partial class WFAssetIntakeWindow
    {
        private const int CloudPageSize = 12;
        private const int CloudMaxOffset = 30000;

        [SerializeField] private bool cloudOpen;
        [SerializeField] private string cloudQuery = "";
        [SerializeField] private string cloudCategory = "";
        [SerializeField] private string cloudPackage = "";
        private Task<Action> cloudRequest;
        private CancellationTokenSource cloudCancellation;
        private string cloudActivity;
        private string cloudError;
        private bool cloudOpened;
        private JObject cloudPage, cloudPageSearch, cloudSelection, cloudDetails, cloudStage;
        private CloudImportResult cloudImported;
        private Texture2D cloudPreview;
        private string cloudPreviewHash;
        private readonly Dictionary<string, CloudModelMeasurement> cloudModelMeasurements =
            new Dictionary<string, CloudModelMeasurement>(StringComparer.Ordinal);

        private sealed class CloudModelMeasurement
        {
            public string Size, Counts, Setup;
        }

        private static string DirectorHome => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "unity-game-director");

        private void BeginCloudRequest<T>(string activity, Func<CancellationToken, T> job, Action<T> accept)
        {
            if (cloudRequest != null) return;
            cloudError = null;
            cloudActivity = activity;
            cloudCancellation = new CancellationTokenSource();
            var token = cloudCancellation.Token;
            cloudRequest = Task.Run(() =>
            {
                T result = job(token);
                return (Action)(() => accept(result));
            }, token);
        }

        private void UpdateCloudCatalog()
        {
            if (cloudRequest == null || !cloudRequest.IsCompleted) return;
            var completed = cloudRequest;
            cloudRequest = null;
            cloudCancellation.Dispose();
            cloudCancellation = null;
            string activity = cloudActivity;
            try { completed.GetAwaiter().GetResult()(); }
            catch (Exception error) { cloudError = activity + "\n" + error.Message; }
            Repaint();
        }

        private void StopCloudRequest()
        {
            if (cloudRequest == null) return;
            cloudCancellation.Cancel();
            var cancellation = cloudCancellation;
            _ = cloudRequest.ContinueWith(task =>
            {
                _ = task.Exception;
                cancellation.Dispose();
            }, TaskScheduler.Default);
            cloudRequest = null;
            cloudCancellation = null;
            cloudOpened = false;
        }

        private void ClearCloudPreview()
        {
            if (cloudPreview != null) DestroyImmediate(cloudPreview);
            cloudPreview = null;
            cloudPreviewHash = null;
        }

        private void SelectCloudAsset(JObject row)
        {
            cloudSelection = row;
            cloudDetails = null;
            cloudStage = null;
            cloudImported = null;
            cloudModelMeasurements.Clear();
            ClearCloudPreview();
        }

        private void SearchCloudCatalog(int offset)
        {
            var query = new JObject
            {
                ["action"] = "search", ["query"] = cloudQuery.Trim(), ["category"] = cloudCategory,
                ["package"] = cloudPackage.Trim(), ["offset"] = offset, ["limit"] = CloudPageSize
            };
            BeginCloudRequest("Gespeicherten Cloud-Katalog durchsuchen", token => CallCloudCatalog(DirectorHome, query, token), page =>
            {
                if (!(page["assets"] is JArray) || !(page["categories"] is JArray) ||
                    CloudInteger(page, "offset") != offset || CloudInteger(page, "total") < 0 ||
                    string.IsNullOrEmpty(CloudString(page, "refreshedAt")))
                    throw new InvalidDataException("Die Suchantwort des Directors ist unvollständig.");
                cloudPage = page;
                cloudPageSearch = query;
                SelectCloudAsset(null);
            });
        }

        private void RefreshCloudCatalog()
        {
            BeginCloudRequest("Cloud-Katalog aktualisieren",
                token => CallCloudCatalog(DirectorHome, new JObject { ["action"] = "refresh" }, token),
                _ => SearchCloudCatalog(0));
        }

        private void RequestSelectedCloudAsset(string action)
        {
            var selection = cloudSelection;
            var command = new JObject
            {
                ["action"] = action, ["assetId"] = CloudString(selection, "assetId"),
                ["version"] = CloudString(selection, "version"), ["updated"] = CloudString(selection, "updated")
            };
            switch (action)
            {
                case "details":
                    cloudDetails = null;
                    BeginCloudRequest("Cloud-Quellen prüfen", token => CallCloudCatalog(DirectorHome, command, token), result =>
                    {
                        RequireCloudSelection(result["asset"] as JObject, selection);
                        cloudDetails = result;
                    });
                    break;
                case "preview":
                    ClearCloudPreview();
                    BeginCloudRequest("Cloud-Vorschaubild laden", token =>
                    {
                        var result = CallCloudCatalog(DirectorHome, command, token);
                        RequireCloudSelection(result["asset"] as JObject, selection);
                        return (ReadCloudPreview(DirectorHome, result), CloudString(result, "sha256"));
                    }, preview =>
                    {
                        var image = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                        if (!ImageConversion.LoadImage(image, preview.Item1, true))
                        {
                            DestroyImmediate(image);
                            throw new InvalidDataException("Unity konnte das Cloud-Vorschaubild nicht lesen.");
                        }
                        cloudPreview = image;
                        cloudPreviewHash = preview.Item2;
                    });
                    break;
                case "stage":
                    cloudStage = null;
                    cloudImported = null;
                    command["execute"] = true;
                    BeginCloudRequest("Gewählte Version und Abhängigkeiten bereitstellen",
                        token => CallCloudCatalog(DirectorHome, command, token), result =>
                        {
                            RequireCloudSelection(result, selection);
                            cloudStage = result;
                        });
                    break;
            }
        }

        private void ImportSelectedCloudAsset()
        {
            var stage = cloudStage;
            var selection = cloudSelection;
            string assetsPath = Application.dataPath;
            cloudImported = null;
            cloudModelMeasurements.Clear();
            BeginCloudRequest("Prüfsummen des bereitgestellten Imports vergleichen",
                token => ReadCloudImport(DirectorHome, stage, selection, token), plan =>
                {
                    cloudImported = ImportCloudAsset(plan, assetsPath);
                    feedback = "Aus Arelogic Cloud importiert: " + cloudImported.Folder;
                });
        }

        private static CloudModelMeasurement MeasureCloudModel(GameObject model)
        {
            var size = WFAssetIntakeEvaluator.MeasureLocalSize(model);
            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var meshes = model.GetComponentsInChildren<MeshFilter>(true).Select(filter => filter.sharedMesh)
                .Concat(skinned.Select(renderer => renderer.sharedMesh)).Where(mesh => mesh != null).Distinct().ToArray();
            long triangles = 0;
            foreach (var mesh in meshes)
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                    if (mesh.GetTopology(submesh) == MeshTopology.Triangles) triangles += mesh.GetIndexCount(submesh) / 3;
            long vertices = meshes.Sum(mesh => (long)mesh.vertexCount);
            int materials = model.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material != null).Distinct().Count();
            int lods = model.GetComponentsInChildren<LODGroup>(true).Sum(group => group.lodCount);
            int colliders = model.GetComponentsInChildren<Collider>(true).Length + model.GetComponentsInChildren<Collider2D>(true).Length;
            bool rig = skinned.Any(renderer => renderer.rootBone != null || renderer.bones.Any(bone => bone != null));
            return new CloudModelMeasurement
            {
                Size = size.sqrMagnitude > 0 && !float.IsInfinity(size.sqrMagnitude)
                    ? size.ToString("F2") + " m" : "Keine belastbaren Mesh-Grenzen",
                Counts = $"{meshes.Length} Meshes · {vertices} Vertices · {triangles} Dreiecke · {materials} Materialien",
                Setup = $"{lods} LOD-Stufen · {colliders} Collider · Rig {(rig ? "vorhanden" : "nicht vorhanden")}"
            };
        }

        private void ReviewCatalogModel(string path, GameObject model)
        {
            if (model == null || AssetDatabase.GetAssetPath(model) != path)
                throw new InvalidOperationException("Das gewählte Cloud-Modell ist im Projekt nicht mehr verfügbar.");
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Unity konnte die Modell-GUID nicht prüfen.");
            if (!InScope(path))
            {
                selectedFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(CloudAssetRoot);
                rootFolder = CloudAssetRoot;
                entries.Clear();
                changedPaths.Clear();
            }
            runtimeBoundNames = WFAssetIntakeEvaluator.CollectRuntimeBoundNames();
            Upsert(guid, path, model);
            selectedGuid = guid;
            search = "";
            EditorGUIUtility.PingObject(model);
            feedback = "Cloud-Modell zur bestehenden Einzelprüfung geladen: " + path;
        }

        private void DrawCloudCatalog()
        {
            cloudOpen = EditorGUILayout.Foldout(cloudOpen, "Arelogic Unity Cloud – Asset-Katalog", true);
            if (!cloudOpen) return;
            if (!cloudOpened)
            {
                cloudOpened = true;
                SearchCloudCatalog(0);
            }
            if (cloudRequest != null) EditorGUILayout.HelpBox(cloudActivity + " …", MessageType.Info);
            if (!string.IsNullOrEmpty(cloudError)) EditorGUILayout.HelpBox(cloudError, MessageType.Error);

            using (new EditorGUI.DisabledScope(cloudRequest != null))
            {
                EditorGUI.BeginChangeCheck();
                cloudQuery = EditorGUILayout.TextField("Katalogsuche", cloudQuery);
                var categories = (cloudPage?["categories"] as JArray ?? new JArray()).OfType<JObject>().ToArray();
                int categoryIndex = Array.FindIndex(categories, row => CloudString(row, "id") == cloudCategory) + 1;
                var names = new[] { "Alle Kategorien" }.Concat(categories.Select(row => CloudString(row, "name"))).ToArray();
                int choice = EditorGUILayout.Popup("Kategorie", categoryIndex, names);
                cloudCategory = choice == 0 ? "" : CloudString(categories[choice - 1], "id");
                cloudPackage = EditorGUILayout.TextField("Paketfilter (ID oder Ordner)", cloudPackage);
                bool filtersChanged = EditorGUI.EndChangeCheck();
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Suchen") || filtersChanged && choice != categoryIndex) SearchCloudCatalog(0);
                    if (GUILayout.Button("Cloud-Katalog aktualisieren")) RefreshCloudCatalog();
                }

                if (cloudPage == null) return;
                EditorGUILayout.LabelField(new GUIContent("Gespeicherter Cloud-Stand", CloudString(cloudPage, "snapshotSha256")),
                    new GUIContent(ShowCloudValue(cloudPage, "refreshedAt")));
                var assets = (JArray)cloudPage["assets"];
                int offset = (int)CloudInteger(cloudPage, "offset");
                long total = CloudInteger(cloudPage, "total");
                bool filtersPending = CloudString(cloudPageSearch, "query") != cloudQuery.Trim() ||
                    CloudString(cloudPageSearch, "category") != cloudCategory || CloudString(cloudPageSearch, "package") != cloudPackage.Trim();
                if (assets.Count == 0) EditorGUILayout.HelpBox("Keine Assets auf dieser Seite gefunden.", MessageType.Info);
                foreach (var row in assets.OfType<JObject>())
                {
                    string icon = ReferenceEquals(row, cloudSelection) ? "▶ " : "";
                    string label = icon + ShowCloudValue(row, "name") + " | Version " + ShowCloudValue(row, "version");
                    if (GUILayout.Button(new GUIContent(label, CloudString(row, "assetId")), EditorStyles.miniButtonLeft))
                        SelectCloudAsset(row);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(filtersPending || offset == 0))
                        if (GUILayout.Button("Zurück")) SearchCloudCatalog(Math.Max(0, offset - CloudPageSize));
                    EditorGUILayout.LabelField(assets.Count == 0 ? "0 Treffer" : $"{offset + 1}–{offset + assets.Count} von {total}");
                    using (new EditorGUI.DisabledScope(filtersPending || offset + CloudPageSize >= total || offset + CloudPageSize > CloudMaxOffset))
                        if (GUILayout.Button("Weiter")) SearchCloudCatalog(offset + CloudPageSize);
                }
                if (cloudSelection != null) DrawCloudSelection(categories);
            }
        }

        private void DrawCloudSelection(JObject[] categories)
        {
            var row = cloudDetails?["asset"] as JObject ?? cloudSelection;
            EditorGUILayout.LabelField(ShowCloudValue(row, "name"), EditorStyles.boldLabel);
            DrawCloudField("Cloud-Asset-ID", row, "assetId");
            DrawCloudField("Cloud-Version", row, "version");
            DrawCloudField("Cloud-Änderungsstand", row, "updated");
            DrawCloudField("Quellherkunft", row, "origin");
            DrawCloudField("Store-Paket-ID", row, "packageId");
            DrawCloudField("Store-Paketversion", row, "packageVersion");
            DrawCloudField("Quellordner", row, "packageFolder");
            var tags = (row["categories"] as JArray ?? new JArray()).Values<string>()
                .Select(id => CloudString(categories.FirstOrDefault(c => CloudString(c, "id") == id), "name") ?? id);
            EditorGUILayout.LabelField("Kategorien", string.Join(", ", tags));
            var quality = row["quality"] as JObject;
            EditorGUILayout.LabelField("Qualitätsmesswerte", quality != null && quality.HasValues
                ? ShowCloudValue(row, "qualitySource") : "Unbekannt");
            if (quality != null)
                foreach (var pair in quality)
                    EditorGUILayout.LabelField(pair.Key, pair.Value.ToString());

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cloud-Quellen prüfen")) RequestSelectedCloudAsset("details");
                using (new EditorGUI.DisabledScope(row["previewAvailable"]?.Value<bool>() != true))
                    if (GUILayout.Button("Vorschaubild laden")) RequestSelectedCloudAsset("preview");
            }
            if (row["previewAvailable"]?.Value<bool>() != true)
                EditorGUILayout.LabelField("Cloud-Vorschau", "Keine verfügbar");
            if (cloudPreview != null)
            {
                var rect = GUILayoutUtility.GetRect(180, 130, GUILayout.ExpandWidth(false));
                GUI.DrawTexture(rect, cloudPreview, ScaleMode.ScaleToFit);
                EditorGUILayout.LabelField(new GUIContent("Cloud-Vorschaubild · SHA-256 geprüft", cloudPreviewHash), EditorStyles.miniLabel);
            }
            if (cloudDetails != null)
            {
                var files = (cloudDetails["sourceFiles"] as JArray ?? new JArray()).OfType<JObject>();
                EditorGUILayout.LabelField("Cloud-Quellen zur ausgewählten Version", EditorStyles.boldLabel);
                foreach (var file in files)
                    EditorGUILayout.LabelField(ShowCloudValue(file, "path") +
                        (file["hasBytes"]?.Value<bool>() == true ? "" : " · Upload fehlt"), EditorStyles.wordWrappedMiniLabel);
                int dependencies = (cloudDetails["dependencies"] as JArray)?.Count ?? 0;
                EditorGUILayout.LabelField("Direkte Cloud-Abhängigkeiten", dependencies.ToString());
            }

            if (GUILayout.Button("Gewählte Version und Abhängigkeiten bereitstellen")) RequestSelectedCloudAsset("stage");
            if (cloudStage == null) return;
            EditorGUILayout.LabelField($"Bereitgestellt: {(cloudStage["files"] as JArray)?.Count ?? 0} Dateien · " +
                $"{CloudInteger(cloudStage, "dependencyCount")} Cloud-Abhängigkeiten", EditorStyles.boldLabel);
            if (GUILayout.Button("Bereitgestellte Dateien in PrivateArt importieren")) ImportSelectedCloudAsset();
            if (cloudImported == null) return;
            EditorGUILayout.LabelField(cloudImported.Folder, EditorStyles.wordWrappedMiniLabel);
            if (cloudImported.ReusedFiles > 0)
                EditorGUILayout.LabelField("Geprüfte Dateien aus früheren Cloud-Importen", cloudImported.ReusedFiles.ToString());
            EditorGUILayout.LabelField(new GUIContent("Quellbeleg öffnen · SHA-256 geprüft", ShowCloudValue(cloudStage, "manifestSha256")), EditorStyles.miniLabel);
            if (GUILayout.Button("Quellbeleg im Projekt zeigen"))
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(cloudImported.Folder + "/manifest.json"));
            foreach (string path in cloudImported.SelectedPaths)
            {
                EditorGUILayout.LabelField(path, EditorStyles.wordWrappedMiniLabel);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    if (GUILayout.Button("Datei im Projekt zeigen")) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                    continue;
                }
                if (!cloudModelMeasurements.TryGetValue(path, out var measurement))
                {
                    measurement = MeasureCloudModel(model);
                    cloudModelMeasurements.Add(path, measurement);
                }
                EditorGUILayout.LabelField("Lokale Unity-Meshmaße", measurement.Size);
                EditorGUILayout.LabelField(measurement.Counts, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField(measurement.Setup, EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("Modell zur Einzelprüfung öffnen")) Safely(() => ReviewCatalogModel(path, model));
            }
        }

        private static void DrawCloudField(string label, JObject value, string key) =>
            EditorGUILayout.LabelField(label, ShowCloudValue(value, key));

        private static string ShowCloudValue(JObject value, string key)
        {
            string text = CloudString(value, key);
            return string.IsNullOrEmpty(text) ? "Unbekannt" : text;
        }

        private static string CloudString(JObject value, string key) =>
            value?[key]?.Type == JTokenType.String ? value[key].Value<string>() : null;

        private static long CloudInteger(JObject value, string key) =>
            value?[key]?.Type == JTokenType.Integer ? value[key].Value<long>() : -1;

        private static JObject ReadCloudJson(string json)
        {
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 };
            var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new InvalidDataException("Unerwartete Daten nach der Director-JSON-Antwort.");
            return result;
        }

        internal static JObject CallCloudCatalog(string directorHome, JObject arguments, CancellationToken token)
        {
            string script = Path.Combine(directorHome, "scripts", "mcp_server.py");
            string config = Path.Combine(directorHome, "project.json");
            if (!File.Exists(script) || !File.Exists(config))
                throw new InvalidOperationException("Die Director-Installation oder Projektkonfiguration fehlt für dieses Benutzerkonto.");
            var start = new ProcessStartInfo("python3")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
            };
            start.ArgumentList.Add(script);
            start.ArgumentList.Add("--config");
            start.ArgumentList.Add(config);
            token.ThrowIfCancellationRequested();
            using var process = Process.Start(start) ?? throw new IOException("Der installierte Unity Game Director konnte nicht starten.");
            var stderr = process.StandardError.ReadToEndAsync();
            var clock = Stopwatch.StartNew();
            string action = CloudString(arguments, "action");
            var timeout = TimeSpan.FromSeconds(action == "refresh" ? 920 : action == "stage" ? 190 : 55);
            try
            {
                void Send(JObject request)
                {
                    request["jsonrpc"] = "2.0";
                    process.StandardInput.WriteLine(request.ToString(Formatting.None));
                    process.StandardInput.Flush();
                }
                JObject Receive(int id)
                {
                    for (int lineNumber = 0; lineNumber < 32; lineNumber++)
                    {
                        var read = process.StandardOutput.ReadLineAsync();
                        int remaining = (int)(timeout - clock.Elapsed).TotalMilliseconds;
                        if (remaining <= 0 || !read.Wait(remaining, token))
                            throw new TimeoutException("Der Director hat innerhalb des Zeitlimits nicht geantwortet.");
                        string line = read.GetAwaiter().GetResult();
                        if (line == null) throw new IOException("Der Director wurde vor seiner Antwort beendet.");
                        if (line.Length > 2 * 1024 * 1024) throw new InvalidDataException("Director-Antwort zu groß.");
                        var message = ReadCloudJson(line);
                        if (CloudString(message, "jsonrpc") == "2.0" && CloudInteger(message, "id") == id)
                            return message;
                    }
                    throw new InvalidDataException("Der Director lieferte keine passende JSON-RPC-Antwort.");
                }

                Send(new JObject
                {
                    ["id"] = 1, ["method"] = "initialize",
                    ["params"] = new JObject
                    {
                        ["protocolVersion"] = "2024-11-05", ["capabilities"] = new JObject(),
                        ["clientInfo"] = new JObject { ["name"] = "Ashen Crypt World Forge", ["version"] = "1" }
                    }
                });
                if (string.IsNullOrEmpty(CloudString(Receive(1)["result"] as JObject, "protocolVersion")))
                    throw new IOException("Der Director hat die MCP-Sitzung nicht initialisiert.");
                Send(new JObject { ["method"] = "notifications/initialized" });
                Send(new JObject
                {
                    ["id"] = 2, ["method"] = "tools/call",
                    ["params"] = new JObject { ["name"] = "asset_catalog", ["arguments"] = arguments }
                });
                process.StandardInput.Close();
                var response = Receive(2);
                var payload = response["result"]?["structuredContent"] as JObject;
                if (CloudString(payload, "action") != "asset_catalog" || payload?["ok"]?.Type != JTokenType.Boolean)
                    throw new IOException("Die Director-Installation hat keine gültige Antwort für asset_catalog geliefert.");
                if (!payload.Value<bool>("ok")) throw new IOException(DescribeCloudError(payload));
                return payload["data"] as JObject ?? throw new InvalidDataException("Der Director lieferte keine Katalogdaten.");
            }
            finally
            {
                if (!process.WaitForExit(250))
                    try { process.Kill(); }
                    catch (InvalidOperationException) when (process.HasExited) { }
                if (stderr.IsFaulted) _ = stderr.Exception;
            }
        }

        private static string DescribeCloudError(JObject payload)
        {
            string code = CloudString(payload, "error") ?? "UNKNOWN_CLOUD_CATALOG_ERROR";
            switch (code)
            {
                case "CLOUD_CATALOG_NOT_CONFIGURED": return "Für den Director fehlt die Arelogic-Katalogkonfiguration.";
                case "CLOUD_CATALOG_REFRESH_REQUIRED": return "Es ist noch kein Cloud-Katalog gespeichert. Bitte den Cloud-Katalog aktualisieren.";
                case "ASSET_VERSION_NOT_IN_CATALOG":
                case "CATALOG_ASSET_CHANGED_RESELECT":
                case "CLOUD_ASSET_CHANGED_REFRESH":
                case "CLOUD_ASSET_CHANGED_DURING_DOWNLOAD": return "Die Auswahl ist veraltet. Bitte den Katalog aktualisieren und die Version erneut auswählen. (" + code + ")";
                case "NO_PREVIEW_IMAGE_IN_CLOUD": return "Diese Cloud-Version hat kein ladbares Vorschaubild.";
                default:
                    long httpStatus = CloudInteger(payload, "httpStatus");
                    return "Director-Katalogfehler: " + code + (httpStatus > 0 ? $" (HTTP {httpStatus})" : "");
            }
        }
    }
}
