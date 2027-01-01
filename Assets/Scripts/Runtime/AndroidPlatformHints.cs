using System;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        /// <summary>
        /// Owner link 2026-11-26 (Unity 6000.6, optimization for Android). Three hints for the operating system, on Android
        /// only:
        /// - the game says once that it is gameplay that may be interrupted (game state hinting, Android 13+), on top of the
        ///   loading hints Unity gives by itself;
        /// - in the tablet's battery game mode the game runs at <see cref="BatteryFrameRate"/> frames a second instead of 60;
        /// - "fully drawn" is reported on the first frame the wanderer can play, not when the first scene starts loading
        ///   (the game builds its world and hero after that), so Android times and prioritises the real start.
        /// </summary>
        public const int BatteryFrameRate = 30;
        private bool _fullyDrawnReported;
        private static AndroidGraphicsMode _activeAndroidGraphicsMode;

        // Select the existing Unity quality level before loading AshenEntry, then apply the
        // memory floor: SetQualityLevel may restore the preset's texture settings.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void ConfigureAndroidStartupTextureBudget()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int memoryMb = SystemInfo.systemMemorySize;
            AndroidGraphicsMode requested = ReadAndroidGraphicsPreference();
            int selected = AndroidGraphicsSettings.StartupQualityIndex(QualitySettings.names, requested, memoryMb);
            if (selected >= 0 && selected != QualitySettings.GetQualityLevel())
            {
                try { QualitySettings.SetQualityLevel(selected, true); }
                catch (Exception error) { Debug.LogWarning("Ashen Crypt: startup quality unavailable: " + error.Message); }
            }
            _activeAndroidGraphicsMode = AndroidGraphicsSettings.ModeAt(QualitySettings.names, QualitySettings.GetQualityLevel());
            var active = _activeAndroidGraphicsMode;
            int configured = QualitySettings.globalTextureMipmapLimit;
            int target = AndroidGraphicsSettings.StartupMipLimit(requested, active, memoryMb, configured);
            if (target != configured)
                QualitySettings.globalTextureMipmapLimit = target;
            Debug.Log("Ashen Crypt: startup graphics requested " + requested + ", active " + active +
                ", mip limit " + QualitySettings.globalTextureMipmapLimit + " (configured " + configured +
                ", memory " + memoryMb + " MB)");
