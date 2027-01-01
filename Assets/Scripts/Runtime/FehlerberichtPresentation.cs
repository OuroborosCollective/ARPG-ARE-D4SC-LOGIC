using System;
using System.Globalization;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Issue #337: catches Unity errors, exceptions and failed asserts into the <see cref="Fehlerbericht"/> and lets the player
    /// share the report from OPTIONEN through Android's own share sheet, copy it, or clear it. Nothing is sent by itself.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        /// <summary>Optional text asset the release build writes: "&lt;source sha&gt; / &lt;versionCode&gt;".</summary>
        public const string BuildStampResource = "ARE/BuildStamp";

        /// <summary>Tests replace the share sheet (there is none in the editor); returns whether sharing started.</summary>
        public static Func<string, bool> FehlerberichtShareOverride;

        private static bool _fehlerHooked;

        public Fehlerbericht Fehler => Fehlerbericht.Active ?? new Fehlerbericht(Application.persistentDataPath);

        /// <summary>Once per process: keep every error from now on, from any thread.</summary>
        private static void InstallFehlerbericht()
        {
            if (_fehlerHooked) return;
            if (Fehlerbericht.Active == null) new Fehlerbericht(Application.persistentDataPath);
            Application.logMessageReceivedThreaded += (condition, stack, type) => Fehlerbericht.Active?.Record(FehlerArtOf(type), condition, stack);
            _fehlerHooked = true;
            try { Fehlerbericht.Active.SetBuildIdentity(Application.version + " / " + CurrentBuildIdentity()); }
            catch (Exception) { } // A failed build-stamp read must not disable error collection.
        }

        public static FehlerArt FehlerArtOf(LogType type) =>
            type == LogType.Exception ? FehlerArt.Ausnahme : type == LogType.Error ? FehlerArt.Fehler : type == LogType.Assert ? FehlerArt.Pruefung : FehlerArt.Keiner;

        internal static string CurrentBuildIdentity()
        {
            var stamp = Resources.Load<TextAsset>(BuildStampResource);
            return BuildIdentity.Parse(stamp != null ? stamp.text : null, UiText.English ? "unknown" : "unbekannt");
        }

        public FehlerKontext CurrentFehlerKontext()
        {
            var k = new FehlerKontext
            {
                Version = Application.version,
                Build = CurrentBuildIdentity(),
                Geraet = SystemInfo.deviceModel,
                System = SystemInfo.operatingSystem,
                Grafik = SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")",
                SpeicherMb = SystemInfo.systemMemorySize,
                Neuro = _neuro != null ? _neuro.Snapshot() : "",
                Startup = StartupDiagnostics.Describe()
            };
            if (_game != null)
            {
                k.Gebiet = DisplayChapterName(_game);
                k.Akt = _game.Progression.EntryAct;
                try { k.WeltHash = _game.ComputeWorldHash().ToString("x16", CultureInfo.InvariantCulture); }
                catch (Exception) { k.WeltHash = "nicht lesbar"; }
            }
            return k;
        }

        public string FehlerberichtText() => Fehler.Build(CurrentFehlerKontext());

        /// <summary>The player's tap: opens the share sheet with the report as plain text.</summary>
        public void ShareFehlerbericht()
        {
            string text = FehlerberichtText();
            bool started = FehlerberichtShareOverride != null ? FehlerberichtShareOverride(text) : OpenShareSheet(text);
            if (!started) GUIUtility.systemCopyBuffer = text;
            SetMessage(() => started ? UiText.T("Fehlerbericht geöffnet: Wähle, womit du ihn senden willst.")
                : UiText.T("Teilen ging nicht. Der Fehlerbericht ist in der Zwischenablage."));
            if (MenuOpen) BuildMenu();
        }

        public void CopyFehlerbericht()
        {
            GUIUtility.systemCopyBuffer = FehlerberichtText();
            SetMessage(() => UiText.T("Fehlerbericht in die Zwischenablage kopiert."));
            if (MenuOpen) BuildMenu();
        }

        public void ClearFehlerbericht()
        {
            Fehler.Clear();
            SetMessage(() => UiText.T("Gespeicherte Fehler gelöscht."));
            if (MenuOpen) BuildMenu();
        }

        private static bool OpenShareSheet(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", "Ashen Crypt Fehlerbericht " + Application.version).Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, UiText.T("Fehlerbericht teilen")))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Fehlerbericht: share sheet failed: " + e.GetType().Name);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
