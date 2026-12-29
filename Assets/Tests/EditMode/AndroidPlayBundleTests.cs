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
}
