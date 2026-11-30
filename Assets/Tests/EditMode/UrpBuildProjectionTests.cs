using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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

        [SetUp]
        public void CaptureFixtureSources() => originals = new[] { Pipeline, Global, Volume }.ToDictionary(p => p, File.ReadAllBytes);

        [TearDown]
        public void RestoreFixtureEvenAfterAFailedAssertion()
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
        private void AssertRestored()
        {
            foreach (var item in originals) CollectionAssert.AreEqual(item.Value, File.ReadAllBytes(item.Key), item.Key);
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

        [Test]
        public void RealPackageDefaultsAndDeclaredProjectionFieldsAreArchivedAndRestored()
        {
            Run(() =>
            {
                PackageDefaults();
                string pipeline = File.ReadAllText(Pipeline);
                Assert.IsTrue(pipeline.Contains("  m_PrefilterXRKeywords: 0\n"));
                File.WriteAllText(Pipeline, pipeline.Replace("  m_PrefilterXRKeywords: 0\n", "  m_PrefilterXRKeywords: 1\n"));
                string global = File.ReadAllText(Global);
                Assert.IsTrue(global.Contains("    m_RuntimeSettings:\n      m_List: []\n"));
                File.WriteAllText(Global, global.Replace("    m_RuntimeSettings:\n      m_List: []\n",
                    "    m_RuntimeSettings:\n      m_List:\n      - rid: 9163945884841148604\n"));
            });
            AssertRestored();
            string directory = (string)Guard().GetProperty("LastReceiptDirectory").GetValue(null);
            Assert.Greater(File.ReadAllBytes(Path.Combine(directory, "generated", Path.GetFileName(Volume))).Length, originals[Volume].Length);
        }

        [TestCase("authored-property")]
        [TestCase("foreign-runtime-reference")]
        public void UnexpectedProjectionFailsEvenAfterExactRestoration(string kind)
        {
            Assert.Throws<InvalidDataException>(() => Run(() =>
            {
                if (kind == "authored-property") File.AppendAllText(Pipeline, "  UnexpectedAuthoredSetting: 1\n");
                else File.WriteAllText(Global, File.ReadAllText(Global).Replace("    m_RuntimeSettings:\n      m_List: []\n",
                    "    m_RuntimeSettings:\n      m_List:\n      - rid: 999999999\n"));
            }));
            AssertRestored();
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
        public void OperationExceptionPropagatesAfterSourceRestoration()
        {
            var failure = new InvalidOperationException("explicit fixture operation failure");
            var observed = Assert.Throws<InvalidOperationException>(() => Run(() => { PackageDefaults(); throw failure; }));
            Assert.AreSame(failure, observed);
            AssertRestored();
        }
    }
}
