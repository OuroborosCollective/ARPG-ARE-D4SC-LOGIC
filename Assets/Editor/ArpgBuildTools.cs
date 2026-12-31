#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AreArpg.EditorTools
{
    public static class ArpgBuildTools
    {
        private const string ScenePath = "Assets/Scenes/Arena.unity";
        private const string EntryScenePath = "Assets/Scenes/AshenEntry.unity";

        private const string WildwoodLayout = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";

        private static string[] EntryBuildScenes()
        {
            bool hasScene = File.Exists(WildwoodOutdoorBake.Source);
            bool hasLayout = File.Exists(WildwoodLayout);
            if (hasScene != hasLayout)
                throw new InvalidDataException("Install both the Wildwood scene and its matching terrain data.");
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            if (!hasScene) throw new InvalidDataException("A playable outdoor build requires the provisioned Wildwood art.");
#else
            if (hasScene) throw new InvalidDataException("Wildwood is a bake source. Recompile for Pallisade before preparing the playable scenes.");
#endif
            return new[] { EntryScenePath, ScenePath };
        }

        /// <summary>Open the explicit two-act profile without replacing the legacy scene or its saves.</summary>
        [MenuItem("ARE ARPG/1. Open Ashen Crypt Entry")]
        public static void PrepareEntryScene()
        {
            string[] scenes = EntryBuildScenes();
            if (!File.Exists(EntryScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, EntryScenePath);
            }
            else EditorSceneManager.OpenScene(EntryScenePath, OpenSceneMode.Single);
#if ASHEN_OPEN_WORLD_PALLISADE || ASHEN_OPEN_WORLD_PILOT
            WildwoodOutdoorBake.Bake();
#endif
            EditorBuildSettings.scenes = Array.ConvertAll(scenes, path => new EditorBuildSettingsScene(path, true));
        }

        /// <summary>Explicitly rebuild the legacy demo scene when that editor command is chosen.</summary>
        [MenuItem("ARE ARPG/1. Prepare Demo Scene")]
        public static void PrepareDemoScene()
        {
            if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("ARE ARPG: Empty scene prepared. ArenaRuntime creates the arena at Play.");
        }

        /// <summary>Build both entry and legacy scenes using the configured Android target and inspect the real build result.</summary>
        [MenuItem("ARE ARPG/2. Build Android APK")]
        public static void BuildAndroidApk()
        {
            CheckAndroidWorld(false);
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before building.");
            PrepareEntryScene();
            ApplyAndroidPlayerSettings();
            if (!Directory.Exists("Builds")) Directory.CreateDirectory("Builds");
            BuildReportGuard(BuildPlayerPreservingUrpSources(EntryBuildScenes(), "Builds/ARE-Ashen-Crypt.apk",
                BuildTarget.Android, BuildOptions.None));
        }

        // Independent sideload identity permits installation beside Google's differently signed Play build.
        public static void BuildDirectArmoryApk()
        {
            CheckAndroidWorld(false);
            PrepareEntryScene();
            ApplyAndroidPlayerSettings();
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PlayPackageName + ".direct");
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.useCustomKeystore = false;
            Directory.CreateDirectory("Builds");
            var required = new System.Collections.Generic.List<string>();
            foreach (var family in new[] { "Glut", "Schwarz" })
            {
                string prefix = family == "Glut" ? "glut" : "schwarz";
                foreach (int id in new[] {1,2,3,4,5,6,7,8,9,10,11,12,15,16,17,20,21,24,28,29,30})
                {
                    string stem = prefix + "." + id.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
                    required.Add("Assets/Resources/ARE/Visuals/" + family + "/" + stem + ".obj");
                    required.Add("Assets/Resources/ARE/" + family + "Icons/" + stem + ".png");
                }
                required.Add("Assets/Resources/ARE/GearBanks/" + prefix + ".json");
            }
            const string bank = "Assets/Resources/ARE/Hcap/";
            foreach (var family in new[] {"straight_sword","greatsword","dagger","axe","greataxe","hammer","great_hammer","spear","bow","staff"})
                for (int stroke=1;stroke<=4;stroke++) required.Add(bank + family + "__attack_0" + stroke + ".hcap");
            required.Add(bank + "dodge_forward.hcap");
            required.Add(bank + "index.json");
            required.Add("Assets/Resources/ARE/Visuals/EntryHero.prefab");
            foreach (string path in required)
                if (AssetDatabase.LoadMainAssetAtPath(path) == null) throw new InvalidDataException("Required asset missing: " + path);
            var result = BuildPlayerPreservingUrpSources(EntryBuildScenes(), "Builds/Ashen-Crypt-Schwarzschleier.apk",
                BuildTarget.Android, BuildOptions.DetailedBuildReport);
            BuildReportGuard(result);
            var packed = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var archive in result.packedAssets)
                foreach (var item in archive.contents) packed.Add(item.sourceAssetPath);
            foreach (string path in required)
                if (!packed.Contains(path)) throw new InvalidDataException("Asset missing in Android build report: " + path);
            File.WriteAllLines("Builds/armory-packed.txt", required);
        }

        private static void ApplyAndroidPlayerSettings()
        {
            PlayerSettings.companyName = "OuroborosCollective";
            PlayerSettings.productName = "ARE Ashen Crypt";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PlayPackageName);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            RaiseBundleSizeWarning();
            ApplyAppIcon();
        }

        /// <summary>
        /// The launcher icon, rendered from the game's own (licensed) art. It lives with the private art, so a checkout
        /// without that art keeps Unity's default icon.
        /// </summary>
        public const string AppIconPath = "Assets/PrivateArt/Branding/AshenCryptIcon.png";

        internal static bool ApplyAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon == null) return false;
