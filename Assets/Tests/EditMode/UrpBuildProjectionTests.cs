using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.EditMode.Tests
{
    /// <summary>Explicit adverse editor fixtures. The separate canonical Android run proves BuildPlayer integration.</summary>
    public sealed class UrpBuildProjectionTests
    {
        private const string Root = "Assets/Settings/Rendering/";
        private const string Pipeline = Root + "AreUrpPipeline.asset";
        private const string Global = Root + "AreUrpGlobalSettings.asset";
        private const string Volume = Root + "AreUrpDefaultVolumeProfile.asset";
        private Dictionary<string, byte[]> originals;

        [OneTimeSetUp]
        public void CaptureHostedColdImportBeforeUrpCases()
        {
            BuildEditModeColdImportDiagnostics.Snapshot("urp-fixture");
            BuildEditModeColdImportDiagnostics.ReportUrp("urp-fixture");
        }

        [SetUp]
        public void CaptureFixtureSources()
        {
            originals = new[] { Pipeline, Global, Volume }.ToDictionary(p => p, File.ReadAllBytes);
            BuildEditModeColdImportDiagnostics.ReportUrp("urp-case-before");
        }

        [TearDown]
        public void RestoreFixtureEvenAfterAFailedAssertion()
        {
            BuildEditModeColdImportDiagnostics.ReportUrp("urp-case-after-operation");
            try
            {
                foreach (var item in originals)
                {
                    if (!File.Exists(item.Key) || !File.ReadAllBytes(item.Key).SequenceEqual(item.Value))
                    {
                        File.WriteAllBytes(item.Key, item.Value);
                        AssetDatabase.ImportAsset(item.Key, ImportAssetOptions.ForceUpdate);
                    }
                }
            }
            finally
            {
                BuildEditModeColdImportDiagnostics.ReportUrp("urp-case-after-cleanup");
            }
        }

        private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
        private static Type Guard()
        {
            var type = Find("AreArpg.EditorTools.UrpBuildProjectionGuard");
            Assert.IsNotNull(type, "Canonical BuildPlayer lacks the source-projection transaction.");
            return type;
        }
        private static void Run(Action operation)
        {
            try { Guard().GetMethod("Run", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { operation, true }); }
            catch (TargetInvocationException error) { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); }
        }
        private void AssertSourceRestored()
        {
            foreach (var item in originals) CollectionAssert.AreEqual(item.Value, File.ReadAllBytes(item.Key), item.Key);
        }
        private void AssertRestored()
        {
            AssertSourceRestored();
            string directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
            var manifest = File.ReadAllText(Path.Combine(directory, "manifest.json"));
            StringAssert.Contains("SYNTHETIC_FIXTURE", manifest);
            StringAssert.Contains("\"restorationComplete\": true", manifest);
            foreach (string path in originals.Keys)
                CollectionAssert.AreEqual(originals[path], File.ReadAllBytes(Path.Combine(directory, "before", Path.GetFileName(path))));
        }
        private static void PackageDefaults()
        {
            var utility = Find("UnityEditor.Rendering.VolumeProfileUtils");
            Assert.IsNotNull(utility);
            var method = utility.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "EnsureAllOverridesForDefaultProfile" && m.GetParameters().Length == 2);
            var profile = AssetDatabase.LoadMainAssetAtPath(Volume);
            method.Invoke(null, new object[] { profile, null });
            AssetDatabase.SaveAssetIfDirty(profile);
        }

        [UnityTest]
        public IEnumerator RealPackageDefaultsAndDeclaredProjectionFieldsAreArchivedAndRestored()
        {
            Run(() =>
            {
                PackageDefaults();
                string pipeline = File.ReadAllText(Pipeline);
                Assert.IsTrue(pipeline.Contains("  m_PrefilterXRKeywords: 0\n"));
                Assert.IsTrue(pipeline.Contains("  m_PrefilteringModeAdditionalLight: 4\n"));
                foreach (string key in new[] { "m_PrefilterSSAOKeywords", "m_PrefilterExposure", "m_PrefilterVolumetricFog" })
                {
                    Assert.IsTrue(pipeline.Contains("  " + key + ": 0\n"));
                    pipeline = pipeline.Replace("  " + key + ": 0\n", "  " + key + ": 1\n");
                }
                File.WriteAllText(Pipeline, pipeline.Replace("  m_PrefilterXRKeywords: 0\n", "  m_PrefilterXRKeywords: 1\n")
                    .Replace("  m_PrefilteringModeAdditionalLight: 4\n", "  m_PrefilteringModeAdditionalLight: 5\n"));
                string global = File.ReadAllText(Global);
                Assert.IsTrue(global.Contains("    m_RuntimeSettings:\n      m_List: []\n"));
                File.WriteAllText(Global, global.Replace("    m_RuntimeSettings:\n      m_List: []\n",
                    "    m_RuntimeSettings:\n      m_List:\n      - rid: 9163945884841148604\n"));
            });
            AssertRestored();
            yield return null;
            foreach (string path in originals.Keys)
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path)) AssetDatabase.SaveAssetIfDirty(asset);
            AssertRestored();
            string directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
            Assert.Greater(File.ReadAllBytes(Path.Combine(directory, "generated", Path.GetFileName(Volume))).Length, originals[Volume].Length);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "defaults", "authored-ssao.asset")));
            StringAssert.Contains("authored-ssao.asset", File.ReadAllText(Path.Combine(directory, "manifest.json")));
        }

        [TestCase("authored-property")]
        [TestCase("foreign-runtime-reference")]
        [TestCase("invalid-prefilter-mode")]
        public void UnexpectedProjectionFailsEvenAfterExactRestoration(string kind)
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                PackageDefaults();
                if (kind == "authored-property") File.AppendAllText(Pipeline, "  UnexpectedAuthoredSetting: 1\n");
                else if (kind == "invalid-prefilter-mode")
                    File.WriteAllText(Pipeline, File.ReadAllText(Pipeline).Replace("  m_PrefilteringModeForwardPlus: 1\n", "  m_PrefilteringModeForwardPlus: 4\n"));
                else File.WriteAllText(Global, File.ReadAllText(Global).Replace("    m_RuntimeSettings:\n      m_List: []\n",
                    "    m_RuntimeSettings:\n      m_List:\n      - rid: 999999999\n"));
            }));
            AssertRestored();
        }

        [TestCase("m_PrefilterSSAOKeywords")]
        [TestCase("m_PrefilterExposure")]
        [TestCase("m_PrefilterVolumetricFog")]
        public void NewPackagePrefilterFieldsRemainBoolean(string key)
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                PackageDefaults();
                string pipeline = File.ReadAllText(Pipeline);
                Assert.IsTrue(pipeline.Contains("  " + key + ": 0\n"));
                File.WriteAllText(Pipeline, pipeline.Replace("  " + key + ": 0\n", "  " + key + ": 2\n"));
            }));
            AssertRestored();
        }

        private static void SetAuthoredSsao(float? intensity, bool? enabled)
        {
            var component = AssetDatabase.LoadAllAssetsAtPath(Volume).Single(o =>
                o.GetType().FullName == "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusionVolumeOverride");
            var serialized = new SerializedObject(component);
            var value = serialized.FindProperty("m_Intensity.m_Value");
            var flag = serialized.FindProperty("m_Intensity.m_OverrideState");
            Assert.IsNotNull(value); Assert.IsNotNull(flag);
            if (intensity.HasValue) value.floatValue = intensity.Value;
            if (enabled.HasValue) flag.boolValue = enabled.Value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(component);
        }

        [TestCase("value")]
        [TestCase("partial")]
        [TestCase("downgrade")]
        [TestCase("nondefault-disabled")]
        public void AuthoredSsaoCannotChangeExceptForExactConstructorDefaultProjection(string kind)
        {
            bool authoredFixture = kind == "downgrade" || kind == "nondefault-disabled";
            try
            {
                if (kind == "downgrade") SetAuthoredSsao(null, true);
                if (kind == "nondefault-disabled") SetAuthoredSsao(.41f, false);
                byte[] fixtureBefore = File.ReadAllBytes(Volume);
                if (kind == "downgrade") StringAssert.Contains("  m_Intensity:\n    m_OverrideState: 1\n", File.ReadAllText(Volume));
                if (kind == "nondefault-disabled") StringAssert.Contains("  m_Intensity:\n    m_OverrideState: 0\n    m_Value: 0.41\n", File.ReadAllText(Volume));
                Assert.Throws<InvalidDataException>(() => Run(() =>
                {
                    PackageDefaults();
                    // The nondefault-disabled case even restores the old value:
                    // exact flag normalization alone still cannot certify it.
                    if (kind == "value" || kind == "nondefault-disabled") SetAuthoredSsao(.41f, null);
                    else SetAuthoredSsao(null, false);
                }));
                CollectionAssert.AreEqual(fixtureBefore, File.ReadAllBytes(Volume));
                string directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
                StringAssert.Contains("An authored volume component changed.", File.ReadAllText(Path.Combine(directory, "manifest.json")));
                if (!authoredFixture) AssertRestored();
            }
            finally
            {
                if (authoredFixture)
                {
                    File.WriteAllBytes(Volume, originals[Volume]);
                    AssetDatabase.ImportAsset(Volume, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }
            }
            AssertSourceRestored();
        }

        [Test]
        public void AnotherAuthoredVolumeComponentCannotUseTheSsaoProjectionException()
        {
            try
            {
                var profile = AssetDatabase.LoadMainAssetAtPath(Volume);
                var type = Find("UnityEngine.Rendering.Universal.Bloom");
                Assert.IsNotNull(type);
                var add = profile.GetType().GetMethod("Add", new[] { typeof(Type), typeof(bool) });
                Assert.IsNotNull(add);
                var component = (UnityEngine.Object)add.Invoke(profile, new object[] { type, false });
                AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(component);
                AssetDatabase.SaveAssetIfDirty(profile);
                byte[] fixtureBefore = File.ReadAllBytes(Volume);
                Assert.Throws<InvalidDataException>(() => Run(PackageDefaults));
                CollectionAssert.AreEqual(fixtureBefore, File.ReadAllBytes(Volume));
                string directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
                StringAssert.Contains("An authored volume component changed.", File.ReadAllText(Path.Combine(directory, "manifest.json")));
            }
            finally
            {
                File.WriteAllBytes(Volume, originals[Volume]);
                AssetDatabase.ImportAsset(Volume, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
            AssertSourceRestored();
        }

        [Test]
        public void AChangedGeneratedVolumeDefaultIsNotAcceptedAsPackageOutput()
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                PackageDefaults();
                var bloom = AssetDatabase.LoadAllAssetsAtPath(Volume).Single(o => o.name == "Bloom");
                var serialized = new SerializedObject(bloom);
                var intensity = serialized.FindProperty("intensity.m_Value");
                Assert.IsNotNull(intensity); intensity.floatValue = 2;
                serialized.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssetIfDirty(bloom);
            }));
            AssertRestored();
        }


        [Test]
        public void AProfileSelfReferenceCannotHideAnOrphanDefaultComponent()
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                PackageDefaults();
                string text = File.ReadAllText(Volume);
                var first = Regex.Match(text, @"(?m)^  components:\n  - \{fileID: (-?[0-9]+)\}\n");
                Assert.IsTrue(first.Success);
                File.WriteAllText(Volume, text.Substring(0, first.Index) +
                    first.Value.Replace(first.Groups[1].Value, "11400000") + text.Substring(first.Index + first.Length));
            }));
            AssertRestored();
        }

        [Test]
        public void APartialDefaultSetCannotPassASuccessfulOperation()
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                PackageDefaults();
                var profile = AssetDatabase.LoadMainAssetAtPath(Volume);
                var bloom = AssetDatabase.LoadAllAssetsAtPath(Volume).Single(o => o.name == "Bloom");
                profile.GetType().GetMethod("Remove", new[] { typeof(Type) }).Invoke(profile, new object[] { bloom.GetType() });
                AssetDatabase.RemoveObjectFromAsset(bloom);
                UnityEngine.Object.DestroyImmediate(bloom, true);
                EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile);
            }));
            AssertRestored();
        }

        [Test]
        public void CorruptedBackupFailsAndRetainsItsJournalDespiteSuccessfulSourceRestoration()
        {
            string directory = null;
            try
            {
                Assert.Throws<InvalidDataException>(() => Run(() =>
                {
                    PackageDefaults();
                    directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
                    File.WriteAllText(Path.Combine(directory, "before", Path.GetFileName(Pipeline)), "explicit corrupted fixture backup\n");
                }));
                AssertSourceRestored();
                Assert.IsNotNull(directory);
                var manifest = File.ReadAllText(Path.Combine(directory, "manifest.json"));
                StringAssert.Contains("\"restorationComplete\": true", manifest);
                StringAssert.Contains("\"archivesComplete\": false", manifest);
                Assert.AreEqual(directory + "\n", File.ReadAllText("Library/UrpBuildProjection/pending.json"));
            }
            finally
            {
                // Fixture-only cleanup: preserve the failed journal and clear only our own marker after exact source proof.
                AssertSourceRestored();
                const string pending = "Library/UrpBuildProjection/pending.json";
                if (directory != null && File.Exists(pending) && File.ReadAllText(pending) == directory + "\n")
                {
                    File.Copy(pending, Path.Combine(directory, "fixture-retained-pending.txt"), true);
                    File.Delete(pending);
                }
            }
        }

        [Test]
        public void OperationExceptionPropagatesAfterSourceRestoration()
        {
            var failure = new InvalidOperationException("explicit fixture operation failure");
            var observed = Assert.Throws<InvalidOperationException>(() => Run(() => { PackageDefaults(); throw failure; }));
            Assert.AreSame(failure, observed);
            AssertRestored();
        }
    }
}
