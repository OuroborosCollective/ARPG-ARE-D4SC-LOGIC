using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace AshenCrypt.WorldForge.EditorTools
{
    public sealed partial class WFAssetIntakeWindow
    {
        private const string CloudAssetRoot = "Assets/PrivateArt/CloudCatalog";
        private const string CloudSchema = "ashen.director.cloud-catalog.v1";
        private const string UnityImportReceipt = ".unity-import.json";
        private const string UnityImportSchema = "ashen.worldforge.cloud-import.v1";
        private const int CloudFileLimit = 160 * 1024 * 1024;
        private const int CloudBundleLimit = 400 * 1024 * 1024;
        private const int CloudManifestLimit = 1024 * 1024;
        private static readonly HashSet<string> CloudArtExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".fbx", ".obj", ".mtl", ".glb", ".gltf", ".bin", ".prefab", ".mat",
            ".anim", ".controller", ".overridecontroller", ".png", ".jpg", ".jpeg",
            ".tga", ".dds", ".psd", ".exr", ".hdr", ".tif", ".tiff", ".wav", ".ogg", ".mp3", ".aiff"
        };
        private static readonly HashSet<string> UnitySpecialFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Editor", "Editor Default Resources", "Gizmos", "Plugins", "Resources", "Standard Assets", "StreamingAssets", "WebGLTemplates"
        };
        private static readonly HashSet<string> RelativeCloudFormats = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".obj", ".mtl", ".glb", ".gltf", ".bin" };

        internal sealed class CloudImportFile
        {
            public string Path, Sha, Guid;
            public long Bytes;
            public bool Selected;
        }

        internal sealed class CloudImportPlan
        {
            public string Bundle, Name, ManifestSha, Project, DirectorRoot;
            public CloudImportFile[] Files;
        }

        internal sealed class CloudImportResult
        {
            public string Folder;
            public string[] SelectedPaths;
            public int ReusedFiles;
        }

        private static bool IsCloudHex(string value, int length) =>
            value != null && value.Length == length && value.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f');

        private static bool IsCloudUuid(string value) =>
            Guid.TryParseExact(value, "D", out var parsed) && parsed.ToString("D") == value;

        private static void RequireCloudSelection(JObject response, JObject selection)
        {
            string id = CloudString(selection, "assetId");
            string version = CloudString(selection, "version");
            string updated = CloudString(selection, "updated");
            if (!IsCloudHex(id, 24) || !IsCloudUuid(version) || string.IsNullOrEmpty(updated) ||
                id != CloudString(response, "assetId") || version != CloudString(response, "version") ||
                updated != CloudString(response, "updated"))
                throw new InvalidDataException("Asset-ID, Version oder Änderungsstand des Directors weichen von der Auswahl ab.");
        }

        private static FileAttributes? CloudAttributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static bool SameCloudPath(string left, string right) =>
            string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
                Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        private static void RejectCloudLinks(string fullPath, string trustedRoot)
        {
            for (string part = Path.GetFullPath(fullPath); part != null; part = Path.GetDirectoryName(part))
            {
                if ((CloudAttributes(part) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint)
                    throw new IOException("Symbolischer Link im Cloud-Eingang: " + part);
                if (SameCloudPath(part, trustedRoot)) return;
            }
            throw new InvalidDataException("Pfad außerhalb des Cloud-Vertrauensbereichs: " + fullPath);
        }

        private static string RequireCloudChild(string trustedRoot, string root, string path)
        {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path != Path.GetFullPath(path) ||
                Path.GetDirectoryName(path) != Path.GetFullPath(root))
                throw new InvalidDataException("Der Director lieferte einen Pfad außerhalb seines Cloud-Katalogs.");
            RejectCloudLinks(path, trustedRoot);
            return path;
        }

        private static string CloudHash(Stream source)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(source)).Replace("-", "").ToLowerInvariant();
        }

        private static byte[] ReadCloudBytes(string trustedRoot, string path, int maxBytes)
        {
            RejectCloudLinks(path, trustedRoot);
            using var file = File.OpenRead(path);
            if (file.Length <= 0 || file.Length > maxBytes) throw new InvalidDataException("Unzulässige Cloud-Dateigröße: " + path);
            var bytes = new byte[(int)file.Length];
            int position = 0;
            while (position < bytes.Length)
            {
                int read = file.Read(bytes, position, bytes.Length - position);
                if (read == 0) throw new EndOfStreamException("Unvollständige Cloud-Datei: " + path);
                position += read;
            }
            if (file.ReadByte() != -1) throw new InvalidDataException("Cloud-Dateigröße hat sich geändert: " + path);
            return bytes;
        }

        private static byte[] ReadCloudBytes(string trustedRoot, string path, int maxBytes, string expectedHash)
        {
            if (!IsCloudHex(expectedHash, 64)) throw new InvalidDataException("Cloud-SHA-256 fehlt oder ist ungültig.");
            byte[] bytes = ReadCloudBytes(trustedRoot, path, maxBytes);
            using var buffer = new MemoryStream(bytes, false);
            if (CloudHash(buffer) != expectedHash)
                throw new InvalidDataException("Cloud-SHA-256 stimmt nicht: " + path);
            return bytes;
        }

        private static byte[] ReadCloudPreview(string directorHome, JObject response)
        {
            string path = RequireCloudChild(directorHome, Path.Combine(directorHome, "asset-catalog", "previews"), CloudString(response, "previewPath"));
            if (Path.GetExtension(path) != ".png" && Path.GetExtension(path) != ".jpg" && Path.GetExtension(path) != ".jpeg")
                throw new InvalidDataException("Unbekanntes Format für die Cloud-Vorschau.");
            return ReadCloudBytes(directorHome, path, 6 * 1024 * 1024, CloudString(response, "sha256"));
        }

        private static string CloudFilePath(string folder, string relative) => Path.Combine(folder, "source", relative);

        private static void VerifyCloudFile(string trustedRoot, string path, CloudImportFile expected)
        {
            RejectCloudLinks(path, trustedRoot);
            using var stream = File.OpenRead(path);
            if (stream.Length != expected.Bytes || CloudHash(stream) != expected.Sha)
                throw new InvalidDataException("Dateigröße oder SHA-256 weicht vom Cloud-Beleg ab: " + expected.Path);
        }

        private static string ReadCloudMetaGuid(string path)
        {
            using var stream = new StreamReader(path);
            // Unity writes the top-level GUID before importer settings and external object references.
            for (int i = 0; i < 10; i++)
            {
                string line = stream.ReadLine();
                if (line == null) break;
                if (!line.StartsWith("guid:", StringComparison.Ordinal)) continue;
                string value = line.Substring(5).Trim();
                return IsCloudHex(value, 32) ? value : null;
            }
            return null;
        }

        private static void ValidateCloudPath(string relative, Dictionary<string, string> directories)
        {
            if (string.IsNullOrEmpty(relative) || relative.Length > 400 || relative.Any(char.IsControl) ||
                relative.IndexOfAny(new[] { '\\', ':', '"', '<', '>', '|', '?', '*' }) >= 0)
                throw new InvalidDataException("Ungültiger relativer Cloud-Quellpfad.");
            string prefix = "";
            var segments = relative.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment.Length == 0 || segment.Length > 180 || segment.StartsWith(".", StringComparison.Ordinal) ||
                    segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal) ||
                    segment.EndsWith("~", StringComparison.Ordinal))
                    throw new InvalidDataException("Ungültiger relativer Cloud-Quellpfad: " + relative);
                if (i == segments.Length - 1) break;
                if (UnitySpecialFolders.Contains(segment) || segment.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unity-Sonderordner kann nicht privat importiert werden: " + relative);
                prefix += segment;
                if (directories.TryGetValue(prefix, out string known) && known != prefix)
                    throw new InvalidDataException("Cloud-Quellordner unterscheiden sich nur in der Schreibweise: " + relative);
                directories[prefix] = prefix;
                prefix += "/";
            }
        }

        internal static CloudImportPlan ReadCloudImport(string directorHome, JObject stage, JObject selection, CancellationToken token)
        {
            RequireCloudSelection(stage, selection);
            string bundle = RequireCloudChild(directorHome, Path.Combine(directorHome, "asset-catalog", "staged"), CloudString(stage, "bundlePath"));
            string bundleName = Path.GetFileName(bundle);
            string assetId = CloudString(stage, "assetId");
            string version = CloudString(stage, "version");
            string prefix = assetId + "-" + version + "-";
            if (!bundleName.StartsWith(prefix, StringComparison.Ordinal) || !IsCloudHex(bundleName.Substring(prefix.Length), 20))
                throw new InvalidDataException("Der Name des Cloud-Ordners passt nicht zur gewählten Version.");

            string manifestSha = CloudString(stage, "manifestSha256");
            var manifest = ReadCloudJson(new UTF8Encoding(false, true).GetString(
                ReadCloudBytes(directorHome, Path.Combine(bundle, "manifest.json"), CloudManifestLimit, manifestSha)));
            RequireCloudSelection(manifest, selection);
            if (CloudString(manifest, "schema") != CloudSchema || !IsCloudUuid(CloudString(manifest, "projectId")) ||
                manifest.Properties().Any(field => !JToken.DeepEquals(field.Value, stage[field.Name])) ||
                !(manifest["files"] is JArray rows) || rows.Count == 0 || rows.Count > 400)
                throw new InvalidDataException("Der Cloud-Quellbeleg entspricht nicht der Bereitstellungsantwort.");

            var files = new Dictionary<string, CloudImportFile>(StringComparer.OrdinalIgnoreCase);
            var directories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var tokenRow in rows)
            {
                token.ThrowIfCancellationRequested();
                var row = tokenRow as JObject;
                string relative = CloudString(row, "path");
                ValidateCloudPath(relative, directories);
                string sourceId = CloudString(row, "assetId");
                string sourceVersion = CloudString(row, "version");
                long bytes = CloudInteger(row, "bytes");
                string sha = CloudString(row, "sha256");
                string assetPath = relative.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) ? relative.Substring(0, relative.Length - 5) : relative;
                if (!CloudArtExtensions.Contains(Path.GetExtension(assetPath)))
                    throw new InvalidDataException("Dateityp für privaten Art-Import nicht zugelassen: " + relative);
                if (!IsCloudHex(sourceId, 24) || !IsCloudUuid(sourceVersion) || bytes <= 0 || bytes > CloudFileLimit ||
                    !IsCloudHex(sha, 64) || files.ContainsKey(relative))
                    throw new InvalidDataException("Unvollständiger oder doppelter Dateibeleg: " + relative);
                total += bytes;
                if (total > CloudBundleLimit) throw new InvalidDataException("Cloud-Paket überschreitet die Importgröße.");
                var file = new CloudImportFile { Path = relative, Sha = sha, Bytes = bytes, Selected = sourceId == assetId && sourceVersion == version };
                string path = CloudFilePath(bundle, relative);
                VerifyCloudFile(directorHome, path, file);
                if (assetPath != relative)
                {
                    file.Guid = ReadCloudMetaGuid(path);
                    if (file.Guid == null) throw new InvalidDataException("Unity-GUID fehlt im Cloud-Quellbeleg: " + relative);
                }
                files.Add(relative, file);
            }

            var guids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in files.Values)
            {
                if (directories.ContainsKey(file.Path))
                    throw new InvalidDataException("Cloud-Pfad wird als Datei und als Ordner verwendet: " + file.Path);
                if (file.Guid == null) continue;
                string sourcePath = file.Path.Substring(0, file.Path.Length - 5);
                if (!files.TryGetValue(sourcePath, out var source) || source.Path != sourcePath || !guids.Add(file.Guid))
                    throw new InvalidDataException("Unity-Metadatei hat keine passende Quelle oder wiederholt eine GUID: " + file.Path);
            }
            if (total != CloudInteger(manifest, "bytes") || !files.Values.Any(file => file.Selected && file.Guid == null))
                throw new InvalidDataException("Dateisumme oder Auswahl im Cloud-Quellbeleg ist unvollständig.");
            return new CloudImportPlan
            {
                DirectorRoot = directorHome, Bundle = bundle, Name = bundleName, ManifestSha = manifestSha,
                Project = CloudString(manifest, "projectId"), Files = files.Values.ToArray()
            };
        }

        private static IEnumerable<string> CloudProjectMetaFiles(string folder)
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
            {
                var attributes = CloudAttributes(entry);
                if (!attributes.HasValue || (attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint) continue;
                string name = Path.GetFileName(entry);
                if (name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith("~", StringComparison.Ordinal)) continue;
                if ((attributes & FileAttributes.Directory) == FileAttributes.Directory)
                {
                    foreach (string meta in CloudProjectMetaFiles(entry)) yield return meta;
                }
                else if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) yield return entry;
            }
        }

        private static string AbsoluteCloudProjectPath(string assetsPath, string projectPath) =>
            Path.Combine(assetsPath, projectPath.Substring("Assets/".Length));

        private static JObject ReadCloudImportReceipt(string trustedRoot, string folder)
        {
            string path = Path.Combine(folder, UnityImportReceipt);
            if (!CloudAttributes(path).HasValue) return null;
            var receipt = ReadCloudJson(Encoding.UTF8.GetString(ReadCloudBytes(trustedRoot, path, CloudManifestLimit)));
            if (CloudString(receipt, "schema") != UnityImportSchema || !IsCloudHex(CloudString(receipt, "manifestSha256"), 64) ||
                !(receipt["metadata"] is JArray metadata) || metadata.Count > 400)
                throw new InvalidDataException("Ungültiger lokaler Cloud-Importbeleg: " + path);
            return receipt;
        }

        private static string RecordedCloudMetaHash(JObject receipt, string manifestSha, CloudImportFile meta, string assetPath)
        {
            if (receipt == null) return meta.Sha;
            if (CloudString(receipt, "manifestSha256") != manifestSha)
                throw new InvalidDataException("Der lokale Importbeleg gehört zu einem anderen Cloud-Manifest.");
            var row = ((JArray)receipt["metadata"]).OfType<JObject>().SingleOrDefault(item => CloudString(item, "path") == meta.Path);
            string nativeSha = CloudString(row, "unitySha256");
            if (CloudString(row, "assetPath") != assetPath || CloudString(row, "guid") != meta.Guid ||
                CloudString(row, "sourceSha256") != meta.Sha || !IsCloudHex(nativeSha, 64))
                throw new InvalidDataException("Der lokale Unity-Metadatenbeleg passt nicht zum Cloud-Pfad: " + meta.Path);
            return nativeSha;
        }

        private static string VerifyCloudMeta(string trustedRoot, string path, CloudImportFile meta, string expectedSha = null)
        {
            RejectCloudLinks(path, trustedRoot);
            if (ReadCloudMetaGuid(path) != meta.Guid)
                throw new InvalidDataException("Unity-Metadatei hat eine andere GUID: " + path);
            using var stream = File.OpenRead(path);
            string hash = CloudHash(stream);
            if (expectedSha != null && hash != expectedSha)
                throw new InvalidDataException("Lokale Unity-Metadaten weichen vom Importbeleg ab: " + path);
            return hash;
        }

        private static void VerifySharedCloudAsset(CloudImportPlan plan, string assetsPath, CloudImportFile source,
            CloudImportFile meta, string indexedPath)
        {
            string prefix = CloudAssetRoot + "/";
            string suffix = "/source/" + source.Path;
            if (!indexedPath.StartsWith(prefix, StringComparison.Ordinal) || !indexedPath.EndsWith(suffix, StringComparison.Ordinal) ||
                indexedPath.Length <= prefix.Length + suffix.Length)
                throw new IOException("Unity-GUID ist außerhalb eines passenden privaten Cloud-Imports belegt: " + indexedPath);
            string previousName = indexedPath.Substring(prefix.Length, indexedPath.Length - prefix.Length - suffix.Length);
            if (previousName.Length != 82 || previousName[24] != '-' || previousName[61] != '-' ||
                !IsCloudHex(previousName.Substring(0, 24), 24) || !IsCloudUuid(previousName.Substring(25, 36)) ||
                !IsCloudHex(previousName.Substring(62), 20))
                throw new IOException("Vorhandene Unity-GUID hat keinen gültigen Cloud-Importpfad: " + indexedPath);

            string folder = AbsoluteCloudProjectPath(assetsPath, prefix + previousName);
            var receipt = ReadCloudImportReceipt(assetsPath, folder);
            string ownerSha = CloudString(receipt, "manifestSha256");
            string manifestPath = Path.Combine(folder, "manifest.json");
            var bytes = receipt == null ? ReadCloudBytes(assetsPath, manifestPath, CloudManifestLimit) : ReadCloudBytes(assetsPath, manifestPath, CloudManifestLimit, ownerSha);
            var manifest = ReadCloudJson(Encoding.UTF8.GetString(bytes));
            var files = manifest["files"] as JArray;
            if (CloudString(manifest, "schema") != CloudSchema || CloudString(manifest, "projectId") != plan.Project ||
                CloudString(manifest, "assetId") != previousName.Substring(0, 24) || CloudString(manifest, "version") != previousName.Substring(25, 36) ||
                files == null || !ContainsFile(source) || !ContainsFile(meta))
                throw new IOException("Vorhandene Unity-GUID verweist auf eine andere Cloud-Quelle: " + indexedPath);

            bool ContainsFile(CloudImportFile file) => files.OfType<JObject>().Any(row =>
                CloudString(row, "path") == file.Path && CloudString(row, "sha256") == file.Sha && CloudInteger(row, "bytes") == file.Bytes);

            string physicalPath = AbsoluteCloudProjectPath(assetsPath, indexedPath);
            VerifyCloudFile(assetsPath, physicalPath, source);
            VerifyCloudMeta(assetsPath, physicalPath + ".meta", meta, RecordedCloudMetaHash(receipt, ownerSha, meta, indexedPath));
        }

        private static Dictionary<string, string> FindCloudReuse(CloudImportPlan plan, string assetsPath, string assetFolder)
        {
            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            var reuse = new Dictionary<string, string>(StringComparer.Ordinal);
            var files = plan.Files.ToDictionary(file => file.Path, StringComparer.Ordinal);
            foreach (var meta in plan.Files.Where(file => file.Guid != null))
            {
                string path = meta.Path.Substring(0, meta.Path.Length - 5);
                string projectPath = assetFolder + "/source/" + path;
                string indexedPath = AssetDatabase.GUIDToAssetPath(meta.Guid);
                if (!string.IsNullOrEmpty(indexedPath) && indexedPath != projectPath)
                {
                    VerifySharedCloudAsset(plan, assetsPath, files[path], meta, indexedPath);
                    projectPath = indexedPath;
                    reuse.Add(path, indexedPath);
                    reuse.Add(meta.Path, indexedPath + ".meta");
                }
                expected.Add(meta.Guid, AbsoluteCloudProjectPath(assetsPath, projectPath + ".meta"));
            }
            if (expected.Count == 0) return reuse;
            if (reuse.Count != 0 && plan.Files.Any(file => file.Guid == null && RelativeCloudFormats.Contains(Path.GetExtension(file.Path))))
                throw new IOException("Relative Quelldateien benötigen eine gemeinsame Ordnerstruktur. Die vorhandene GUID liegt in einem anderen Import.");

            // Include present but not yet imported .meta files before Unity may rewrite a duplicate GUID.
            foreach (var meta in CloudProjectMetaFiles(assetsPath))
            {
                string guid = ReadCloudMetaGuid(meta);
                if (guid != null && expected.TryGetValue(guid, out string path) && !SameCloudPath(meta, path))
                    throw new IOException("Vorhandene Unity-Metadatei belegt dieselbe GUID: " + meta);
            }
            return reuse;
        }

        private static string CloudProjectedPath(string assetFolder, Dictionary<string, string> reuse, string relative) =>
            reuse.TryGetValue(relative, out string indexedPath) ? indexedPath : assetFolder + "/source/" + relative;

        private static void VerifyCloudImportTree(string assetsPath, CloudImportPlan plan, string folder, string assetFolder,
            Dictionary<string, string> reuse, JObject receipt, bool exactSource)
        {
            ReadCloudBytes(assetsPath, Path.Combine(folder, "manifest.json"), CloudManifestLimit, plan.ManifestSha);
            foreach (var file in plan.Files)
            {
                string path = CloudFilePath(folder, file.Path);
                if (reuse.ContainsKey(file.Path))
                {
                    if (CloudAttributes(path).HasValue)
                        throw new IOException("Gemeinsam verwendete Cloud-Datei ist im Ziel doppelt vorhanden: " + file.Path);
                    continue;
                }
                if (file.Guid == null || exactSource) VerifyCloudFile(assetsPath, path, file);
                else VerifyCloudMeta(assetsPath, path, file, RecordedCloudMetaHash(receipt, plan.ManifestSha, file,
                    assetFolder + "/source/" + file.Path.Substring(0, file.Path.Length - 5)));
            }
        }

        private static void WriteCloudImportReceipt(string folder, CloudImportPlan plan, JArray metadata)
        {
            string pending = Path.Combine(folder, Guid.NewGuid().ToString("N") + "~");
            var receipt = new JObject
            {
                ["schema"] = UnityImportSchema, ["manifestSha256"] = plan.ManifestSha, ["metadata"] = metadata
            };
            try
            {
                File.WriteAllText(pending, receipt.ToString(Formatting.None));
                File.Move(pending, Path.Combine(folder, UnityImportReceipt));
            }
            finally { File.Delete(pending); }
        }

        internal static CloudImportResult ImportCloudAsset(CloudImportPlan plan, string assetsPath)
        {
            string root = Path.Combine(assetsPath, "PrivateArt", "CloudCatalog");
            string destination = Path.Combine(root, plan.Name);
            string assetFolder = CloudAssetRoot + "/" + plan.Name;
            RejectCloudLinks(destination, assetsPath);
            RejectCloudLinks(destination + ".meta", assetsPath);
            RejectCloudLinks(root + ".meta", assetsPath);
            RejectCloudLinks(Path.GetDirectoryName(root) + ".meta", assetsPath);
            bool existed = Directory.Exists(destination);
            if (!existed && (CloudAttributes(destination).HasValue || CloudAttributes(destination + ".meta").HasValue))
                throw new IOException("Der private Cloud-Zielpfad oder seine Metadatei ist bereits belegt.");

            AssetDatabase.DisallowAutoRefresh();
            string pending = null;
            bool moved = false;
            try
            {
                var reuse = FindCloudReuse(plan, assetsPath, assetFolder);
                var receipt = existed ? ReadCloudImportReceipt(assetsPath, destination) : null;
                if (existed)
                {
                    VerifyCloudImportTree(assetsPath, plan, destination, assetFolder, reuse, receipt, false);
                }
                else
                {
                    // This directory is invisible to Unity until all files and the manifest have been verified.
                    pending = Path.Combine(root, Guid.NewGuid().ToString("N") + "~");
                    Directory.CreateDirectory(pending);
                    string manifest = Path.Combine(plan.Bundle, "manifest.json");
                    RejectCloudLinks(manifest, plan.DirectorRoot);
                    File.Copy(manifest, Path.Combine(pending, "manifest.json"));
                    foreach (var file in plan.Files)
                    {
                        if (reuse.ContainsKey(file.Path)) continue;
                        string target = CloudFilePath(pending, file.Path);
                        string source = CloudFilePath(plan.Bundle, file.Path);
                        RejectCloudLinks(source, plan.DirectorRoot);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(source, target);
                    }
                    VerifyCloudImportTree(assetsPath, plan, pending, assetFolder, reuse, null, true);
                    if (CloudAttributes(destination + ".meta").HasValue) throw new IOException("Eine Unity-Metadatei belegt inzwischen das Cloud-Importziel.");
                    Directory.Move(pending, destination);
                    moved = true;
                }

                AssetDatabase.ImportAsset(assetFolder, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ImportRecursive);
                ReadCloudBytes(assetsPath, Path.Combine(destination, "manifest.json"), CloudManifestLimit, plan.ManifestSha);
                foreach (var file in plan.Files.Where(file => file.Guid == null))
                    VerifyCloudFile(assetsPath, AbsoluteCloudProjectPath(assetsPath, CloudProjectedPath(assetFolder, reuse, file.Path)), file);
                var metadata = new JArray();
                foreach (var meta in plan.Files.Where(file => file.Guid != null))
                {
                    string path = CloudProjectedPath(assetFolder, reuse, meta.Path.Substring(0, meta.Path.Length - 5));
                    if (AssetDatabase.AssetPathToGUID(path) != meta.Guid || AssetDatabase.GUIDToAssetPath(meta.Guid) != path)
                        throw new IOException("Unity registrierte die Cloud-GUID nicht am erwarteten Pfad: " + path);
                    // Track the actual Unity metadata independently from the already verified source bytes.
                    string nativeSha = VerifyCloudMeta(assetsPath, AbsoluteCloudProjectPath(assetsPath, path + ".meta"), meta,
                        receipt == null ? null : RecordedCloudMetaHash(receipt, plan.ManifestSha, meta, path));
                    metadata.Add(new JObject
                    {
                        ["path"] = meta.Path, ["guid"] = meta.Guid, ["assetPath"] = path,
                        ["sourceSha256"] = meta.Sha, ["unitySha256"] = nativeSha
                    });
                }
                string[] paths = plan.Files.Where(file => file.Selected && file.Guid == null)
                    .Select(file => CloudProjectedPath(assetFolder, reuse, file.Path)).ToArray();
                foreach (string path in paths)
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if ((ext == ".fbx" || ext == ".obj" || ext == ".prefab") && AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                        throw new IOException("Unity konnte das ausgewählte Modell nicht laden: " + path);
                }
                if (receipt == null) WriteCloudImportReceipt(destination, plan, metadata);
                return new CloudImportResult { Folder = assetFolder, SelectedPaths = paths, ReusedFiles = reuse.Count };
            }
            catch (Exception error)
            {
                if (moved)
                {
                    try
                    {
                        if (!AssetDatabase.DeleteAsset(assetFolder))
                        {
                            Directory.Delete(destination, true);
                            File.Delete(destination + ".meta");
                        }
                    }
                    catch (Exception cleanup)
                    {
                        throw new IOException(error.Message + " Rücknahme des neu angelegten Importordners fehlgeschlagen: " + cleanup.Message, error);
                    }
                }
                throw;
            }
            finally
            {
                try { if (pending != null && Directory.Exists(pending)) Directory.Delete(pending, true); }
                finally { AssetDatabase.AllowAutoRefresh(); }
            }
        }
    }
}