#if UNITY_ANDROID
            // Unity 6.6 only builds adaptive icons: background (layer 0) and foreground (layer 1). The opaque icon fills
            // both, so the launcher's mask and parallax always show the game's art; its motif sits in the central two thirds.
            var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(UnityEditor.Build.NamedBuildTarget.Android, kind);
            foreach (PlatformIcon slot in icons) { slot.SetTexture(icon, 0); slot.SetTexture(icon, 1); }
            PlayerSettings.SetPlatformIcons(UnityEditor.Build.NamedBuildTarget.Android, kind, icons);
            return true;
#else
            return false;
#endif
        }

        /// <summary>
        /// Above this size Unity stops a bundle build with a modal question. The owner accepts bundles up to 3 GB
        /// (2026-11-22); the game's data travels in an install-time asset pack, so the base module stays small.
        /// </summary>
        public const int BundleSizeWarningMegabytes = 3072;

        /// <summary>Unity 6.6 keeps this threshold internal, so it is raised through the serialized player settings.</summary>
        internal static int RaiseBundleSizeWarning()
        {
            UnityEngine.Object[] settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings == null || settings.Length == 0) return -1;
            var serialized = new SerializedObject(settings[0]);
            SerializedProperty size = serialized.FindProperty("AndroidAppBundleSizeToValidate");
            if (size == null) return -1;
            if (size.intValue < BundleSizeWarningMegabytes)
            {
                size.intValue = BundleSizeWarningMegabytes;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return size.intValue;
        }

        public const string PlayPackageName = "com.ouroboroscollective.areashencrypt";
        /// <summary>Environment variable naming the signing file of the Google Play upload key (outside the project).</summary>
        public const string SigningVariable = "ARE_ANDROID_SIGNING";

        [Serializable]
        private sealed class SigningFile { public string keystore = ""; public string alias = ""; public string storePassword = ""; public string keyPassword = ""; }

        /// <summary>
        /// The upload key and its passwords come from the file named by ARE_ANDROID_SIGNING. Both the file and the key
        /// must lie outside the project, so neither can be committed, and nothing of them is ever logged.
        /// </summary>
        private static SigningFile ReadSigning()
        {
            string path = Environment.GetEnvironmentVariable(SigningVariable);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new InvalidOperationException(SigningVariable + " must name the signing file of the Google Play upload key.");
            if (InsideProject(path)) throw new InvalidOperationException("The signing file must not lie inside the project.");
            SigningFile signing = JsonUtility.FromJson<SigningFile>(File.ReadAllText(path));
            if (signing == null || string.IsNullOrEmpty(signing.keystore) || !File.Exists(signing.keystore) || string.IsNullOrEmpty(signing.alias) ||
                string.IsNullOrEmpty(signing.storePassword) || string.IsNullOrEmpty(signing.keyPassword))
                throw new InvalidOperationException("The signing file of the Google Play upload key is incomplete.");
            if (InsideProject(signing.keystore)) throw new InvalidOperationException("The upload key must not lie inside the project.");
            return signing;
        }

        private static bool InsideProject(string path)
        {
            // Windows and macOS file systems ignore case by default, so a differently written path is still the project.
            bool ignoreCase = Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.OSXEditor;
            return InsideFolder(path, Directory.GetCurrentDirectory(), ignoreCase);
        }

        /// <summary>Whether a path lies in the folder; the trailing separator keeps sibling folders with the same prefix outside.</summary>
        internal static bool InsideFolder(string path, string folder, bool ignoreCase)
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(root, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        /// <summary>
        /// Seconds since 2026-01-01 UTC: every bundle built later carries a higher version code, as Google Play requires,
        /// also when two builds start in the same minute. Play's largest code (2,100,000,000) is only reached in 2092. The
        /// first two bundles counted minutes (469318, 469396); every code counted in seconds is higher than those.
        /// </summary>
        public static int PlayVersionCode(DateTime utcNow)
        {
            return checked((int)Math.Floor((utcNow - new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds));
        }

        /// <summary>
        /// Signed Android App Bundle for a Google Play testing track (owner decision 2026-11-22). The game's assets go into
        /// an install-time asset pack (split application binary), so the base module stays under Play's size limit. The
        /// upload key and the version code are set for this build only; afterwards the project settings are as before
        /// and hold no password.
        /// </summary>
        /// <summary>#337: where the build writes "&lt;sha8&gt; / &lt;versionCode&gt;"; the game reads it for its error report.</summary>
        internal const string BuildStampPath = "Assets/Resources/ARE/BuildStamp.txt";

        // Strict readback of scripts/ci/build_identity.py stamp. Compare the
        // complete canonical document, not only the 16 displayed hex digits.
        internal static string ReceiptStampText(byte[] document, string digest, string source,
            string platform, string package, string profile, int code, string editor)
        {
            bool Matches(string value, string pattern) => value != null &&
                System.Text.RegularExpressions.Regex.IsMatch(value, @"\A" + pattern + @"\z",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            if (document == null || !Matches(digest, "[a-f0-9]{64}") || !Matches(source, "[a-f0-9]{40}") ||
                (platform != "android" && platform != "windows") || code < 1 || code > 2100000000 ||
                !Matches(profile, "[a-z0-9][a-z0-9-]{0,62}") ||
                !Matches(package, @"[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z][A-Za-z0-9_]*)+") ||
                !Matches(editor, @"[0-9]+\.[0-9]+\.[0-9]+[a-z][0-9]+"))
                throw new InvalidDataException("A verified build receipt and exact target are required.");

            // Only unescaped ASCII values can reach this point.
            string id = "ac1-" + digest.Substring(0, 16);
            string expected = "{\"build_id\":\"" + id + "\",\"manifest_sha256\":\"" + digest +
                "\",\"package\":\"" + package + "\",\"platform\":\"" + platform +
                "\",\"profile\":\"" + profile + "\",\"schema\":\"are.arpg.build-identity.v1\"" +
                ",\"source_commit_sha\":\"" + source + "\",\"unity_editor_version\":\"" + editor +
                "\",\"version_code\":" + code.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}\n";
            if (!System.Linq.Enumerable.SequenceEqual(document, System.Text.Encoding.UTF8.GetBytes(expected)))
                throw new InvalidDataException("The build receipt does not match the requested player.");
            return BuildStampText(id, code);
        }

        // Public receipts use the same text as BuildIdentity.Parse. Only the
        // receipt verifier may supply an ac1 ID to the player build.
        internal static string BuildStampText(string identity, int versionCode)
        {
            if (identity != null && System.Text.RegularExpressions.Regex.IsMatch(identity, @"\Aac1-[0-9a-f]{16}\z"))
                return identity;
            return LegacySourceStamp(identity, versionCode);
        }

        // ARE_BUILD_SOURCE is just a commit hint, never a build receipt.
        private static string LegacySourceStamp(string sourceSha, int versionCode)
        {
            bool hex = sourceSha != null &&
                       System.Text.RegularExpressions.Regex.IsMatch(sourceSha, @"\A[0-9a-f]{8,}\z");
            return (hex ? sourceSha.Substring(0, 8) : "unbekannt") + " / " + versionCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // The old one-time 1.0.21 reset stays an isolated historical test mechanism.
        // The current Play bundle must preserve existing player checkpoints.
        internal static void RequireSavePreservingAndroidSymbols(string defines)
        {
            foreach (string symbol in (defines ?? "").Split(';'))
                if (symbol.Trim() == "ASHEN_APPROVED_TEST_RESET_1_0_21")
                    throw new InvalidOperationException("Google Play bundle refused: checkpoint deletion is enabled.");
        }

        // Preparing the entry bakes the forest in the currently compiled Editor.
        // The Android player uses its own target symbols. They must agree before
        // any scene changes, asset writes or signing operations.
        internal static void RequireAndroidWorldProfile(string symbols, bool compiledPallisade, bool haveArt, bool bundle)
        {
            RequireSavePreservingAndroidSymbols(symbols);
            bool pallisade = false;
            foreach (string token in (symbols ?? "").Split(';'))
            {
                string symbol = token.Trim();
                if (symbol == "ASHEN_OPEN_WORLD_PILOT")
                    throw new InvalidOperationException("The private pilot requires its own application identity.");
                if (symbol == "ASHEN_OPEN_WORLD_PALLISADE") pallisade = true;
            }
            // Only the source checkout's unsigned smoke build can omit the world.
            if (compiledPallisade != pallisade || haveArt != pallisade || (bundle && !pallisade))
                throw new InvalidOperationException("Android requires matching Pallisade symbols and licensed outdoor assets. Check the target and recompile.");
        }

        private static void CheckAndroidWorld(bool bundle)
        {
#if ASHEN_APPROVED_TEST_RESET_1_0_21
            RequireSavePreservingAndroidSymbols("ASHEN_APPROVED_TEST_RESET_1_0_21");
#endif
#if ASHEN_OPEN_WORLD_PILOT
            throw new InvalidOperationException("A private pilot Editor cannot package the Pallisade identity.");
#else
#if ASHEN_OPEN_WORLD_PALLISADE
            const bool compiled = true;
#else
            const bool compiled = false;
#endif
            string symbols = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Android);
            bool source = File.Exists(WildwoodOutdoorBake.Source);
            if (source != File.Exists(WildwoodLayout))
                throw new InvalidDataException("Install both the Wildwood scene and its matching terrain data.");
            RequireAndroidWorldProfile(symbols, compiled, source, bundle);
#if ASHEN_OPEN_WORLD_PALLISADE
            AreVillageMeshLods.RequirePlayableVillage();
            AschenwachtCourtBuilder.RequireRuntimeCourtBendMeshes();
            AschenwachtCourtBuilder.RequireRuntimeCourtFloorMeshes();
#endif
#endif
        }

        [MenuItem("ARE ARPG/3. Build Signed App Bundle for Google Play")]
        public static void BuildAndroidAppBundle()
        {
            // Refuse stale passwords before any build/quality mutation. Never
            // capture or restore password values, even on an early failure.
            try
            {
                RequireEmptyAndroidSigningPasswords();
                BuildSignedAppBundleWithoutStoredPasswords();
            }
            finally { ClearAndroidSigningPasswords(); }
        }

        private static void RequireEmptyAndroidSigningPasswords()
        {
            if (!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new InvalidOperationException("Android signing passwords must be empty outside the build operation.");
        }

        private static void ClearAndroidSigningPasswords()
        {
            try
            {
                if (!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass))
                    PlayerSettings.Android.keystorePass = "";
            }
            finally
            {
                if (!string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                    PlayerSettings.Android.keyaliasPass = "";
            }
        }

        private static void BuildSignedAppBundleWithoutStoredPasswords()
        {
            CheckAndroidWorld(true);
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before building.");
            Hcap.Editor.HcapGripBaker.Validate();
            SigningFile signing = ReadSigning();
            PrepareEntryScene();
            ApplyAndroidPlayerSettings();
            bool bundle = EditorUserBuildSettings.buildAppBundle, split = PlayerSettings.Android.splitApplicationBinary;
            bool customKey = PlayerSettings.Android.useCustomKeystore;
            string keystore = PlayerSettings.Android.keystoreName, alias = PlayerSettings.Android.keyaliasName;
            int versionCode = PlayerSettings.Android.bundleVersionCode;
            try
            {
                PlayerSettings.Android.bundleVersionCode = PlayVersionCode(DateTime.UtcNow);
                File.WriteAllText(BuildStampPath, LegacySourceStamp(Environment.GetEnvironmentVariable("ARE_BUILD_SOURCE"),
                    PlayerSettings.Android.bundleVersionCode));
                AssetDatabase.ImportAsset(BuildStampPath, ImportAssetOptions.ForceSynchronousImport);
                EditorUserBuildSettings.buildAppBundle = true;
                PlayerSettings.Android.splitApplicationBinary = true;
                if (!Directory.Exists("Builds")) Directory.CreateDirectory("Builds");
                BuildReportGuard(BuildPlayerPreservingUrpSources(EntryBuildScenes(), "Builds/ARE-Ashen-Crypt.aab",
                    BuildTarget.Android, BuildOptions.None, build =>
                    {
                        // Both quality-only saves happen outside this actual
                        // BuildPlayer operation. Credentials must never be
                        // present while those additional saves are invoked.
                        try
                        {
                            PlayerSettings.Android.useCustomKeystore = true;
                            PlayerSettings.Android.keystoreName = signing.keystore;
                            PlayerSettings.Android.keyaliasName = signing.alias;
                            PlayerSettings.Android.keystorePass = signing.storePassword;
                            PlayerSettings.Android.keyaliasPass = signing.keyPassword;
                            build();
                        }
                        finally
                        {
                            try { ClearAndroidSigningPasswords(); }
                            finally
                            {
                                PlayerSettings.Android.keystoreName = keystore;
                                PlayerSettings.Android.keyaliasName = alias;
                                PlayerSettings.Android.useCustomKeystore = customKey;
                            }
                        }
                    }));
            }
            finally
            {
                try { ClearAndroidSigningPasswords(); }
                finally
                {
                    try
                    {
                        PlayerSettings.Android.keystoreName = keystore;
                        PlayerSettings.Android.keyaliasName = alias;
                        PlayerSettings.Android.useCustomKeystore = customKey;
                        PlayerSettings.Android.bundleVersionCode = versionCode;
                        AssetDatabase.DeleteAsset(BuildStampPath); // the checkout stays as committed
                        EditorUserBuildSettings.buildAppBundle = bundle;
                        PlayerSettings.Android.splitApplicationBinary = split;
                    }
                    finally { RemoveKeyPasswords(GradleProject, signing.storePassword, signing.keyPassword); }
                }
            }
        }

        /// <summary>Where Unity 6.6 generates the Gradle project of a player build.</summary>
        private const string GradleProject = "Library/Bee/Android/Prj";

        /// <summary>
        /// Unity writes the key passwords as plain text into the generated Gradle build files. After a signed build they
        /// are removed again, whether the build succeeded or not; returns how many files were cleaned. Gradle's own script
        /// cache in the build user's home lies outside the project and is cleaned by the release procedure.
        /// </summary>
        internal static int RemoveKeyPasswords(string folder, params string[] secrets)
        {
            if (!Directory.Exists(folder)) return 0;
            int cleaned = 0;
            foreach (string pattern in new[] { "*.gradle", "*.properties", "*.kts" })
                foreach (string file in Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(file), scrubbed = text;
                    foreach (string secret in secrets)
                        if (!string.IsNullOrEmpty(secret)) scrubbed = scrubbed.Replace(secret, "");
                    if (scrubbed == text) continue;
                    File.WriteAllText(file, scrubbed);
                    cleaned++;
                }
            return cleaned;
        }

        private const string QualitySourcePath = "ProjectSettings/QualitySettings.asset";
        private const string QualityJournalRoot = "Library/AndroidMediumBuildQuality";
        private const string QualityPending = QualityJournalRoot + "/pending.txt";

        private static UnityEngine.Object QualitySettingsObject()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var getter = typeof(QualitySettings).GetMethod("GetQualitySettings", flags, null, Type.EmptyTypes, null);
            var settings = getter?.Invoke(null, null) as UnityEngine.Object;
            if (settings == null) throw new InvalidDataException("QualitySettings object is unavailable.");
            return settings;
        }

        private static SerializedProperty QualityDefaultMap(SerializedObject serialized)
        {
            var map = serialized.FindProperty("m_PerPlatformDefaultQuality");
            if (map == null || !map.isArray)
                throw new InvalidDataException("QualitySettings platform default map is unavailable.");
            return map;
        }

        private static SerializedProperty QualityCurrentLevel(SerializedObject serialized)
        {
            var current = serialized.FindProperty("m_CurrentQuality");
            if (current == null || current.propertyType != SerializedPropertyType.Integer)
                throw new InvalidDataException("QualitySettings serialized current level is unavailable.");
            return current;
        }

        private static System.Collections.Generic.KeyValuePair<string, int>[] ReadQualityDefaults(SerializedObject serialized)
        {
            var map = QualityDefaultMap(serialized);
            var pairs = new System.Collections.Generic.KeyValuePair<string, int>[map.arraySize];
            var keys = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pairs.Length; i++)
            {
                var pair = map.GetArrayElementAtIndex(i);
                var key = pair.FindPropertyRelative("first");
                var value = pair.FindPropertyRelative("second");
                if (key == null || value == null || key.propertyType != SerializedPropertyType.String ||
                    value.propertyType != SerializedPropertyType.Integer || string.IsNullOrEmpty(key.stringValue) ||
                    !keys.Add(key.stringValue))
                    throw new InvalidDataException("QualitySettings platform default pair is invalid or duplicated.");
                pairs[i] = new System.Collections.Generic.KeyValuePair<string, int>(key.stringValue, value.intValue);
            }
            return pairs;
        }

        private static byte[] ReadQualitySource()
        {
            var file = new FileInfo(QualitySourcePath);
            if (!file.Exists || file.Length <= 0 || file.Length > 1024 * 1024 ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Missing, oversized or linked quality source.");
            return File.ReadAllBytes(QualitySourcePath);
        }


        // A native hosted experiment proved that GUID-scoped SaveAssetIfDirty
        // does not persist this ProjectSettings object, while OnWillSaveAssets
        // can isolate it. Keep the scope exact and fail closed on any loss of
        // that proof. Neither passwords nor unrelated paths are logged.
        private sealed class QualityPersistenceFailure : InvalidOperationException
        {
            public QualityPersistenceFailure(Exception inner) :
                base("Scoped quality persistence failed; explicit recovery required.", inner) { }
        }

        internal static QualitySettingsSaveScope.Observation SaveQualitySettingsOnly(string expectedExcludedPath = null)
        {
            try
            {
                RequireEmptyAndroidSigningPasswords();
                var settings = QualitySettingsObject();
                if (!EditorUtility.IsDirty(settings))
                    throw new InvalidOperationException("Expected a dirty native QualitySettings object before scoped persistence.");
                var otherBefore = HashOtherProjectSettings();
                QualitySettingsSaveScope.Observation observation = null;
                Exception saveError = null, verifyError = null;
                try { observation = QualitySettingsSaveScope.Save(expectedExcludedPath); }
                catch (Exception error) { saveError = error; }
                try
                {
                    // Verify unrelated project-setting files even after a
                    // failed native save, without reading their content aloud
                    // or overwriting anything for recovery.
                    var otherAfter = HashOtherProjectSettings();
                    if (otherBefore.Count != otherAfter.Count ||
                        otherBefore.Any(pair => !otherAfter.TryGetValue(pair.Key, out string hash) || hash != pair.Value))
                        throw new InvalidDataException("An unrelated ProjectSettings file changed during quality persistence.");
                    RequireEmptyAndroidSigningPasswords();
                    if (saveError == null)
                    {
                        if (settings != QualitySettingsObject() || EditorUtility.IsDirty(settings))
                            throw new InvalidDataException("Native QualitySettings did not become clean after scoped persistence.");
                        VerifyPersistedQualitySource(settings);
                    }
                }
                catch (Exception error) { verifyError = error; }
                ThrowQualityFailures(saveError, verifyError);
                return observation;
            }
            catch (Exception error) { throw new QualityPersistenceFailure(error); }
        }

        private static System.Collections.Generic.Dictionary<string, string> HashOtherProjectSettings()
        {
            var result = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            var pending = new System.Collections.Generic.Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo("ProjectSettings"));
            string quality = Path.GetFullPath(QualitySourcePath);
            long totalBytes = 0;
            while (pending.Count != 0)
            {
                var directory = pending.Pop();
                if (!directory.Exists || (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Refuse missing or linked ProjectSettings directory.");
                foreach (var item in directory.EnumerateFileSystemInfos())
                {
                    if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("Refuse linked ProjectSettings input.");
                    if (item is DirectoryInfo child) { pending.Push(child); continue; }
                    if (!(item is FileInfo file)) throw new InvalidDataException("Unexpected ProjectSettings entry.");
                    if (string.Equals(file.FullName, quality, StringComparison.Ordinal)) continue;
                    totalBytes += file.Length;
                    if (totalBytes > 64L * 1024 * 1024 || result.Count >= 4096)
                        throw new InvalidDataException("ProjectSettings isolation proof exceeds its safe bound.");
                    using var input = File.OpenRead(file.FullName);
                    using var sha = System.Security.Cryptography.SHA256.Create();
                    result.Add(file.FullName, BitConverter.ToString(sha.ComputeHash(input)));
                }
            }
            return result;
        }

        private static void VerifyPersistedQualitySource(UnityEngine.Object settings)
        {
            using var serialized = new SerializedObject(settings);
            serialized.Update();
            int expectedLevel = QualityCurrentLevel(serialized).intValue;
            var expected = ReadQualityDefaults(serialized).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            string text = System.Text.Encoding.UTF8.GetString(ReadQualitySource()).Replace("\r\n", "\n");
            var level = System.Text.RegularExpressions.Regex.Matches(text, @"(?m)^  m_CurrentQuality: ([0-9]+)$");
            var header = System.Text.RegularExpressions.Regex.Matches(text, @"(?m)^  m_PerPlatformDefaultQuality:(?: \{\})?$");
            if (level.Count != 1 || header.Count != 1 ||
                !int.TryParse(level[0].Groups[1].Value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int actualLevel) || actualLevel != expectedLevel)
                throw new InvalidDataException("Persisted QualitySettings current level or map header is invalid.");
            var actual = new System.Collections.Generic.Dictionary<string, int>(StringComparer.Ordinal);
            bool empty = header[0].Value.EndsWith("{}", StringComparison.Ordinal);
            string tail = text.Substring(header[0].Index + header[0].Length);
            foreach (string line in tail.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = System.Text.RegularExpressions.Regex.Match(line, @"^    ([^:]+): ([0-9]+)$");
                if (empty || !pair.Success ||
                    !int.TryParse(pair.Groups[2].Value, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out int value) ||
                    actual.ContainsKey(pair.Groups[1].Value))
                    throw new InvalidDataException("Persisted QualitySettings platform map is invalid.");
                actual.Add(pair.Groups[1].Value, value);
            }
            if (actual.Count != expected.Count || expected.Any(pair =>
                !actual.TryGetValue(pair.Key, out int value) || value != pair.Value))
                throw new InvalidDataException("Persisted QualitySettings platform map differs from the native object.");
        }

        private static void WriteQualityEvidence(string path, byte[] bytes)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private sealed class AndroidQualitySnapshot
        {
            private readonly UnityEngine.Object settings;
            private readonly string[] names;
            private readonly int editorLevel, serializedLevel;
            private readonly System.Collections.Generic.KeyValuePair<string, int>[] defaults;
            public readonly byte[] source;

            public AndroidQualitySnapshot()
            {
                settings = QualitySettingsObject();
                // Do not turn unsaved user work into a build-time projection.
                if (EditorUtility.IsDirty(settings))
                    throw new InvalidOperationException("Save the quality settings before building.");
                source = ReadQualitySource();
                names = QualitySettings.names;
                editorLevel = QualitySettings.GetQualityLevel();
                if (editorLevel < 0 || editorLevel >= names.Length)
                    throw new InvalidDataException("Invalid current Editor quality level.");
                using (var serialized = new SerializedObject(settings))
                {
                    serialized.Update();
                    serializedLevel = QualityCurrentLevel(serialized).intValue;
                    if (serializedLevel < 0 || serializedLevel >= names.Length)
                        throw new InvalidDataException("Invalid serialized quality level.");
                    defaults = ReadQualityDefaults(serialized);
                }
            }

            public void Restore(bool persist)
            {
                if (settings != QualitySettingsObject() || !names.SequenceEqual(QualitySettings.names))
                    throw new InvalidDataException("The quality settings object or level names changed during the build.");
                QualitySettings.SetQualityLevel(editorLevel, true);
                using (var serialized = new SerializedObject(settings))
                {
                    serialized.Update();
                    var map = QualityDefaultMap(serialized);
                    // The original order and absent keys are part of the authored state.
                    map.arraySize = defaults.Length;
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        var pair = map.GetArrayElementAtIndex(i);
                        var key = pair.FindPropertyRelative("first");
                        var value = pair.FindPropertyRelative("second");
                        if (key == null || value == null || key.propertyType != SerializedPropertyType.String ||
                            value.propertyType != SerializedPropertyType.Integer)
                            throw new InvalidDataException("Unable to reconstruct the original quality default map.");
                        key.stringValue = defaults[i].Key;
                        value.intValue = defaults[i].Value;
                    }
                    QualityCurrentLevel(serialized).intValue = serializedLevel;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(settings);
                if (persist) SaveQualitySettingsOnly();
            }

            public void Verify(byte[] after)
            {
                if (settings != QualitySettingsObject() || !names.SequenceEqual(QualitySettings.names) ||
                    editorLevel != QualitySettings.GetQualityLevel() || EditorUtility.IsDirty(settings))
                    throw new InvalidDataException("Original Editor quality could not be restored.");
                using (var serialized = new SerializedObject(settings))
                {
                    serialized.Update();
                    if (QualityCurrentLevel(serialized).intValue != serializedLevel ||
                        !ReadQualityDefaults(serialized).SequenceEqual(defaults))
                        throw new InvalidDataException("Original serialized quality settings could not be restored.");
                }
                if (!source.SequenceEqual(after))
                    throw new InvalidDataException("QualitySettings source bytes changed; explicit recovery required.");
            }
        }

        private static void ThrowQualityFailures(Exception first, Exception second)
        {
            if (first != null && second != null)
                throw new AggregateException("Android quality build operation and restoration failed.", first, second);
            if (first != null || second != null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(first ?? second).Throw();
        }

        // The build uses protectUrp=true. Native Editor tests can exercise only the
        // real quality transaction without constructing a player or fabricating URP output.
        internal static void RunWithAndroidMediumQuality(Action operation, bool protectUrp)
        {
            if (operation == null) throw new ArgumentNullException(nameof(operation));
            if (File.Exists(QualityPending))
                throw new InvalidOperationException("Unfinished Android quality journal requires explicit recovery: " + QualityPending);
            RequireEmptyAndroidSigningPasswords();
            var snapshot = new AndroidQualitySnapshot();
            string journal = QualityJournalRoot + "/" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(journal);
            byte[] pendingBytes = System.Text.Encoding.UTF8.GetBytes(journal + "\n");
            WriteQualityEvidence(journal + "/before.asset", snapshot.source);
            WriteQualityEvidence(QualityPending, pendingBytes);
            Exception operationError = null, finalError = null;
            bool unsafePersistence = false;
            void BuildAndRestore()
            {
                Exception buildError = null, restoreError = null;
                bool projectionStarted = false;
                try
                {
                    // A change while the URP guard was preparing its journal is
                    // not ours. Refuse before touching that changed quality state.
                    snapshot.Verify(ReadQualitySource());
                    projectionStarted = true;
                    NormalizeAndroidMediumQuality();
                    VerifyAndroidMediumQuality();
                    operation();
                }
                catch (Exception error) { buildError = error; }
                if (buildError is QualityPersistenceFailure) unsafePersistence = true;
                if (projectionStarted)
                {
                    // An unsafe scoped save is never retried. Restore only the
                    // in-memory snapshot in that case and retain the journal.
                    try { snapshot.Restore(!unsafePersistence); }
                    catch (Exception error)
                    {
                        restoreError = error;
                        if (error is QualityPersistenceFailure) unsafePersistence = true;
                    }
                }
                ThrowQualityFailures(buildError, restoreError);
            }
            try
            {
                // Snapshot URP source before the temporary quality switch; restore
                // quality before the URP guard validates its generated projection.
                if (protectUrp) UrpBuildProjectionGuard.Run(BuildAndRestore);
                else BuildAndRestore();
            }
            catch (Exception error) { operationError = error; }
            try
            {
                // URP restoration/imports may touch quality state again. Verify
                // the entire source and the actual Editor singleton after both guards.
                byte[] after = ReadQualitySource();
                WriteQualityEvidence(journal + "/after.asset", after);
                snapshot.Verify(after);
                if (unsafePersistence)
                    throw new InvalidDataException("Scoped persistence proof was unsafe; retain the recovery journal.");
                if (!File.ReadAllBytes(journal + "/before.asset").SequenceEqual(snapshot.source) ||
                    !File.ReadAllBytes(journal + "/after.asset").SequenceEqual(after) ||
                    !File.ReadAllBytes(QualityPending).SequenceEqual(pendingBytes))
                    throw new InvalidDataException("Quality build evidence changed during the operation.");
                WriteQualityEvidence(journal + "/restored.txt", System.Text.Encoding.UTF8.GetBytes("verified\n"));
                File.Delete(QualityPending);
            }
            catch (Exception error)
            {
                // Unity owns this ProjectSettings singleton: do not overwrite its
                // loaded state's file blindly. Preserve before/after and block retry.
                finalError = new InvalidDataException("Android quality restoration failed; evidence: " + journal, error);
            }
            ThrowQualityFailures(operationError, finalError);
        }

        private static void NormalizeAndroidMediumQuality()
        {
            const string platform = "Android";
            const int medium = 2;
            if (QualitySettings.names.Length <= medium || QualitySettings.names[medium] != "Medium" ||
                Array.IndexOf(QualitySettings.GetActiveQualityLevelsForPlatform(platform), medium) < 0)
                throw new InvalidDataException("Android Medium quality level is not available.");

            // Set the current Editor level and the independent persistent platform default.
            QualitySettings.SetQualityLevel(medium, true);
            var settings = QualitySettingsObject();
            var before = new System.Collections.Generic.Dictionary<string, int>(StringComparer.Ordinal);
            using (var serialized = new SerializedObject(settings))
            {
                serialized.Update();
                var defaults = QualityDefaultMap(serialized);
                int found = -1;
                for (int i = 0; i < defaults.arraySize; i++)
                {
                    var pair = defaults.GetArrayElementAtIndex(i);
                    var key = pair.FindPropertyRelative("first");
                    var value = pair.FindPropertyRelative("second");
                    if (key == null || value == null || key.propertyType != SerializedPropertyType.String ||
                        value.propertyType != SerializedPropertyType.Integer || before.ContainsKey(key.stringValue))
                        throw new InvalidDataException("QualitySettings platform default pair is invalid or duplicated.");
                    before.Add(key.stringValue, value.intValue);
                    if (key.stringValue == platform) found = i;
                }
                if (found < 0)
                {
                    found = defaults.arraySize;
                    defaults.arraySize = found + 1;
                }
                var android = defaults.GetArrayElementAtIndex(found);
                var androidKey = android.FindPropertyRelative("first");
                var androidValue = android.FindPropertyRelative("second");
                if (androidKey == null || androidValue == null || androidKey.propertyType != SerializedPropertyType.String ||
                    androidValue.propertyType != SerializedPropertyType.Integer)
                    throw new InvalidDataException("Android quality default pair could not be created.");
                androidKey.stringValue = platform;
                androidValue.intValue = medium;
                QualityCurrentLevel(serialized).intValue = medium;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(settings);
            SaveQualitySettingsOnly();
            before[platform] = medium;
            using (var serialized = new SerializedObject(settings))
            {
                serialized.Update();
                var after = ReadQualityDefaults(serialized).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
                if (after.Count != before.Count) throw new InvalidDataException("Unexpected quality map size after save.");
                foreach (var pair in before)
                    if (!after.TryGetValue(pair.Key, out int value) || value != pair.Value)
                        throw new InvalidDataException("Unexpected quality map entry after save: " + pair.Key);
            }
            VerifyAndroidMediumQuality();
        }

        private static void VerifyAndroidMediumQuality()
        {
            const string platform = "Android";
            const int medium = 2;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var getter = typeof(QualitySettings).GetMethod("GetDefaultQualityForPlatform", flags, null,
                new[] { typeof(string) }, null);
            if (getter == null || getter.ReturnType != typeof(int))
                throw new InvalidDataException("QualitySettings platform default getter is unavailable.");
            int current = QualitySettings.GetQualityLevel();
            int actualDefault = (int)getter.Invoke(null, new object[] { platform });
            if (QualitySettings.names.Length <= medium || QualitySettings.names[medium] != "Medium" ||
                Array.IndexOf(QualitySettings.GetActiveQualityLevelsForPlatform(platform), medium) < 0 ||
                current != medium || actualDefault != medium)
                throw new InvalidDataException($"Android Medium build quality mismatch: current={current}, default={actualDefault}.");
            Debug.Log($"ARE_ANDROID_QUALITY platform=Android name=Medium current={current} default={actualDefault} active=true");
        }

        private static UnityEditor.Build.Reporting.BuildReport BuildPlayerPreservingUrpSources(string[] scenes, string output,
            BuildTarget target, BuildOptions options, Action<Action> signedOperation = null)
        {
            UnityEditor.Build.Reporting.BuildReport report = null;
            // Signed Android AAB only. Do not change other targets or APK smoke profiles.
            bool shippingAndroid = target == BuildTarget.Android && EditorUserBuildSettings.buildAppBundle &&
                output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
            Action build = () => report = BuildPipeline.BuildPlayer(scenes, output, target, options);
            if (signedOperation != null)
            {
                if (!shippingAndroid) throw new InvalidOperationException("Signing operation requires the canonical Android bundle.");
                Action actualBuild = build;
                build = () => signedOperation(actualBuild);
            }
            if (shippingAndroid) RunWithAndroidMediumQuality(build, true);
            else UrpBuildProjectionGuard.Run(build);
            return report;
        }

        // Fail closed: an emitted APK path alone does not prove that a build succeeded.
        /// <summary>Fail the batch build unless Unity reports a successful player build.</summary>
        private static void BuildReportGuard(UnityEditor.Build.Reporting.BuildReport report)
        {
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Android build failed: " + report.summary.result);
            Debug.Log("ARE ARPG Android build succeeded: " + report.summary.outputPath);
        }

        // In a licensed Unity CI runner: -batchmode -quit -executeMethod AreArpg.EditorTools.ArpgBuildTools.BuildAndroidApk
        // Google Play: ARE_ANDROID_SIGNING=<signing file outside the project> ... -executeMethod AreArpg.EditorTools.ArpgBuildTools.BuildAndroidAppBundle
    }

    // Exact one-path native save filter, inactive for every normal editor save.
    // Unity's callback must actually present the quality path exactly once.
    internal sealed class QualitySettingsSaveScope : AssetModificationProcessor
    {
        private const string QualityPath = "ProjectSettings/QualitySettings.asset";

        internal sealed class Observation
        {
            public int Calls, QualityReturned;
            public bool QualitySeen, SentinelSeen, Invalid;
        }
        private static Observation active;
        private static string activeExpectedExcludedPath;

        internal static Observation Save(string expectedExcludedPath)
        {
            if (active != null || expectedExcludedPath == QualityPath)
                throw new InvalidOperationException("Invalid or reentrant quality-only save.");
            if (!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                throw new InvalidOperationException("Android signing passwords must be empty outside the build operation.");
            var row = new Observation();
            activeExpectedExcludedPath = expectedExcludedPath;
            active = row;
            try
            {
                AssetDatabase.SaveAssets();
                if (row.Calls < 1 || !row.QualitySeen || row.QualityReturned != 1 || row.Invalid ||
                    (expectedExcludedPath != null && !row.SentinelSeen))
                    throw new InvalidDataException("Unity did not prove the exact quality-only save callback.");
                return row;
            }
            finally
            {
                active = null;
                activeExpectedExcludedPath = null;
                Debug.Log("ARE_ANDROID_QUALITY_PERSISTENCE callbackCalls=" + row.Calls +
                    " qualitySeen=" + row.QualitySeen + " qualityReturned=" + row.QualityReturned +
                    " invalid=" + row.Invalid);
            }
        }

        private static string[] OnWillSaveAssets(string[] paths)
        {
            if (active == null) return paths;
            active.Calls++;
            if (paths == null || !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) ||
                !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            {
                active.Invalid = true;
                return Array.Empty<string>();
            }
            if (activeExpectedExcludedPath != null)
                active.SentinelSeen |= Array.Exists(paths, p => p == activeExpectedExcludedPath);
            var allowed = Array.FindAll(paths, p => p == QualityPath);
            active.QualitySeen |= allowed.Length != 0;
            if (allowed.Length > 1 || Array.Exists(paths, string.IsNullOrEmpty) ||
                active.QualityReturned + allowed.Length > 1)
            {
                active.Invalid = true;
                return Array.Empty<string>();
            }
            active.QualityReturned += allowed.Length;
            return allowed;
        }
    }
}
#endif
