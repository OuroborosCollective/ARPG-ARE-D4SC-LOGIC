#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.EditorTools
{
    /// <summary>
    /// Keeps the three package-owned URP build projections temporary. The external Director still
    /// rejects every tracked source change. This journal records editor work, never device success.
    /// </summary>
    public static class UrpBuildProjectionGuard
    {
        private const string Rendering = "Assets/Settings/Rendering/";
        private const string JournalRoot = "Library/UrpBuildProjection";
        private const string Pending = JournalRoot + "/pending.json";
        private const int MaximumAssetBytes = 1024 * 1024;
        private const string Preamble = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n";
        // URP/Core 17.7's build owner normalizes the enabled default SSAO
        // component's override flags. Preserve every authored value.
        private const string SsaoType = "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusionVolumeOverride";
        private const string SsaoIdentifier = "  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Runtime::" + SsaoType + "\n";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly string[] Paths = {
            Rendering + "AreUrpDefaultVolumeProfile.asset",
            Rendering + "AreUrpGlobalSettings.asset",
            Rendering + "AreUrpPipeline.asset"
        };
        // Exact fields assigned by the pinned URP UpdateShaderKeywordPrefiltering owner.
        // Changes to the Light2D combination array are outside this project's observed projection.
        private static readonly HashSet<string> Prefilters = new HashSet<string>(new[] {
            "m_PrefilteringModeMainLightShadows", "m_PrefilteringModeAdditionalLight", "m_PrefilteringModeAdditionalLightShadows",
            "m_PrefilterXRKeywords", "m_PrefilteringModeForwardPlus", "m_PrefilteringModeDeferredRendering",
            "m_PrefilteringModeScreenSpaceOcclusion", "m_PrefilteringModeScreenSpaceReflection", "m_PrefilterWriteSmoothness",
            "m_PrefilterDebugKeywords", "m_PrefilterWriteRenderingLayers", "m_PrefilterHDROutput", "m_PrefilterAlphaOutput",
            "m_PrefilterSSAODepthNormals", "m_PrefilterSSAOSourceDepthLow", "m_PrefilterSSAOSourceDepthMedium", "m_PrefilterSSAOSourceDepthHigh",
            "m_PrefilterSSAOInterleaved", "m_PrefilterSSAOBlueNoise", "m_PrefilterSSAOSampleCountLow",
            "m_PrefilterSSAOSampleCountMedium", "m_PrefilterSSAOSampleCountHigh", "m_PrefilterDBufferMRT1",
            "m_PrefilterDBufferMRT2", "m_PrefilterDBufferMRT3", "m_PrefilterSoftShadowsQualityLow",
            "m_PrefilterSoftShadowsQualityMedium", "m_PrefilterSoftShadowsQualityHigh", "m_PrefilterSoftShadows",
            "m_PrefilterScreenCoord", "m_PrefilterScreenSpaceIrradiance", "m_PrefilterNativeRenderPass",
            "m_PrefilterUseLegacyLightmaps", "m_PrefilterBicubicLightmapSampling", "m_PrefilterReflectionProbeRotation",
            "m_PrefilterReflectionProbeBlending", "m_PrefilterReflectionProbeBoxProjection", "m_PrefilterReflectionProbeAtlas",
            "m_PrefilterPointSamplingUpsampling", "m_Light2DPrefilteringMode",
            "m_PrefilterSSAOKeywords", "m_PrefilterExposure", "m_PrefilterVolumetricFog"
        }, StringComparer.Ordinal);
        private static bool active;
        public static string LastReceiptDirectory { get; private set; }

        [Serializable] private sealed class FileRecord
        {
            public string path, beforeSha256, generatedSha256, restoredSha256;
            public bool generatedArchived, projectionAllowed, restored;
        }
        [Serializable] private sealed class DefaultRecord
        {
            public string componentType, serializedFile, sha256;
        }
        [Serializable] private sealed class Receipt
        {
            public string schema = "ashen.urp-build-projection.v1";
            public string scope = "EDITOR_SOURCE_TRANSACTION";
            public string evidenceKind, unityVersion, packageLockSha256, status = "pending", operationError = "";
            public bool restorationComplete, archivesComplete;
            public List<FileRecord> files = new List<FileRecord>();
            public List<DefaultRecord> packageDefaults = new List<DefaultRecord>();
            // Separate from the missing-component count: this is an installed
            // constructor control for an existing authored default component.
            public DefaultRecord authoredSsaoDefault;
            public List<string> errors = new List<string>();
        }
        private sealed class Snapshot
        {
            public byte[] before;
            public FileRecord record;
        }

        public static void Run(Action operation, bool syntheticFixture = false)
        {
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (active || File.Exists(Pending))
                throw new InvalidOperationException("An unfinished URP projection journal requires explicit recovery: " + Pending);
            active = true;
            try
            {
                var transaction = new Transaction(syntheticFixture);
                Exception operationError = null;
                try { operation(); }
                catch (Exception error) { operationError = error; }
                finally { transaction.Finish(operationError); }
                if (operationError != null) ExceptionDispatchInfo.Capture(operationError).Throw();
            }
            finally { active = false; }
        }

        private sealed class Transaction
        {
            private readonly string directory;
            private readonly Receipt receipt;
            private readonly List<Snapshot> snapshots = new List<Snapshot>();
            private readonly HashSet<string> defaultBodies = new HashSet<string>(StringComparer.Ordinal);
            private string authoredSsaoDefaultBody;

            public Transaction(bool synthetic)
            {
                // Capture and refuse unsaved authored changes before any build operation.
                foreach (string path in Paths)
                {
                    byte[] bytes = ReadBounded(path);
                    var objects = AssetDatabase.LoadAllAssetsAtPath(path);
                    if (objects.Length == 0 || objects.Any(o => EditorUtility.IsDirty(o)))
                        throw new InvalidOperationException("Missing or unsaved URP source asset: " + path);
                    snapshots.Add(new Snapshot { before = bytes, record = new FileRecord { path = path, beforeSha256 = Hash(bytes) } });
                }
                directory = JournalRoot + "/" + Guid.NewGuid().ToString("N");
                LastReceiptDirectory = directory;
                receipt = new Receipt {
                    evidenceKind = synthetic ? "SYNTHETIC_FIXTURE" : "CANONICAL_BUILD_PLAYER",
                    unityVersion = Application.unityVersion, packageLockSha256 = HashFile("Packages/packages-lock.json")
                };
                Directory.CreateDirectory(directory + "/before");
                Directory.CreateDirectory(directory + "/generated");
                Directory.CreateDirectory(directory + "/defaults");
                foreach (var snapshot in snapshots)
                {
                    WriteAtomic(directory + "/before/" + Path.GetFileName(snapshot.record.path), snapshot.before);
                    receipt.files.Add(snapshot.record);
                }
                CapturePackageDefaults();
                WriteManifest();
                WriteAtomic(Pending, Utf8.GetBytes(directory + "\n"));
            }

            private void CapturePackageDefaults()
            {
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Paths[0]);
                var missing = typeof(VolumeProfileUtils).GetMethod("GetTypesMissingFromDefaultProfile", BindingFlags.Static | BindingFlags.NonPublic);
                if (profile == null || missing == null || GraphicsSettings.currentRenderPipelineAssetType == null)
                    throw new InvalidOperationException("Pinned URP default-component owner is unavailable.");
                var types = ((IEnumerable<Type>)missing.Invoke(null, new object[] { profile, GraphicsSettings.currentRenderPipelineAssetType }))
                    .OrderBy(t => t.FullName, StringComparer.Ordinal).ToArray();
                var temporary = ScriptableObject.CreateInstance<VolumeProfile>();
                try
                {
                    for (int i = 0; i < types.Length; i++)
                    {
                        // Use the installed package's actual constructor/defaults; no copied rendering values.
                        var component = temporary.Add(types[i], true);
                        string path = directory + "/defaults/" + i.ToString(CultureInfo.InvariantCulture) + ".asset";
                        InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[] { component }, path, true);
                        var documents = Documents(Utf8.GetString(ReadBounded(path)));
                        if (documents.Count != 1 || !defaultBodies.Add(documents.Single().Value))
                            throw new InvalidDataException("Ambiguous serialized package default.");
                        receipt.packageDefaults.Add(new DefaultRecord {
                            componentType = types[i].AssemblyQualifiedName, serializedFile = "defaults/" + i.ToString(CultureInfo.InvariantCulture) + ".asset",
                            sha256 = HashFile(path)
                        });
                    }
                    var authoredSsao = profile.components.SingleOrDefault(c => c != null && c.GetType().FullName == SsaoType);
                    if (authoredSsao != null)
                    {
                        // Compare disabled authored values with the actual installed
                        // constructor. Do not copy values from the source or the build.
                        var component = temporary.Add(authoredSsao.GetType(), true);
                        const string relative = "defaults/authored-ssao.asset";
                        string path = directory + "/" + relative;
                        InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[] { component }, path, true);
                        var documents = Documents(Utf8.GetString(ReadBounded(path)));
                        if (documents.Count != 1) throw new InvalidDataException("Ambiguous authored SSAO default control.");
                        authoredSsaoDefaultBody = documents.Single().Value;
                        receipt.authoredSsaoDefault = new DefaultRecord {
                            componentType = authoredSsao.GetType().AssemblyQualifiedName,
                            serializedFile = relative, sha256 = HashFile(path)
                        };
                    }
                }
                finally
                {
                    foreach (var component in temporary.components) UnityEngine.Object.DestroyImmediate(component);
                    UnityEngine.Object.DestroyImmediate(temporary);
                }
            }

            private void WriteManifest() => WriteAtomic(directory + "/manifest.json", Utf8.GetBytes(JsonUtility.ToJson(receipt, true) + "\n"));

            public void Finish(Exception operationError)
            {
                receipt.operationError = operationError?.GetType().FullName ?? "";
                var failures = new List<Exception>();
                // Each file is archived before validation. A failure never prevents the other two attempts.
                foreach (var snapshot in snapshots)
                {
                    var row = snapshot.record;
                    try
                    {
                        string archive = directory + "/generated/" + Path.GetFileName(row.path);
                        CopyAtomic(row.path, archive);
                        row.generatedSha256 = HashFile(archive); row.generatedArchived = true;
                        byte[] generated = ReadBounded(archive);
                        string before = Utf8.GetString(snapshot.before), after = Utf8.GetString(generated);
                        if (row.path == Paths[0]) ValidateVolume(before, after, defaultBodies, authoredSsaoDefaultBody, operationError == null);
                        else if (!generated.SequenceEqual(snapshot.before))
                        {
                            if (row.path == Paths[1]) ValidateRuntimeList(before, after);
                            else if (NormalizePrefilters(before) != NormalizePrefilters(after))
                                throw new InvalidDataException("Unexpected authored pipeline change.");
                        }
                        row.projectionAllowed = true;
                    }
                    catch (Exception error) { failures.Add(error); receipt.errors.Add(row.path + ": " + error.GetType().Name + ": " + error.Message); }
                }
                foreach (var snapshot in snapshots)
                {
                    var row = snapshot.record;
                    try
                    {
                        if (row.generatedArchived && (!File.Exists(row.path) || HashFile(row.path) != row.generatedSha256))
                        {
                            if (File.Exists(row.path)) CopyAtomic(row.path, directory + "/late-" + Path.GetFileName(row.path));
                            throw new InvalidDataException("Source changed again after generated-state capture.");
                        }
                    }
                    catch (Exception error) { failures.Add(error); receipt.errors.Add(row.path + ": " + error.Message); }
                    try
                    {
                        // The immutable before copy remains in the journal even if this write/import fails.
                        WriteAtomic(row.path, snapshot.before);
                        AssetDatabase.ImportAsset(row.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                        // Flush only these reloaded objects; never save unrelated authored assets.
                        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(row.path)) AssetDatabase.SaveAssetIfDirty(asset);
                        row.restoredSha256 = HashFile(row.path);
                        row.restored = row.restoredSha256 == row.beforeSha256;
                        if (!row.restored)
                        {
                            CopyAtomic(row.path, directory + "/restore-drift-" + Path.GetFileName(row.path));
                            throw new InvalidDataException("Reloaded Unity objects changed restored source.");
                        }
                    }
                    catch (Exception error) { failures.Add(error); receipt.errors.Add(row.path + ": restore: " + error.Message); }
                }
                // A later import can touch an earlier asset; verify the complete final source set again.
                foreach (var row in receipt.files)
                {
                    try
                    {
                        row.restoredSha256 = HashFile(row.path);
                        row.restored = row.restoredSha256 == row.beforeSha256;
                        if (!row.restored)
                        {
                            CopyAtomic(row.path, directory + "/final-drift-" + Path.GetFileName(row.path));
                            throw new InvalidDataException("Final source set differs after all targeted imports.");
                        }
                    }
                    catch (Exception error) { row.restored = false; failures.Add(error); receipt.errors.Add(row.path + ": final source: " + error.Message); }
                }
                receipt.restorationComplete = receipt.files.All(f => f.restored);
                // Disk evidence may have been corrupted during the operation even though memory can restore source.
                receipt.archivesComplete = true;
                foreach (var row in receipt.files)
                {
                    try
                    {
                        if (HashFile(directory + "/before/" + Path.GetFileName(row.path)) != row.beforeSha256 ||
                            !row.generatedArchived || HashFile(directory + "/generated/" + Path.GetFileName(row.path)) != row.generatedSha256)
                            throw new InvalidDataException("Before/generated archive hash mismatch.");
                    }
                    catch (Exception error) { receipt.archivesComplete = false; failures.Add(error); receipt.errors.Add(row.path + ": archive: " + error.Message); }
                }
                foreach (var item in receipt.packageDefaults.Concat(receipt.authoredSsaoDefault == null
                    ? Enumerable.Empty<DefaultRecord>() : new[] { receipt.authoredSsaoDefault }))
                {
                    try
                    {
                        if (HashFile(directory + "/" + item.serializedFile) != item.sha256)
                            throw new InvalidDataException("Package default archive hash mismatch.");
                    }
                    catch (Exception error) { receipt.archivesComplete = false; failures.Add(error); receipt.errors.Add(item.componentType + ": archive: " + error.Message); }
                }
                receipt.status = failures.Count == 0 && operationError == null ? "restored" : "failed";
                bool manifestSaved = false;
                try { WriteManifest(); manifestSaved = true; }
                catch (Exception error) { failures.Add(error); }
                if (manifestSaved && receipt.restorationComplete && receipt.archivesComplete)
                {
                    try { File.Delete(Pending); }
                    catch (Exception error)
                    {
                        failures.Add(error); receipt.status = "failed";
                        receipt.errors.Add("Pending journal cleanup: " + error.Message);
                        try { WriteManifest(); } catch (Exception manifestError) { failures.Add(manifestError); }
                    }
                }
                if (failures.Count != 0)
                {
                    if (operationError != null) failures.Insert(0, operationError);
                    throw new InvalidDataException("URP build projection failed; original evidence: " + directory, new AggregateException(failures));
                }
            }
        }

        private static string NormalizePrefilters(string text)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            return Regex.Replace(text, @"(?m)^  ([A-Za-z0-9_]+): ([0-9]+)\n", match =>
            {
                string key = match.Groups[1].Value;
                if (!Prefilters.Contains(key)) return match.Value;
                int value = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                int maximum = key == "m_PrefilteringModeMainLightShadows" ? 4 : key == "m_PrefilteringModeAdditionalLight" ? 5 :
                    key.StartsWith("m_PrefilteringMode", StringComparison.Ordinal) || key == "m_Light2DPrefilteringMode" ? 2 : 1;
                if (!seen.Add(key) || value > maximum) throw new InvalidDataException("Invalid package prefilter scalar: " + key);
                return "  " + key + ": <build-projection>\n";
            });
        }
        private static Match One(string text, string pattern)
        {
            var matches = Regex.Matches(text, pattern, RegexOptions.Multiline);
            if (matches.Count != 1) throw new InvalidDataException("Missing or duplicate projection block.");
            return matches[0];
        }
        private static string Without(string text, Match block) => text.Substring(0, block.Index) + "<build-projection>\n" + text.Substring(block.Index + block.Length);
        private static string[] References(string block, string pattern) => Regex.Matches(block, pattern).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
        private static void ValidateRuntimeList(string before, string after)
        {
            const string runtime = @"^    m_RuntimeSettings:\n      m_List:(?: \[\]\n|\n(?:      - rid: -?[0-9]+\n)+)";
            const string editor = @"^    m_SettingsList:\n      m_List:(?: \[\]\n|\n(?:      - rid: -?[0-9]+\n)+)";
            var a = One(before, runtime); var b = One(after, runtime);
            var allowed = new HashSet<string>(References(One(before, editor).Value, @"rid: (-?[0-9]+)"), StringComparer.Ordinal);
            string[] actual = References(b.Value, @"rid: (-?[0-9]+)");
            if (Without(before, a) != Without(after, b) || actual.Length != actual.Distinct(StringComparer.Ordinal).Count() || actual.Any(id => !allowed.Contains(id)))
                throw new InvalidDataException("Unexpected runtime settings projection.");
        }
        private static Dictionary<string, string> Documents(string text)
        {
            var matches = Regex.Matches(text, @"(?m)^--- !u!114 &(-?[0-9]+)\n");
            if (matches.Count == 0 || text.Substring(0, matches[0].Index) != Preamble)
                throw new InvalidDataException("Unsupported Unity object serialization.");
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < matches.Count; i++)
            {
                var match = matches[i]; int start = match.Index + match.Length;
                string id = match.Groups[1].Value;
                if (result.ContainsKey(id)) throw new InvalidDataException("Duplicate Unity object identity.");
                result.Add(id, text.Substring(start, (i + 1 == matches.Count ? text.Length : matches[i + 1].Index) - start));
            }
            return result;
        }
        private static Dictionary<string, Match> SsaoParameters(string body)
        {
            // The pinned SSAO component uses scalar VolumeParameters. Reject
            // unknown/nested layouts rather than normalizing arbitrary YAML.
            var matches = Regex.Matches(body, @"(?m)^  ([A-Za-z0-9_]+):\n    m_OverrideState: ([01])\n    m_Value: ([^\r\n]*)\n")
                .Cast<Match>().ToArray();
            if (matches.Length == 0 || matches.Length != Regex.Matches(body, @"(?m)^    m_OverrideState:").Count ||
                matches.Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count() != matches.Length)
                return null;
            return matches.ToDictionary(m => m.Groups[1].Value, m => m, StringComparer.Ordinal);
        }
        private static bool AllowsAuthoredSsaoProjection(string before, string after, string installedDefault)
        {
            // TryEnsureAllOverridesForDefaultProfile in installed Core 17.7
            // sets disabled parameters to constructor values and enables their
            // overrides. Only accept that exact default-component projection.
            if (installedDefault == null || !before.Contains("\n" + SsaoIdentifier) ||
                !installedDefault.Contains("\n" + SsaoIdentifier) ||
                !before.Contains("\n  active: 1\n") || !installedDefault.Contains("\n  active: 1\n")) return false;
            var old = SsaoParameters(before);
            var baseline = SsaoParameters(installedDefault);
            if (old == null || baseline == null ||
                !new HashSet<string>(old.Keys, StringComparer.Ordinal).SetEquals(baseline.Keys) ||
                baseline.Values.Any(m => m.Groups[2].Value != "1")) return false;
            bool changed = false;
            foreach (var item in old)
            {
                if (item.Value.Groups[2].Value != "0") continue;
                changed = true;
                if (item.Value.Groups[3].Value != baseline[item.Key].Groups[3].Value) return false;
            }
            return changed && after == Regex.Replace(before, @"(?m)^    m_OverrideState: 0\n", "    m_OverrideState: 1\n");
        }
        private static void ValidateVolume(string before, string after, HashSet<string> expected,
            string authoredSsaoDefault, bool requireComplete)
        {
            var old = Documents(before); var current = Documents(after);
            const string main = "11400000";
            const string components = @"^  components:(?: \[\]\n|\n(?:  - \{fileID: -?[0-9]+\}\n)+)";
            if (!old.ContainsKey(main) || !current.ContainsKey(main)) throw new InvalidDataException("Missing volume profile root.");
            var a = One(old[main], components); var b = One(current[main], components);
            string[] oldIds = References(a.Value, @"fileID: (-?[0-9]+)"), newIds = References(b.Value, @"fileID: (-?[0-9]+)");
            if (Without(old[main], a) != Without(current[main], b) || !oldIds.SequenceEqual(newIds.Take(oldIds.Length)) ||
                newIds.Length != newIds.Distinct(StringComparer.Ordinal).Count() ||
                !new HashSet<string>(newIds, StringComparer.Ordinal).SetEquals(current.Keys.Where(id => id != main)))
                throw new InvalidDataException("Unexpected volume profile structure.");
            foreach (var item in old.Where(p => p.Key != main))
                if (!current.TryGetValue(item.Key, out string body) ||
                    (body != item.Value && !AllowsAuthoredSsaoProjection(item.Value, body, authoredSsaoDefault)))
                    throw new InvalidDataException("An authored volume component changed.");
            var consumed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in current.Where(p => !old.ContainsKey(p.Key)))
                if (!expected.Contains(item.Value) || !consumed.Add(item.Value))
                    throw new InvalidDataException("Added volume component differs from the installed package default.");
            if (requireComplete && consumed.Count != expected.Count)
                throw new InvalidDataException("Successful operation omitted required package-default components.");
        }

        private static byte[] ReadBounded(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > MaximumAssetBytes) throw new InvalidDataException("URP source exceeds the validation bound.");
                using (var buffer = new MemoryStream())
                {
                    var block = new byte[8192]; int read;
                    while ((read = stream.Read(block, 0, block.Length)) != 0)
                    {
                        if (buffer.Length + read > MaximumAssetBytes) throw new InvalidDataException("URP source grew beyond the validation bound.");
                        buffer.Write(block, 0, read);
                    }
                    return buffer.ToArray();
                }
            }
        }
        private static string Hex(byte[] value) => string.Concat(value.Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        private static string Hash(byte[] value) { using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(value)); }
        private static string HashFile(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream)); }
        private static void CommitFile(string temporary, string destination)
        {
            if (File.Exists(destination)) File.Replace(temporary, destination, null);
            else File.Move(temporary, destination);
        }
        private static void WriteAtomic(string path, byte[] bytes)
        {
            // Restore staging stays outside Assets so the importer never sees a temporary source asset.
            string temporary = path.StartsWith("Assets/", StringComparison.Ordinal)
                ? JournalRoot + "/restore-" + Guid.NewGuid().ToString("N") + ".new" : path + ".new";
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
            CommitFile(temporary, path);
            if (HashFile(path) != Hash(bytes)) throw new IOException("Atomic source/journal write did not verify.");
        }
        private static void CopyAtomic(string source, string destination)
        {
            string temporary = destination + ".new";
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) { input.CopyTo(output); output.Flush(true); }
            CommitFile(temporary, destination);
        }
    }
}
#endif
