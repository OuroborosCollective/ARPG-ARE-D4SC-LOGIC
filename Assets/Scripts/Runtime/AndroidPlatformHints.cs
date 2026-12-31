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

        // Apply before loading AshenEntry or its runtime scenery. Doing this in Awake or on
        // a low-memory warning would re-upload already loaded textures synchronously.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void ConfigureAndroidStartupTextureBudget()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int memoryMb = SystemInfo.systemMemorySize;
            int configured = QualitySettings.globalTextureMipmapLimit;
            int target = AndroidStartupTextureBudget.RequiredMipLimit(memoryMb, configured);
            if (target != configured)
                QualitySettings.globalTextureMipmapLimit = target;
            Debug.Log("Ashen Crypt: startup texture mip limit " + QualitySettings.globalTextureMipmapLimit +
                " (configured " + configured + ", memory " + memoryMb + " MB)");
#endif
        }

        private void ApplyAndroidHints()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try
            {
                AndroidGame.Automatic.SetGameState(AndroidGameState.GamePlayInterruptible);
                ApplyAndroidGameMode();
                ApplyWorldRenderScale();
            }
            catch (Exception error) { Debug.LogWarning("Ashen Crypt: Android hints unavailable: " + error.Message); }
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

        /// <summary>Render scale for the 3D world on a screen of this size: 1 up to the budget, the budget's pixels above it.</summary>
        public static float WorldRenderScaleFor(int width, int height)
        {
            long pixels = (long)Math.Max(1, width) * Math.Max(1, height);
            if (pixels <= WorldPixelBudget) return 1f;
            return Math.Max(MinimumWorldRenderScale, (float)Math.Sqrt((double)WorldPixelBudget / pixels));
        }


        /// <summary>True when a window of this size needs another scale than the one applied (Android split screen).</summary>
        public static bool WorldScaleIsStale(float applied, int width, int height) =>
            Math.Abs(WorldRenderScaleFor(width, height) - applied) > .001f;

        /// <summary>Android only: the pipeline asset is changed in the player, never in the editor's project.</summary>
        private void ApplyWorldRenderScale()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            float scale = WorldRenderScaleFor(Screen.width, Screen.height);
            if (Mathf.Abs(urp.renderScale - scale) > .001f) urp.renderScale = scale;
            Debug.Log("Ashen Crypt: world render scale " + scale.ToString("0.000") + " for " + Screen.width + "x" + Screen.height);
        }


        /// <summary>Android only: a resized window (split screen) gets its own world scale (review of #432).</summary>
        private void RescaleWorldIfResized()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp &&
                WorldScaleIsStale(urp.renderScale, Screen.width, Screen.height))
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
