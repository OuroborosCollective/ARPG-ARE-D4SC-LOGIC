using System;
using System.IO;
using System.Reflection;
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

        [OneTimeSetUp]
        public void CaptureHostedColdImportBeforeAndroidCases()
        {
            BuildEditModeColdImportDiagnostics.Snapshot("android-fixture");
            BuildEditModeColdImportDiagnostics.ReportQuality("android-fixture");
        }

        [SetUp]
        public void ReportHostedQualityBeforeCase() => BuildEditModeColdImportDiagnostics.ReportQuality("android-case-before");

        [TearDown]
        public void ReportHostedQualityAfterCase() => BuildEditModeColdImportDiagnostics.ReportQuality("android-case-after");

        private static void WriteQualityFixture(int editorLevel, int serializedLevel,
            System.Collections.Generic.KeyValuePair<string, int>[] values)
        {
            BuildEditModeColdImportDiagnostics.ReportQuality("quality-write-before");
            UnityEngine.QualitySettings.SetQualityLevel(editorLevel, true);
            var settings = NativeQualitySettings();
            using var serialized = new UnityEditor.SerializedObject(settings);
            serialized.Update();
            var map = serialized.FindProperty("m_PerPlatformDefaultQuality");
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
            UnityEditor.AssetDatabase.SaveAssetIfDirty(settings);
            BuildEditModeColdImportDiagnostics.ReportQuality("quality-write-after");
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
                        WriteQualityFixture(original.editorLevel, original.serializedLevel, original.defaults);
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
