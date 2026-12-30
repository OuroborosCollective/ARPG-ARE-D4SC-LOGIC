using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The signed Google Play bundle (owner decision 2026-11-22): version codes always rise, and the upload key can only
    /// come from a signing file outside the project, so it can never be committed to the public repository.
    /// </summary>
    public sealed class AndroidPlayBundleTests
    {
        static Type Tools()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType("AreArpg.EditorTools.ArpgBuildTools");
                if (type != null) return type;
            }
            Assert.Fail("ArpgBuildTools is missing");
            return null;
        }

        static int VersionCode(DateTime utc) { return (int)Tools().GetMethod("PlayVersionCode").Invoke(null, new object[] { utc }); }

        static string Refusal()
        {
            try { Tools().GetMethod("ReadSigning", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null); return null; }
            catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { return e.InnerException.Message; }
        }

        /// <summary>#337: the bundle carries its own source and version code, so a device error report names its build.</summary>
        [Test]
        public void TheBundleIsStampedWithItsSourceAndVersionCode()
        {
            MethodInfo text = Tools().GetMethod("BuildStampText", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(text, "ArpgBuildTools.BuildStampText is missing");
            Assert.AreEqual("e24f646f / 29906533", text.Invoke(null, new object[] { "e24f646f00112233445566778899aabbccddeeff", 29906533 }));
            Assert.AreEqual("unbekannt / 7", text.Invoke(null, new object[] { "", 7 }), "A local build without a source still says so");
            Assert.AreEqual("unbekannt / 7", text.Invoke(null, new object[] { "not-a-sha;rm", 7 }), "Only a hex commit is written");
            var path = (string)Tools().GetField("BuildStampPath", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Assert.AreEqual("Assets/Resources/" + AreArpg.UnityClient.ArenaRuntime.BuildStampResource + ".txt", path,
                "The game reads the stamp where the build writes it");
        }

        private const string QualitySettingsFile = "ProjectSettings/QualitySettings.asset";
        private const BindingFlags QualityFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // Unity's bundled NUnit does not expose NonParallelizable. Both real
        // global quality fixtures are synchronous and share this explicit gate.
        private static readonly object QualityFixtureGate = new object();

        private static UnityEngine.Object NativeQualitySettings()
        {
            var getter = typeof(UnityEngine.QualitySettings).GetMethod("GetQualitySettings", QualityFlags, null, Type.EmptyTypes, null);
            Assert.IsNotNull(getter, "The pinned Editor exposes its actual QualitySettings singleton");
            var settings = getter.Invoke(null, null) as UnityEngine.Object;
            Assert.IsNotNull(settings);
            return settings;
        }

        private sealed class QualityFixtureState
        {
            public int editorLevel, serializedLevel;
            public System.Collections.Generic.KeyValuePair<string, int>[] defaults;
            public byte[] source;
        }

        private static QualityFixtureState ReadQualityFixture()
        {
            var settings = NativeQualitySettings();
            using var serialized = new UnityEditor.SerializedObject(settings);
            serialized.Update();
            var map = serialized.FindProperty("m_PerPlatformDefaultQuality");
            var level = serialized.FindProperty("m_CurrentQuality");
            Assert.IsNotNull(map);
            Assert.IsTrue(map.isArray);
            Assert.IsNotNull(level);
            var pairs = new System.Collections.Generic.KeyValuePair<string, int>[map.arraySize];
            for (int i = 0; i < pairs.Length; i++)
            {
                var pair = map.GetArrayElementAtIndex(i);
                pairs[i] = new System.Collections.Generic.KeyValuePair<string, int>(
                    pair.FindPropertyRelative("first").stringValue, pair.FindPropertyRelative("second").intValue);
            }
            return new QualityFixtureState {
                editorLevel = UnityEngine.QualitySettings.GetQualityLevel(), serializedLevel = level.intValue,
                defaults = pairs, source = File.ReadAllBytes(QualitySettingsFile)
            };
        }

        private static int hostedCaseOrdinal;

        [OneTimeSetUp]
        public void CaptureHostedColdImportBeforeAndroidCases()
        {
            hostedCaseOrdinal = 0;
            BuildEditModeColdImportDiagnostics.Snapshot("android-fixture");
            BuildEditModeColdImportDiagnostics.ReportQuality("android-fixture");
        }

        [SetUp]
        public void ReportHostedQualityBeforeCase()
        {
            System.Threading.Interlocked.Increment(ref hostedCaseOrdinal);
            BuildEditModeColdImportDiagnostics.ReportQuality("android-case-before");
        }

        [TearDown]
        public void ReportHostedQualityAfterCase() => BuildEditModeColdImportDiagnostics.ReportQuality("android-case-after");

        private static void WriteQualityFixture(int editorLevel, int serializedLevel,
            System.Collections.Generic.KeyValuePair<string, int>[] values, bool persist = true)
        {
            BuildEditModeColdImportDiagnostics.ReportQuality("quality-write-before");
            WriteQualityExperimentNative(editorLevel, serializedLevel, values);
            if (persist) InvokeQualityPersistence(null);
            BuildEditModeColdImportDiagnostics.ReportQuality("quality-write-after");
        }

        // Invoke the exact production scoped helper, not a duplicate callback.
        internal static HostedQualityPersistenceScope.Observation InvokeQualityPersistence(string expectedExcludedPath)
        {
            var method = Tools().GetMethod("SaveQualitySettingsOnly", QualityFlags);
            Assert.IsNotNull(method);
            object observation;
            try { observation = method.Invoke(null, new object[] { expectedExcludedPath }); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
            Assert.IsNotNull(observation);
            T Read<T>(string field)
            {
                var value = observation.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public);
                Assert.IsNotNull(value);
                return (T)value.GetValue(observation);
            }
            return new HostedQualityPersistenceScope.Observation {
                Calls = Read<int>("Calls"), QualityReturned = Read<int>("QualityReturned"),
                QualitySeen = Read<bool>("QualitySeen"), SentinelSeen = Read<bool>("SentinelSeen"),
                Invalid = Read<bool>("Invalid")
            };
        }

        private static bool IsQualityPersistenceFailure(Exception error)
        {
            if (error == null) return false;
            if (error.GetType().FullName == "AreArpg.EditorTools.ArpgBuildTools+QualityPersistenceFailure") return true;
            if (error is AggregateException aggregate && aggregate.InnerExceptions.Any(IsQualityPersistenceFailure)) return true;
            return IsQualityPersistenceFailure(error.InnerException);
        }

        private static void AssertQualityFixtureRestored(QualityFixtureState expected)
        {
            var actual = ReadQualityFixture();
            Assert.AreEqual(expected.editorLevel, actual.editorLevel, "Actual current Editor quality was restored");
            Assert.AreEqual(expected.serializedLevel, actual.serializedLevel, "Serialized current quality was restored");
            CollectionAssert.AreEqual(expected.defaults, actual.defaults, "Every key, value, absent key and order was restored");
            CollectionAssert.AreEqual(expected.source, actual.source, "QualitySettings.asset is byte-identical");
            Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()), "No unsaved quality mutation remains");
        }


        // This experiment is separate from the four production transaction cases.
        // It must run first, and only in the disposable hosted test checkout.
        [Test, Order(-100)]
        public void HostedQualitySettingsScopedPersistencePreservesUnrelatedDirtyAsset()
        {
            if (!HostedQualityPersistenceScope.IsHosted)
                Assert.Ignore("The scoped quality persistence experiment is restricted to the disposable hosted gate.");
            lock (QualityFixtureGate)
            {
                Assert.AreEqual(1, System.Threading.Volatile.Read(ref hostedCaseOrdinal),
                    "The hosted experiment must execute before any other Android fixture case");
                Assert.IsFalse(File.Exists("Library/AndroidMediumBuildQuality/pending.txt"));
                Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()),
                    "Refuse a pre-existing native quality mutation");
                var original = ReadQualityFixture();
                var switch2 = Array.FindAll(original.defaults, p => p.Key == "Nintendo Switch 2");
                Assert.AreEqual(1, switch2.Length);
                Assert.AreEqual(5, switch2[0].Value);
                var trackedBefore = ReadHostedTrackedSourceHashes();

                string sentinelPath = "Assets/__AreQualityPersistenceExperiment_" + Guid.NewGuid().ToString("N") + ".anim";
                Assert.IsFalse(File.Exists(sentinelPath) || File.Exists(sentinelPath + ".meta"));
                var sentinel = new UnityEngine.AnimationClip { name = "Quality persistence sentinel", frameRate = 24 };
                bool created = false, touched = false, safeRestore = false;
                byte[] sentinelBefore = null, sentinelMetaBefore = null;
                int sentinelDirtyCount = 0;
                Exception operationFailure = null;
                try
                {
                    UnityEditor.AssetDatabase.CreateAsset(sentinel, sentinelPath);
                    created = true;
                    UnityEditor.AssetDatabase.SaveAssetIfDirty(sentinel);
                    Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(sentinel));
                    sentinelBefore = File.ReadAllBytes(sentinelPath);
                    sentinelMetaBefore = File.ReadAllBytes(sentinelPath + ".meta");
                    sentinel.frameRate = 30;
                    UnityEditor.EditorUtility.SetDirty(sentinel);
                    sentinelDirtyCount = UnityEditor.EditorUtility.GetDirtyCount(sentinel);
                    AssertSentinelUntouched(sentinel, sentinelPath, sentinelBefore, sentinelMetaBefore, sentinelDirtyCount);
                    AssertTrackedSources(trackedBefore, false);

                    touched = true;
                    WriteQualityExperimentNative(5, 5, switch2);
                    var projected = ReadQualityFixture();
                    Assert.AreEqual(5, projected.editorLevel);
                    Assert.AreEqual(5, projected.serializedLevel);
                    CollectionAssert.AreEquivalent(switch2, projected.defaults);
                    Assert.IsTrue(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()));
                    AssertSigningPasswordRefusal(sentinel, sentinelPath, sentinelBefore, sentinelMetaBefore,
                        sentinelDirtyCount, original, trackedBefore);
                    var write = HostedQualityPersistenceScope.SaveOnlyQuality(sentinelPath);
                    AssertScopedObservation("write", write);
                    AssertSentinelUntouched(sentinel, sentinelPath, sentinelBefore, sentinelMetaBefore, sentinelDirtyCount);
                    AssertTrackedSources(trackedBefore, true);
                    // Only a measured scoped callback AND isolation permit a second
                    // save. Do not retry the API after an unsafe or unobserved save.
                    safeRestore = true;
                    var persisted = ReadQualityFixture();
                    Assert.AreEqual(5, persisted.editorLevel);
                    Assert.AreEqual(5, persisted.serializedLevel);
                    CollectionAssert.AreEquivalent(switch2, persisted.defaults);
                    Assert.IsFalse(original.source.SequenceEqual(persisted.source),
                        "The native project setting must really have been persisted");
                    AssertPersistedQualityMap(persisted.source, switch2);
                    Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()),
                        "Native project setting remains dirty after scoped save");
                }
                catch (Exception error) { operationFailure = error; throw; }
                finally
                {
                    var cleanupFailures = new List<Exception>();
                    try
                    {
                        if (touched)
                        {
                            WriteQualityExperimentNative(original.editorLevel, original.serializedLevel, original.defaults);
                            if (safeRestore)
                            {
                                var restore = HostedQualityPersistenceScope.SaveOnlyQuality(sentinelPath);
                                AssertScopedObservation("restore", restore);
                                AssertSentinelUntouched(sentinel, sentinelPath, sentinelBefore, sentinelMetaBefore, sentinelDirtyCount);
                            }
                            // On an unsafe/negative first save, do not call it again:
                            // require exact restoration anyway and retain a dirty or
                            // changed-source failure for explicit investigation.
                            AssertQualityFixtureRestored(original);
                        }
                    }
                    catch (Exception error) { cleanupFailures.Add(error); }
                    try
                    {
                        // Only the randomly named, test-owned object may be deleted.
                        if (created)
                        {
                            Assert.AreEqual(sentinelPath, UnityEditor.AssetDatabase.GetAssetPath(sentinel));
                            UnityEngine.Debug.Log("ARE_QUALITY_PERSISTENCE_EXPERIMENT sentinelBeforeDeleteDirty=" +
                                UnityEditor.EditorUtility.IsDirty(sentinel));
                            Assert.IsTrue(UnityEditor.AssetDatabase.DeleteAsset(sentinelPath));
                            Assert.IsFalse(File.Exists(sentinelPath) || File.Exists(sentinelPath + ".meta"));
                        }
                        else if (sentinel != null) UnityEngine.Object.DestroyImmediate(sentinel);
                    }
                    catch (Exception error) { cleanupFailures.Add(error); }
                    try { AssertTrackedSources(trackedBefore, false); }
                    catch (Exception error) { cleanupFailures.Add(error); }
                    if (cleanupFailures.Count != 0)
                    {
                        if (operationFailure != null) cleanupFailures.Insert(0, operationFailure);
                        throw new AggregateException("Scoped persistence experiment or cleanup failed.", cleanupFailures);
                    }
                }
                UnityEngine.Debug.Log("ARE_QUALITY_PERSISTENCE_EXPERIMENT result=passed qualityCallback=True sentinelExcluded=True originalBytesRestored=True");
            }
        }


        // Actual native PlayerSettings sentinel fields, never any real signing
        // file, environment variable or password readback. The scoped helper
        // must refuse each before it can invoke SaveAssets. Clear both in finally.
        private static void AssertSigningPasswordRefusal(UnityEngine.AnimationClip sentinel, string sentinelPath,
            byte[] sentinelBefore, byte[] sentinelMetaBefore, int sentinelDirtyCount, QualityFixtureState original,
            Dictionary<string, string> trackedBefore)
        {
            Assert.IsTrue(string.IsNullOrEmpty(UnityEditor.PlayerSettings.Android.keystorePass));
            Assert.IsTrue(string.IsNullOrEmpty(UnityEditor.PlayerSettings.Android.keyaliasPass));
            for (int i = 0; i < 2; i++)
            {
                Exception refusal = null;
                try
                {
                    if (i == 0) UnityEditor.PlayerSettings.Android.keystorePass = "test-owned-quality-refusal";
                    else UnityEditor.PlayerSettings.Android.keyaliasPass = "test-owned-quality-refusal";
                    try { HostedQualityPersistenceScope.SaveOnlyQuality(sentinelPath); }
                    catch (Exception error) { refusal = error; }
                }
                finally
                {
                    try { UnityEditor.PlayerSettings.Android.keystorePass = ""; }
                    finally { UnityEditor.PlayerSettings.Android.keyaliasPass = ""; }
                }
                Assert.IsTrue(IsQualityPersistenceFailure(refusal), "The actual scoped save must refuse any signing password");
                Assert.IsNotNull(refusal.InnerException);
                StringAssert.Contains("signing passwords must be empty", refusal.InnerException.Message);
                Assert.IsTrue(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()));
                CollectionAssert.AreEqual(original.source, File.ReadAllBytes(QualitySettingsFile),
                    "Signing-password refusal must not save the projected quality");
                AssertSentinelUntouched(sentinel, sentinelPath, sentinelBefore, sentinelMetaBefore, sentinelDirtyCount);
                AssertTrackedSources(trackedBefore, false);
            }
        }

        private static void WriteQualityExperimentNative(int editorLevel, int serializedLevel, KeyValuePair<string, int>[] values)
        {
            UnityEngine.QualitySettings.SetQualityLevel(editorLevel, true);
            var settings = NativeQualitySettings();
            using var serialized = new UnityEditor.SerializedObject(settings);
            serialized.Update();
            var map = serialized.FindProperty("m_PerPlatformDefaultQuality");
            Assert.IsNotNull(map);
            map.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                var pair = map.GetArrayElementAtIndex(i);
                pair.FindPropertyRelative("first").stringValue = values[i].Key;
                pair.FindPropertyRelative("second").intValue = values[i].Value;
            }
            serialized.FindProperty("m_CurrentQuality").intValue = serializedLevel;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            UnityEditor.EditorUtility.SetDirty(settings);
        }

        private static void AssertPersistedQualityMap(byte[] source, KeyValuePair<string, int>[] requested)
        {
            string text = System.Text.Encoding.UTF8.GetString(source).Replace("\r\n", "\n");
            int start = text.IndexOf("  m_PerPlatformDefaultQuality:", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            var lines = text.Substring(start).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.AreEqual("  m_PerPlatformDefaultQuality:", lines[0]);
            var expected = Array.ConvertAll(requested, p => "    " + p.Key + ": " +
                p.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            CollectionAssert.AreEquivalent(expected, lines.Skip(1), "Persisted project setting has exactly the requested map");
        }

        private static void AssertScopedObservation(string phase, HostedQualityPersistenceScope.Observation observation)
        {
            UnityEngine.Debug.Log("ARE_QUALITY_PERSISTENCE_EXPERIMENT phase=" + phase +
                " calls=" + observation.Calls + " qualitySeen=" + observation.QualitySeen +
                " sentinelSeen=" + observation.SentinelSeen + " qualityReturned=" + observation.QualityReturned +
                " invalid=" + observation.Invalid);
            Assert.Greater(observation.Calls, 0, "Unity must actually invoke the scoped callback");
            Assert.IsTrue(observation.QualitySeen, "Unity must present QualitySettings to the callback");
            Assert.IsTrue(observation.SentinelSeen, "Unity must present the unrelated dirty sentinel for exclusion");
            Assert.AreEqual(1, observation.QualityReturned, "Only the exact quality path may be returned once");
            Assert.IsFalse(observation.Invalid, "Refuse malformed or duplicate callback paths");
        }

        private static void AssertSentinelUntouched(UnityEngine.AnimationClip sentinel, string path, byte[] bytes, byte[] meta, int dirtyCount)
        {
            Assert.AreEqual(path, UnityEditor.AssetDatabase.GetAssetPath(sentinel));
            Assert.AreEqual(30f, sentinel.frameRate);
            Assert.IsTrue(UnityEditor.EditorUtility.IsDirty(sentinel));
            Assert.AreEqual(dirtyCount, UnityEditor.EditorUtility.GetDirtyCount(sentinel));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path), "The unrelated dirty sentinel must not be persisted");
            CollectionAssert.AreEqual(meta, File.ReadAllBytes(path + ".meta"), "The unrelated sentinel metadata must not change");
        }

        private static Dictionary<string, string> ReadHostedTrackedSourceHashes()
        {
            Assert.IsTrue(HostedQualityPersistenceScope.IsHosted);
            const string root = "/github/workspace/";
            // Read only the actual Git tracked file list. No Git restore, clean,
            // checkout or persistent config. Hash files with streaming I/O.
            var start = new System.Diagnostics.ProcessStartInfo("git", "-c safe.directory=/github/workspace ls-files -z")
            {
                WorkingDirectory = root,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using var process = System.Diagnostics.Process.Start(start);
            Assert.IsNotNull(process);
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000))
            {
                process.Kill();
                throw new InvalidOperationException("Timed out reading hosted source identities");
            }
            string listing = stdout.GetAwaiter().GetResult();
            stderr.GetAwaiter().GetResult();
            Assert.AreEqual(0, process.ExitCode, "Git source identity read failed");
            Assert.LessOrEqual(listing.Length, 8 * 1024 * 1024, "Tracked source list exceeds safe bound");
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            long totalBytes = 0;
            foreach (string relative in listing.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string full = Path.GetFullPath(Path.Combine(root, relative));
                Assert.IsTrue(full.StartsWith(root, StringComparison.Ordinal), "Tracked path outside hosted checkout");
                var info = new FileInfo(full);
                Assert.IsTrue(info.Exists && (info.Attributes & FileAttributes.ReparsePoint) == 0,
                    "Refuse missing/symlink tracked file");
                totalBytes += info.Length;
                Assert.LessOrEqual(totalBytes, 8L * 1024 * 1024 * 1024, "Tracked source evidence exceeds safe bound");
                using var input = File.OpenRead(full);
                using var sha = System.Security.Cryptography.SHA256.Create();
                result.Add(relative, BitConverter.ToString(sha.ComputeHash(input)));
            }
            Assert.IsTrue(result.ContainsKey(QualitySettingsFile), "Actual QualitySettings source must be tracked");
            return result;
        }

        private static void AssertTrackedSources(Dictionary<string, string> before, bool allowQuality)
        {
            var after = ReadHostedTrackedSourceHashes();
            Assert.AreEqual(before.Count, after.Count, "Tracked source count must not change");
            foreach (var item in before)
            {
                Assert.IsTrue(after.TryGetValue(item.Key, out string actual), "Tracked source identity missing");
                if (!allowQuality || item.Key != QualitySettingsFile)
                    Assert.AreEqual(item.Value, actual, "Unrelated tracked source bytes changed");
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void SignedBundleQualityProjectionRestoresNativeSettingsOnSuccessAndFailure(bool multiplePlatforms, bool operationThrows)
        {
            lock (QualityFixtureGate)
            {
                // Deliberately non-Medium incoming Editor level and two actual source map shapes.
                // No fake Unity APIs, no signed bundle or private art needed in this Editor test.
                Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()));
                var original = ReadQualityFixture();
                // Unity 6000.7.1f1's hosted native map re-inserts this original
                // platform entry when asked to remove all entries. Preserve only
                // that measured entry explicitly; every other unexpected key fails.
                var switch2 = Array.FindAll(original.defaults, p => p.Key == "Nintendo Switch 2");
                Assert.AreEqual(1, switch2.Length, "The original native platform map has exactly one Nintendo Switch 2 entry");
                Assert.AreEqual(5, switch2[0].Value, "Preserve the measured original platform default");
                var pairs = multiplePlatforms
                    ? new[] {
                        new System.Collections.Generic.KeyValuePair<string, int>("WebGL", 3),
                        new System.Collections.Generic.KeyValuePair<string, int>("Android", 4),
                        new System.Collections.Generic.KeyValuePair<string, int>("Standalone", 5),
                        switch2[0]
                    }
                    : new[] { switch2[0] };
                var run = Tools().GetMethod("RunWithAndroidMediumQuality", QualityFlags);
                Assert.IsNotNull(run);
                Exception operationFailure = null;
                try
                {
                    WriteQualityFixture(5, 5, pairs);
                    var fixture = ReadQualityFixture();
                    Assert.AreEqual(5, fixture.editorLevel);
                    Assert.AreEqual(5, fixture.serializedLevel);
                    // Preserve the actual order returned by Unity, even if its native map
                    // canonicalizes insertion order. Do not compare a fabricated dictionary.
                    CollectionAssert.AreEquivalent(pairs, fixture.defaults);
                    string sourceText = System.Text.Encoding.UTF8.GetString(fixture.source).Replace("\r\n", "\n");
                    int mapStart = sourceText.IndexOf("  m_PerPlatformDefaultQuality:", StringComparison.Ordinal);
                    Assert.GreaterOrEqual(mapStart, 0);
                    string sourceMap = sourceText.Substring(mapStart) + "\n";
                    if (multiplePlatforms)
                    {
                        StringAssert.Contains("\n    Android: 4\n", sourceMap);
                        StringAssert.Contains("\n    Standalone: 5\n", sourceMap);
                        StringAssert.Contains("\n    WebGL: 3\n", sourceMap);
                    }
                    else
                    {
                        Assert.IsFalse(Array.Exists(fixture.defaults, p => p.Key == "Android"),
                            "The missing-Android fixture must not have an Android default");
                        StringAssert.DoesNotContain("\n    Android:", sourceMap);
                    }
                    StringAssert.Contains("\n    Nintendo Switch 2: 5\n", sourceMap);
                    var sourceLines = sourceMap.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    Assert.AreEqual("  m_PerPlatformDefaultQuality:", sourceLines[0]);
                    var actualSourcePairs = new string[sourceLines.Length - 1];
                    Array.Copy(sourceLines, 1, actualSourcePairs, 0, actualSourcePairs.Length);
                    var expectedSourcePairs = Array.ConvertAll(pairs, p => "    " + p.Key + ": " +
                        p.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    CollectionAssert.AreEquivalent(expectedSourcePairs, actualSourcePairs,
                        "The persisted source contains exactly the requested platform map, no extra keys");
                    int calls = 0;
                    var sentinel = new InvalidOperationException("intentional quality transaction fixture failure");
                    Action operation = () =>
                    {
                        calls++;
                        var getter = typeof(UnityEngine.QualitySettings).GetMethod("GetDefaultQualityForPlatform", QualityFlags,
                            null, new[] { typeof(string) }, null);
                        Assert.IsNotNull(getter);
                        Assert.AreEqual(2, UnityEngine.QualitySettings.GetQualityLevel());
                        Assert.AreEqual(2, (int)getter.Invoke(null, new object[] { "Android" }));
                        var during = ReadQualityFixture();
                        var expected = new System.Collections.Generic.Dictionary<string, int>();
                        foreach (var p in fixture.defaults) expected.Add(p.Key, p.Value);
                        expected["Android"] = 2;
                        CollectionAssert.AreEquivalent(expected, during.defaults, "Only the Android default may change during the projection");
                        AssertPersistedQualityMap(during.source, expected.ToArray());
                        Assert.IsFalse(UnityEditor.EditorUtility.IsDirty(NativeQualitySettings()),
                            "The actual projected quality is persistently clean during the operation");
                        if (operationThrows) throw sentinel;
                    };
                    BuildEditModeColdImportDiagnostics.ReportQuality("quality-transaction-before");
                    if (operationThrows)
                    {
                        var error = Assert.Throws<TargetInvocationException>(() => run.Invoke(null, new object[] { operation, false }));
                        Assert.AreSame(sentinel, error.InnerException, "The original operation failure survives restoration");
                    }
                    else Assert.DoesNotThrow(() => run.Invoke(null, new object[] { operation, false }));
                    Assert.AreEqual(1, calls, "The real transaction reached its operation exactly once");
                    BuildEditModeColdImportDiagnostics.ReportQuality("quality-transaction-after");
                    AssertQualityFixtureRestored(fixture);
                }
                catch (Exception error)
                {
                    operationFailure = error;
                    BuildEditModeColdImportDiagnostics.ReportQuality("quality-operation-failed");
                    throw;
                }
                finally
                {
                    // Preserve both failures if restoration masks an operation assertion.
                    // Do not conceal a failed guard or erase its pending recovery journal.
                    try
                    {
                        bool persist = !IsQualityPersistenceFailure(operationFailure) &&
                            !File.Exists("Library/AndroidMediumBuildQuality/pending.txt");
                        WriteQualityFixture(original.editorLevel, original.serializedLevel, original.defaults, persist);
                        AssertQualityFixtureRestored(original);
                    }
                    catch (Exception cleanup)
                    {
                        if (operationFailure != null)
                            throw new AggregateException("Quality fixture operation and cleanup both failed.", operationFailure, cleanup);
                        throw;
                    }
                }
            }
        }

        [Test]
        public void UnfinishedAndroidQualityJournalRefusesAnotherProjectionBeforeTouchingSettings()
        {
            lock (QualityFixtureGate)
            {
                const string pending = "Library/AndroidMediumBuildQuality/pending.txt";
                Assert.IsFalse(File.Exists(pending), "Do not clear evidence left by a previous failed transaction");
                var fixture = ReadQualityFixture();
                var run = Tools().GetMethod("RunWithAndroidMediumQuality", QualityFlags);
                Assert.IsNotNull(run);
                string sentinel = "test-owned pending journal refusal " + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(Path.GetDirectoryName(pending));
                using (var file = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file)) writer.Write(sentinel);
                try
                {
                    int operations = 0;
                    Action operation = () => operations++;
                    var error = Assert.Throws<TargetInvocationException>(() => run.Invoke(null, new object[] { operation, false }));
                    Assert.IsInstanceOf<InvalidOperationException>(error.InnerException);
                    StringAssert.Contains("explicit recovery", error.InnerException.Message);
                    Assert.AreEqual(0, operations);
                    AssertQualityFixtureRestored(fixture);
                }
                finally
                {
                    // Only remove this fixture's own marker, never an actual pending journal.
                    Assert.AreEqual(sentinel, File.ReadAllText(pending));
                    File.Delete(pending);
                }
            }
        }

        [Test]
        public void Issue878AuthoringForestNeverBecomesAPlayableAndroidScene()
        {
            const string forest = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";
            const string layout = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";
            MethodInfo scenes = Tools().GetMethod("EntryBuildScenes", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(scenes);
            bool art = File.Exists(forest);
            bool ready = art == File.Exists(layout);
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            ready &= art;
#else
            // The source-only CI sample has neither asset. Adding the private
            // pair without recompiling must never select additive travel.
            ready &= !art;
#endif
            if (!ready)
            {
                var refusal = Assert.Throws<TargetInvocationException>(() => scenes.Invoke(null, null));
                Assert.IsInstanceOf<InvalidDataException>(refusal.InnerException);
                return;
            }

            CollectionAssert.AreEqual(new[] { "Assets/Scenes/AshenEntry.unity", "Assets/Scenes/Arena.unity" },
                (string[])scenes.Invoke(null, null));
        }

        [Test]
        public void Issue878AndroidBuildRejectsStalePrivateAndMixedOutdoorProfiles()
        {
            var guard = Tools().GetMethod("RequireAndroidWorldProfile", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(guard);
            const string live = "ASHEN_OPEN_WORLD_PALLISADE";
            const string pilot = "ASHEN_OPEN_WORLD_PILOT";
            void Check(string symbols, bool compiled, bool assets, bool bundle, bool allowed)
            {
                var args = new object[] { symbols, compiled, assets, bundle };
                if (allowed) Assert.DoesNotThrow(() => guard.Invoke(null, args));
                else
                {
                    var error = Assert.Throws<TargetInvocationException>(() => guard.Invoke(null, args));
                    Assert.IsInstanceOf<InvalidOperationException>(error.InnerException);
                }
            }

            Check("", false, false, false, true); // checkout without licensed art
            Check("", false, false, true, false);
            Check("", false, true, false, false);
            Check("", true, true, true, false);
            Check(live, false, true, false, false);
            Check(live, true, false, true, false);
            Check(pilot, false, true, false, false);
            Check(live + ";" + pilot, true, true, true, false);
            Check(live + "_DISABLED", true, true, true, false);
            Check(live + ";ASHEN_APPROVED_TEST_RESET_1_0_21", true, true, false, false);
            Check("OTHER; " + live + " ;MORE", true, true, true, true);
            Check(live, true, true, false, true);
        }

        [Test]
        public void GooglePlayBuildRefusesTheHistoricalCheckpointDeletionSymbol()
        {
            var guard = Tools().GetMethod("RequireSavePreservingAndroidSymbols", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(guard);
            foreach (string safe in new[] { "", "ASHEN_OPEN_WORLD_PALLISADE", "ASHEN_APPROVED_TEST_RESET_1_0_21_DISABLED" })
                Assert.DoesNotThrow(() => guard.Invoke(null, new object[] { safe }));
            foreach (string unsafeSymbols in new[] { "ASHEN_APPROVED_TEST_RESET_1_0_21", "OTHER; ASHEN_APPROVED_TEST_RESET_1_0_21 ;ASHEN_OPEN_WORLD_PALLISADE" })
            {
                var error = Assert.Throws<TargetInvocationException>(() => guard.Invoke(null, new object[] { unsafeSymbols }));
                Assert.IsInstanceOf<InvalidOperationException>(error.InnerException);
                StringAssert.Contains("checkpoint deletion", error.InnerException.Message);
            }
        }

        [Test]
        public void EveryLaterBundleCarriesAHigherVersionCode()
        {
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(1, VersionCode(start.AddSeconds(1)));
            Assert.Less(VersionCode(new DateTime(2026, 11, 22, 21, 0, 5, DateTimeKind.Utc)), VersionCode(new DateTime(2026, 11, 22, 21, 0, 45, DateTimeKind.Utc)),
                "two builds started in the same minute still get different, rising codes");
            Assert.Greater(VersionCode(new DateTime(2026, 11, 23, 1, 0, 0, DateTimeKind.Utc)), 469396, "every new code is above the first two minute-based bundles");
            Assert.Less(VersionCode(new DateTime(2080, 1, 1, 0, 0, 0, DateTimeKind.Utc)), 2100000000, "Google Play's largest version code is far away");
        }

        [Test]
        public void TheUploadKeyOnlyComesFromASigningFileOutsideTheProject()
        {
            string variable = (string)Tools().GetField("SigningVariable").GetValue(null);
            string before = Environment.GetEnvironmentVariable(variable);
            string outside = Path.Combine(Path.GetTempPath(), "ashen-signing-test-" + Guid.NewGuid().ToString("N"));
            string inside = Path.GetFullPath(Path.Combine("Temp", "ashen-signing-test-" + Guid.NewGuid().ToString("N") + ".json"));
            Directory.CreateDirectory(outside);
            try
            {
                Environment.SetEnvironmentVariable(variable, null);
                StringAssert.Contains(variable, Refusal(), "without a signing file nothing is signed");

                string key = Path.Combine(outside, "upload.p12");
                File.WriteAllText(key, "not a real key");
                string json = "{\"keystore\":\"" + key.Replace("\\", "\\\\") + "\",\"alias\":\"a\",\"storePassword\":\"s\",\"keyPassword\":\"k\"}";
                Directory.CreateDirectory(Path.GetDirectoryName(inside));
                File.WriteAllText(inside, json);
                Environment.SetEnvironmentVariable(variable, inside);
                StringAssert.Contains("inside the project", Refusal(), "a signing file in the project could be committed");

                string file = Path.Combine(outside, "signing.json");
                File.WriteAllText(file, json);
                Environment.SetEnvironmentVariable(variable, file);
                Assert.IsNull(Refusal(), "a complete signing file outside the project is accepted");

                string keyInside = Path.GetFullPath(Path.Combine("Temp", "ashen-upload-test.p12"));
                File.WriteAllText(keyInside, "not a real key");
                File.WriteAllText(file, json.Replace(key.Replace("\\", "\\\\"), keyInside.Replace("\\", "\\\\")));
                StringAssert.Contains("inside the project", Refusal(), "an upload key in the project could be committed");
                File.Delete(keyInside);

                File.WriteAllText(file, "{\"keystore\":\"" + key.Replace("\\", "\\\\") + "\",\"alias\":\"a\",\"storePassword\":\"\",\"keyPassword\":\"k\"}");
                StringAssert.Contains("incomplete", Refusal());
            }
            finally
            {
                Environment.SetEnvironmentVariable(variable, before);
                if (File.Exists(inside)) File.Delete(inside);
                Directory.Delete(outside, true);
            }
        }

        [Test]
        public void APathIntoTheProjectIsRecognisedWhereTheFileSystemIgnoresCase()
        {
            MethodInfo inside = Tools().GetMethod("InsideFolder", BindingFlags.NonPublic | BindingFlags.Static);
            Func<string, string, bool, bool> check = (path, folder, ignoreCase) => (bool)inside.Invoke(null, new object[] { path, folder, ignoreCase });
            string project = Path.Combine(Path.GetTempPath(), "AreProject");
            string otherCase = Path.Combine(project.ToUpperInvariant(), "signing.json");
            Assert.IsTrue(check(otherCase, project, true), "Windows and macOS: another spelling of the project path is still the project");
            Assert.IsFalse(check(otherCase, project, false), "Linux: another spelling is another folder");
            Assert.IsTrue(check(Path.Combine(project, "Temp", "signing.json"), project, false));
            Assert.IsFalse(check(Path.Combine(project + "Sibling", "signing.json"), project, true), "a sibling folder with the same prefix stays outside");
        }

        [Test]
        public void AfterASignedBuildNoKeyPasswordStaysInTheGeneratedGradleFiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ashen-gradle-test-" + Guid.NewGuid().ToString("N"));
            string launcher = Path.Combine(folder, "launcher");
            Directory.CreateDirectory(launcher);
            try
            {
                // The shape Unity generates: both passwords as plain text in the launcher's build file.
                File.WriteAllText(Path.Combine(launcher, "build.gradle"),
                    "signingConfigs { release { storeFile file('/outside/upload.p12')\n storePassword 'Store-Secret-1'\n keyAlias 'upload'\n keyPassword 'Key-Secret-2' } }");
                File.WriteAllText(Path.Combine(folder, "gradle.properties"), "unity.keyPassword=Key-Secret-2\n");
                MethodInfo clean = Tools().GetMethod("RemoveKeyPasswords", BindingFlags.NonPublic | BindingFlags.Static);
                object[] secrets = { folder, new[] { "Store-Secret-1", "Key-Secret-2" } };
                Assert.AreEqual(2, (int)clean.Invoke(null, secrets), "both Gradle files held a password");
                string gradle = File.ReadAllText(Path.Combine(launcher, "build.gradle"));
                string properties = File.ReadAllText(Path.Combine(folder, "gradle.properties"));
                StringAssert.DoesNotContain("Secret", gradle + properties);
                StringAssert.Contains("storePassword ''", gradle, "the build file keeps its shape");
                StringAssert.Contains("keyAlias 'upload'", gradle, "only the passwords are removed");
                Assert.AreEqual(0, (int)clean.Invoke(null, secrets), "a second pass finds nothing");
                Assert.AreEqual(0, (int)clean.Invoke(null, new object[] { Path.Combine(folder, "missing"), new[] { "x" } }), "no Gradle project, nothing to do");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test, Category("PrivateArt")]
        public void TheLauncherIconComesFromTheGamesOwnArtWhenItIsPresent()
        {
            string path = (string)Tools().GetField("AppIconPath").GetValue(null);
            var icon = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path);
            if (icon == null) Assert.Ignore("The launcher icon lives with the private art of the live workspace.");
            Assert.AreEqual(512, icon.width); Assert.AreEqual(512, icon.height);
#if UNITY_ANDROID
            var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;
            var target = UnityEditor.Build.NamedBuildTarget.Android;
            UnityEditor.PlatformIcon[] before = UnityEditor.PlayerSettings.GetPlatformIcons(target, kind);
            var previous = Array.ConvertAll(before, slot => new[] { slot.GetTexture(0), slot.GetTexture(1) });
            try
            {
                Assert.IsTrue((bool)Tools().GetMethod("ApplyAppIcon", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null));
                foreach (UnityEditor.PlatformIcon slot in UnityEditor.PlayerSettings.GetPlatformIcons(target, kind))
                {
                    Assert.AreSame(icon, slot.GetTexture(0), "every launcher size uses the game's icon as background");
                    Assert.AreSame(icon, slot.GetTexture(1), "and as foreground");
                }
            }
            finally
            {
                UnityEditor.PlatformIcon[] restore = UnityEditor.PlayerSettings.GetPlatformIcons(target, kind);
                for (int i = 0; i < restore.Length && i < previous.Length; i++) { restore[i].SetTexture(previous[i][0], 0); restore[i].SetTexture(previous[i][1], 1); }
                UnityEditor.PlayerSettings.SetPlatformIcons(target, kind, restore);
            }
#endif
        }

        [Test]
        public void TheBundleSizeWarningOnlyAppearsAboveThreeGigabytes()
        {
            var settings = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            Assert.IsNotEmpty(settings);
            var serialized = new UnityEditor.SerializedObject(settings[0]);
            Assert.IsNotNull(serialized.FindProperty("AndroidAppBundleSizeToValidate"), "Unity keeps the bundle size warning in the player settings");
            int before = serialized.FindProperty("AndroidAppBundleSizeToValidate").intValue;
            try
            {
                int raised = (int)Tools().GetMethod("RaiseBundleSizeWarning", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
                Assert.AreEqual(Math.Max(before, 3072), raised, "the owner accepts bundles up to 3 GB");
                serialized.Update();
                Assert.AreEqual(raised, serialized.FindProperty("AndroidAppBundleSizeToValidate").intValue);
            }
            finally
            {
                serialized.Update();
                serialized.FindProperty("AndroidAppBundleSizeToValidate").intValue = before;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }


    // Hosted test guard and readback of the exact production save observation.
    // No separate AssetModificationProcessor or SaveAssets call in this fixture.
    internal static class HostedQualityPersistenceScope
    {
        private const string QualityPath = "ProjectSettings/QualitySettings.asset";
        [Serializable]
        private sealed class HostedSourceIdentity
        {
            public string schema, runId, runAttempt, sourceRevision, prHeadRevision, unityVersion;
        }

        internal static bool IsHosted
        {
            get
            {
                if (!UnityEngine.Application.isBatchMode ||
                    !string.Equals(Path.GetFullPath(UnityEngine.Application.dataPath), "/github/workspace/Assets", StringComparison.Ordinal) ||
                    !string.Equals(Path.GetFullPath(Directory.GetCurrentDirectory()), "/github/workspace", StringComparison.Ordinal))
                    return false;
                try
                {
                    var file = new FileInfo("/github/workspace/editmode-source.json");
                    if (!file.Exists || file.Length < 1 || file.Length > 1024 * 1024 ||
                        (file.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                    var receipt = UnityEngine.JsonUtility.FromJson<HostedSourceIdentity>(File.ReadAllText(file.FullName));
                    return receipt != null && receipt.schema == "ashen-crypt.public-build-editmode.source.v1" &&
                        receipt.unityVersion == "6000.7.1f1" &&
                        System.Text.RegularExpressions.Regex.IsMatch(receipt.runId ?? "", "^[1-9][0-9]*$") &&
                        System.Text.RegularExpressions.Regex.IsMatch(receipt.runAttempt ?? "", "^[1-9][0-9]*$") &&
                        System.Text.RegularExpressions.Regex.IsMatch(receipt.sourceRevision ?? "", "^[0-9a-f]{40}$") &&
                        System.Text.RegularExpressions.Regex.IsMatch(receipt.prHeadRevision ?? "", "^[0-9a-f]{40}$");
                }
                catch (Exception) { return false; }
            }
        }

        internal sealed class Observation
        {
            public int Calls, QualityReturned;
            public bool QualitySeen, SentinelSeen, Invalid;
        }
        internal static Observation SaveOnlyQuality(string sentinel)
        {
            if (!IsHosted || !sentinel.StartsWith("Assets/__AreQualityPersistenceExperiment_", StringComparison.Ordinal) ||
                !sentinel.EndsWith(".anim", StringComparison.Ordinal) || !File.Exists(sentinel))
                throw new InvalidOperationException("Refuse scoped persistence outside the test-owned hosted experiment");
            return AndroidPlayBundleTests.InvokeQualityPersistence(sentinel);
        }
    }

    // Hosted-gate diagnostics only: never normalize, save or clear native objects.
    // Raw byte snapshots remain in Library and are NOT upload globs. The workflow
    // emits bounded, sanitized diffs of the exact public settings allowlist.
    internal static class BuildEditModeColdImportDiagnostics
    {
        private const int MaxBytes = 1024 * 1024;
        private const string DirectoryPath = "Library/BuildEditModeColdImportDiagnostics";
        private static readonly string[] Files = {
            "Assets/Settings/Rendering/AreUrpPipeline.asset",
            "Assets/Settings/Rendering/AreUrpGlobalSettings.asset",
            "Assets/Settings/Rendering/AreUrpDefaultVolumeProfile.asset",
            "ProjectSettings/QualitySettings.asset",
            "ProjectSettings/GraphicsSettings.asset",
            "Packages/manifest.json",
            "Packages/packages-lock.json"
        };
        private static bool Enabled => UnityEngine.Application.isBatchMode && File.Exists("editmode-source.json");

        private static string Hash(byte[] bytes)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        // All stage labels are fixture constants. No test parameters or actual
        // source values are written into the Unity log.
        private static void Log(string stage, string evidence)
        {
            UnityEngine.Debug.Log("BUILD_EDITMODE_DIAGNOSTIC " + stage + " " + evidence);
        }

        internal static void Snapshot(string stage)
        {
            if (!Enabled) return;
            try
            {
                // Bind each snapshot to the exact source-receipt bytes so a cached
                // Library cannot contribute stale diagnostics from another run.
                byte[] receipt = File.ReadAllBytes("editmode-source.json");
                if (receipt.Length < 1 || receipt.Length > MaxBytes)
                {
                    Log(stage, "source receipt outside bound");
                    return;
                }
                string folder = Path.Combine(DirectoryPath, Hash(receipt), stage);
                Directory.CreateDirectory(folder);
                foreach (string path in Files)
                {
                    var info = new FileInfo(path);
                    if (!info.Exists || info.Length < 1 || info.Length > MaxBytes ||
                        (info.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        Log(stage, path + " unavailable");
                        continue;
                    }
                    byte[] bytes = File.ReadAllBytes(path);
                    if (bytes.Length > MaxBytes) { Log(stage, path + " exceeds bound"); continue; }
                    Log(stage, path + " bytes=" + bytes.Length + " sha256=" + Hash(bytes));
                    using var output = new FileStream(Path.Combine(folder, Path.GetFileName(path)), FileMode.CreateNew);
                    output.Write(bytes, 0, bytes.Length);
                }
            }
            catch (Exception error) { Log(stage, "snapshot unavailable: " + error.GetType().FullName); }
        }

        internal static void ReportQuality(string stage)
        {
            if (!Enabled) return;
            try
            {
                var getter = typeof(UnityEngine.QualitySettings).GetMethod("GetQualitySettings",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                var value = getter?.Invoke(null, null) as UnityEngine.Object;
                if (value == null) { Log(stage, "quality object unavailable"); return; }
                string path = UnityEditor.AssetDatabase.GetAssetPath(value);
                if (path != "ProjectSettings/QualitySettings.asset" && !string.IsNullOrEmpty(path)) path = "<other>";
                bool guidLookup = UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value,
                    out string guid, out long _);
                Log(stage, "quality path=" + (string.IsNullOrEmpty(path) ? "<empty>" : path) +
                    " guidLookup=" + guidLookup + " guidNonempty=" + !string.IsNullOrEmpty(guid) +
                    " persistent=" + UnityEditor.EditorUtility.IsPersistent(value) +
                    " dirty=" + UnityEditor.EditorUtility.IsDirty(value) +
                    " dirtyCount=" + UnityEditor.EditorUtility.GetDirtyCount(value));
            }
            catch (Exception error) { Log(stage, "quality observation unavailable: " + error.GetType().FullName); }
        }

        internal static void ReportUrp(string stage)
        {
            if (!Enabled) return;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    // Same exact lookup as the production guard; no SaveAssets,
                    // serialization or import operation is invoked by this probe.
                    var objects = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(Files[i]);
                    int dirty = 0, unavailable = 0;
                    long dirtyChanges = 0;
                    foreach (var value in objects)
                    {
                        if (value == null) { unavailable++; continue; }
                        if (UnityEditor.EditorUtility.IsDirty(value)) dirty++;
                        dirtyChanges += UnityEditor.EditorUtility.GetDirtyCount(value);
                    }
                    Log(stage, Files[i] + " objects=" + objects.Length + " dirty=" + dirty +
                        " unavailable=" + unavailable + " dirtyCountSum=" + dirtyChanges);
                }
            }
            catch (Exception error) { Log(stage, "URP observation unavailable: " + error.GetType().FullName); }
        }
    }
}