#endif
        }

        private static bool GraphicsPreferenceKeyAllowed(string key) => Application.isEditor
            ? !string.IsNullOrEmpty(key) && key.StartsWith("QA_", StringComparison.Ordinal)
            : Application.platform == RuntimePlatform.Android && key == AndroidGraphicsSettings.PreferenceKey;

        private static AndroidGraphicsMode ReadAndroidGraphicsPreference(string key = AndroidGraphicsSettings.PreferenceKey)
        {
            if (!GraphicsPreferenceKeyAllowed(key)) return AndroidGraphicsMode.Auto;
            try { return AndroidGraphicsSettings.Parse(PlayerPrefs.GetInt(key, 0)); }
            catch (PlayerPrefsException) { return AndroidGraphicsMode.Auto; }
        }

        private static AndroidGraphicsMode ActiveAndroidGraphicsMode() => _activeAndroidGraphicsMode;

        // Settings change only the next launch, never re-upload already loaded textures in the live world.
        private static bool StoreAndroidGraphicsPreference(AndroidGraphicsMode mode, string key = AndroidGraphicsSettings.PreferenceKey)
        {
            if (!GraphicsPreferenceKeyAllowed(key) || mode != AndroidGraphicsSettings.Parse((int)mode) ||
                (mode != AndroidGraphicsMode.Auto && AndroidGraphicsSettings.FindQualityIndex(QualitySettings.names, mode) < 0))
                return false;
            bool had = false, previousKnown = false;
            int previous = 0;
            try
            {
                had = PlayerPrefs.HasKey(key);
                previous = PlayerPrefs.GetInt(key, 0);
                previousKnown = true;
                PlayerPrefs.SetInt(key, (int)mode);
                PlayerPrefs.Save();
                return PlayerPrefs.GetInt(key, -1) == (int)mode;
            }
            catch (PlayerPrefsException)
            {
                // A failed preference save must not pretend the selection was persisted.
                try { if (previousKnown) { if (had) PlayerPrefs.SetInt(key, previous); else PlayerPrefs.DeleteKey(key); } }
                catch (PlayerPrefsException) { }
                return false;
            }
        }

        private void ApplyAndroidHints()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try
            {
                AndroidGame.Automatic.SetGameState(AndroidGameState.GamePlayInterruptible);
                ApplyAndroidGameMode();
            }
            catch (Exception error) { Debug.LogWarning("Ashen Crypt: Android hints unavailable: " + error.Message); }
            try { ApplyWorldRenderScale(); }
            catch (Exception error) { Debug.LogWarning("Ashen Crypt: Android render budget unavailable: " + error.Message); }
        }

        /// <summary>The player may change the game mode while the game is paused: it is read again on every return.</summary>
        private void ApplyAndroidGameMode()
        {
            Application.targetFrameRate = AndroidGame.GameMode == AndroidGameMode.Battery ? BatteryFrameRate : 60;
        }


        /// <summary>
        /// Open beta, 2026-12-16 (owner's option A of 2026-12-15): the 3D world is drawn with at most the target tablet's
        /// pixels (Galaxy Tab A9, 1340 × 800) and stretched to the screen; overlay HUD and menus are not scaled and stay
        /// sharp. Phones and tablets with the same weak chips often have two to five times the pixels.
        /// </summary>
        public const long WorldPixelBudget = 1340L * 800L;
        public const float MinimumWorldRenderScale = .4f;

        /// <summary>Screen budget and active profile compose; Auto here preserves the prior screen-only scale.</summary>
        public static float WorldRenderScaleFor(int width, int height, AndroidGraphicsMode mode = AndroidGraphicsMode.Auto)
        {
            long pixels = (long)Math.Max(1, width) * Math.Max(1, height);
            float screenScale = pixels <= WorldPixelBudget ? 1f : (float)Math.Sqrt((double)WorldPixelBudget / pixels);
            return Math.Max(MinimumWorldRenderScale, screenScale * AndroidGraphicsSettings.PixelScale(mode));
        }


        /// <summary>True when a window of this size needs another scale than the one applied (Android split screen).</summary>
        public static bool WorldScaleIsStale(float applied, int width, int height, AndroidGraphicsMode mode = AndroidGraphicsMode.Auto) =>
            Math.Abs(WorldRenderScaleFor(width, height, mode) - applied) > .001f;

        /// <summary>Android only: the pipeline asset is changed in the player, never in the editor's project.</summary>
        private void ApplyWorldRenderScale()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            var active = ActiveAndroidGraphicsMode();
            float scale = WorldRenderScaleFor(Screen.width, Screen.height, active);
            if (Mathf.Abs(urp.renderScale - scale) > .001f) urp.renderScale = scale;
            float shadows = AndroidGraphicsSettings.ShadowDistance(active);
            if (shadows >= 0f && Mathf.Abs(urp.shadowDistance - shadows) > .001f) urp.shadowDistance = shadows;
            Debug.Log("Ashen Crypt: world render scale " + scale.ToString("0.000") + " for " + Screen.width + "x" + Screen.height);
        }


        /// <summary>Android only: a resized window (split screen) gets its own world scale (review of #432).</summary>
        private void RescaleWorldIfResized()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp &&
                WorldScaleIsStale(urp.renderScale, Screen.width, Screen.height, ActiveAndroidGraphicsMode()))
                ApplyWorldRenderScale();
        }


        /// <summary>How often Android warned about low memory in this session (the error report and tests read it).</summary>
        internal int LowMemoryWarnings { get; private set; }

        /// <summary>
        /// Open beta, 2026-12-16: Android warns before it ends a starving app. The progress is written at once, so a kill
        /// right after the warning loses nothing, and assets nothing uses any more are released.
        /// </summary>
        private void OnLowMemory()
        {
            LowMemoryWarnings++;
            // Preserve the warning before save/unload can themselves be interrupted.
            StartupDiagnostics.LowMemory();
            SaveCharacter();
            Resources.UnloadUnusedAssets();
            Debug.LogWarning("Ashen Crypt: low memory warning " + LowMemoryWarnings + ": progress saved, unused assets released.");
        }

        private void ReapplyAndroidGameMode()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try { ApplyAndroidGameMode(); }
            catch (Exception error) { Debug.LogWarning("Ashen Crypt: Android game mode unavailable: " + error.Message); }
        }

        private void ReportFullyDrawnWhenPlayable()
        {
            if (_fullyDrawnReported || _game == null || _hero == null) return;
            _fullyDrawnReported = true;
            if (Application.platform != RuntimePlatform.Android) return;
            try { DiagnosticsReporting.CallReportFullyDrawn(); }
            catch (Exception error) { Debug.LogWarning("Ashen Crypt: report fully drawn failed: " + error.Message); }
        }
    }
}
