using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Android-only diagnostics. No permissions, no upload, no save mutation.
    internal static class StartupDiagnostics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static StartupJournal _journal;
        private static string _exits = "";
        private static bool _attempted, _exitAttempted;
        private static long _started;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeforeScene() => Begin();

        internal static void Begin()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_attempted) return;
            _attempted = true;
            try
            {
                _started = StartupJournal.Now();
                using (var process = new AndroidJavaClass("android.os.Process"))
                    _journal = new StartupJournal(Application.persistentDataPath, process.CallStatic<int>("myPid"),
                        Application.version + " / Build unbekannt", _started);
                // The first marker is durable before even loading the build stamp.
                _journal.SetBuild(Application.version + " / " + ArenaRuntime.CurrentBuildIdentity());
            }
            catch (Exception)
            {
                _exits = "Android-Prozesshistorie nicht verfügbar.\n";
            }
#endif
        }

        internal static void Mark(StartupStage stage)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _journal?.Mark(stage, StartupJournal.Now()); } catch (Exception) { }
#endif
        }

        internal static void LowMemory()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _journal?.LowMemory(StartupJournal.Now()); } catch (Exception) { }
#endif
        }

        internal static IEnumerator EndOfFirstFrame()
        {
            yield return new WaitForEndOfFrame();
            Mark(StartupStage.FirstFrameEnded);
        }

        internal static string Describe()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // Only the player's existing report action queries Android. This keeps
            // Binder/Java calls out of the critical startup path.
            if (!_exitAttempted)
            {
                _exitAttempted = true;
                ReadExitHistory(_started > 0 ? _started : StartupJournal.Now());
            }
            return (_journal?.Describe() ?? "Startphasen nicht verfügbar.\n") + _exits;
#else
            return "";
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void ReadExitHistory(long started)
        {
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (version.GetStatic<int>("SDK_INT") < 30)
                    {
                        _exits = "Android-Prozesshistorie erst ab API 30.\n";
                        return;
                    }
                }
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) { _exits = "Android-Prozesshistorie: keine Activity.\n"; return; }
                    string package = activity.Call<string>("getPackageName");
                    if (string.IsNullOrEmpty(package) || package != Application.identifier) return;
                    using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "activity"))
                    using (var history = manager.Call<AndroidJavaObject>("getHistoricalProcessExitReasons", package, 0, 8))
                    {
                        var b = new StringBuilder("Android-Prozesshistorie (eigener Hauptprozess; Journal-Build nur nach PID/Zeitfenster zugeordnet, kein OS-Buildnachweis; letzte Speicherprobe, nicht exakter Verbrauch beim Ende):\n");
                        int count = Math.Min(8, history.Call<int>("size"));
                        var pids = new List<int>(count);
                        var times = new List<long>(count);
                        var details = new List<string>(count);
                        for (int i = 0; i < count; i++)
                        {
                            using (var record = history.Call<AndroidJavaObject>("get", i))
                            {
                                if (record == null || record.Call<string>("getProcessName") != package) continue;
                                long time = record.Call<long>("getTimestamp");
                                if (time <= 0 || time >= started) continue;
                                int pid = record.Call<int>("getPid");
                                pids.Add(pid);
                                times.Add(time);
                                details.Add(new StringBuilder()
                                    .Append(" reason=").Append(record.Call<int>("getReason"))
                                    .Append(" status=").Append(record.Call<int>("getStatus"))
                                    .Append(" importance=").Append(record.Call<int>("getImportance"))
                                    .Append(" PSS_kB=").Append(record.Call<long>("getPss"))
                                    .Append(" RSS_kB=").Append(record.Call<long>("getRss")).ToString());
                            }
                        }
                        for (int i = 0; i < pids.Count && i < 4; i++)
                            b.Append(StartupJournal.Utc(times[i])).Append(" PID ").Append(pids[i])
                             .Append(" zugeordneter Journal-Build=").Append(_journal?.BuildForExit(pids[i], times[i], pids, times) ?? "unbekannt")
                             .Append(details[i]).Append('\n');
                        if (pids.Count == 0) b.Append("Keine passenden Prozessenden gefunden.\n");
                        _exits = b.ToString();
                    }
                }
            }
            catch (Exception) { _exits = "Android-Prozesshistorie nicht verfügbar.\n"; }
        }
#endif
    }
}
