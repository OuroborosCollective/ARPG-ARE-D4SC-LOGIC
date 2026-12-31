using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AreArpg.UnityClient
{
    // Diagnostic only: this never enters simulation, save slots, or network transport.
    public enum StartupStage
    {
        BeforeSceneLoad, AwakeStarted, SaveAndCoreReady, BuildWorldStarted,
        ChapterSceneryStarted, ChapterSceneryReady, ExteriorApproachesStarted,
        GateVillageStarted, GateVillageReady, CourtBendStarted, CourtBendReady,
        ExteriorApproachesReady, BuildWorldReady, SkyStarted, SkyReady,
        HorizonStarted, HorizonReady, PostProcessStarted, PostProcessReady,
        ResumeWorldStarted, ResumeWorldReady, AwakeReady, FirstFrameEnded
    }

    public sealed class StartupJournal
    {
        public const string FileName = "startup-diagnostics-v1.tsv";
        public const int Limit = 6;
        private const int MaxFile = 4096;
        private readonly string _file;
        private readonly List<Row> _rows = new List<Row>(Limit);
        private readonly Row _current;
        private bool _written;

        private sealed class Row
        {
            public int Pid, LowMemory;
            public long Started, Updated;
            public string Build;
            public StartupStage Stage;
        }

        public StartupJournal(string folder, int pid, string build, long now)
        {
            _file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, FileName);
            Load(now);
            _current = new Row { Pid = pid, Started = now, Updated = now, Build = CleanBuild(build), Stage = StartupStage.BeforeSceneLoad };
            _rows.Add(_current);
            if (_rows.Count > Limit) _rows.RemoveAt(0);
            Save();
        }

        public static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public void SetBuild(string build)
        {
            _current.Build = CleanBuild(build);
            Save();
        }

        public void Mark(StartupStage stage, long now)
        {
            if (_current.Stage == StartupStage.FirstFrameEnded) return;
            _current.Stage = stage;
            _current.Updated = Math.Max(_current.Updated, now);
            Save();
        }

        public void LowMemory(long now)
        {
            if (_current.LowMemory == int.MaxValue) return;
            _current.LowMemory++;
            _current.Updated = Math.Max(_current.Updated, now);
            // Bound synchronous writes under memory pressure.
            if ((_current.LowMemory & (_current.LowMemory - 1)) == 0) Save();
        }

        // Best-effort correlation, not an OS build identity. An unmarked
        // process can exist between journal starts. Reject visible ambiguity
        // (multiple process exits in one PID/window) and clock reversals.
        public string BuildForExit(int pid, long timestamp, IReadOnlyList<int> observedPids = null,
            IReadOnlyList<long> observedTimestamps = null)
        {
            if ((observedPids == null) != (observedTimestamps == null) ||
                (observedPids != null && observedPids.Count != observedTimestamps.Count)) return "unbekannt";
            for (int i = _rows.Count - 2; i >= 0; i--)
            {
                var row = _rows[i];
                long next = _rows[i + 1].Started;
                if (row.Pid != pid || row.Updated > timestamp || timestamp >= next) continue;
                if (observedPids != null)
                {
                    int matches = 0;
                    bool requested = false;
                    for (int j = 0; j < observedPids.Count; j++)
                        if (observedPids[j] == pid && observedTimestamps[j] >= row.Started && observedTimestamps[j] < next)
                        {
                            matches++;
                            requested |= observedTimestamps[j] == timestamp;
                        }
                    if (matches != 1 || !requested) return "unbekannt";
                }
                return row.Build;
            }
            return "unbekannt";
        }

        public string Describe()
        {
            var b = new StringBuilder("Startphasen (letzte erreichte Markierung, keine Absturzursache):\n");
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                var r = _rows[i];
                b.Append(i == _rows.Count - 1 ? "Aktuell " : "Vorher ")
                 .Append("Build ").Append(r.Build).Append(" PID ").Append(r.Pid)
                 .Append(" Beginn ").Append(Utc(r.Started)).Append(" zuletzt ").Append(Utc(r.Updated))
                 .Append(" ").Append(r.Stage).Append(" LowMemory-Warnungen=").Append(r.LowMemory).Append('\n');
            }
            if (!_written) b.Append("Letzte Startmarkierung nicht dauerhaft gespeichert.\n");
            return b.ToString();
        }

        public static string Utc(long ms)
        {
            if (ms < 0 || ms > 253402300799999L) return "unbekannt";
            return DateTimeOffset.FromUnixTimeMilliseconds(ms).ToString("yyyy-MM-dd HH:mm:ss.fff 'UTC'", CultureInfo.InvariantCulture);
        }

        private static string CleanBuild(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "unbekannt";
            var b = new StringBuilder();
            foreach (char c in s)
            {
                if (b.Length >= 96) break;
                b.Append(c == '\t' || c == '\r' || c == '\n' || char.IsControl(c) ? ' ' : c);
            }
            return b.ToString();
        }

        private void Load(long now)
        {
            if (_file == null) return;
            try
            {
                if (!File.Exists(_file) || new FileInfo(_file).Length > MaxFile) return;
                using (var stream = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length > MaxFile) return;
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            var v = line.Split('\t');
                            if (v.Length != 7 || v[0] != "S1" ||
                                !int.TryParse(v[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) ||
                                !long.TryParse(v[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long start) ||
                                !long.TryParse(v[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long updated) ||
                                !Enum.TryParse(v[5], out StartupStage stage) || !Enum.IsDefined(typeof(StartupStage), stage) ||
                                !int.TryParse(v[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int low) ||
                                pid <= 0 || start < 0 || updated < start || updated > now || low < 0) continue;
                            if (_rows.Count > 0 && start <= _rows[_rows.Count - 1].Started) continue;
                            _rows.Add(new Row { Pid = pid, Started = start, Updated = updated, Build = CleanBuild(v[4]), Stage = stage, LowMemory = low });
                            if (_rows.Count >= Limit) _rows.RemoveAt(0);
                        }
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private void Save()
        {
            _written = false;
            if (_file == null) return;
            try
            {
                // Commit beside the previous file and replace it atomically; ignore
                // any uncommitted temp on recovery. Flush only this tiny diagnostic.
                string temp = _file + ".tmp";
                using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (var w = new StreamWriter(f, new UTF8Encoding(false), 1024, true))
                    {
                        foreach (var r in _rows)
                            w.WriteLine(string.Join("\t", "S1", r.Pid.ToString(CultureInfo.InvariantCulture),
                                r.Started.ToString(CultureInfo.InvariantCulture), r.Updated.ToString(CultureInfo.InvariantCulture),
                                r.Build, r.Stage.ToString(), r.LowMemory.ToString(CultureInfo.InvariantCulture)));
                    }
                    f.Flush(true);
                }
                if (File.Exists(_file)) File.Replace(temp, _file, null);
                else File.Move(temp, _file);
                _written = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException) { }
        }
    }
}
