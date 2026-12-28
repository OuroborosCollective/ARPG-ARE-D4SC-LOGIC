using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AreArpg.UnityClient
{
    public enum NeuroZustand { Ok, Warnung, Fehler }

    /// <summary>One check node: its state, the evidence that led there and its last message.</summary>
    public sealed class NeuroKnoten
    {
        public string Id { get; internal set; }
        public NeuroZustand Zustand { get; internal set; }
        public int Evidenz { get; internal set; }
        public string Nachricht { get; internal set; } = "";
        // Keep Nachricht for the diagnostic history (#881). Only the live
        // message belongs in the current node of a player's report.
        public string AktuelleNachricht { get; internal set; } = "";
        public int Meldungen { get; internal set; }
    }

    public struct NeuroEreignis
    {
        public double Zeit;
        public string Knoten;
        public NeuroZustand Zustand;
        public string Nachricht;
    }

    /// <summary>
    /// The Neuro-Wächter (owner decision of 9 December 2026): check nodes in the game runtime. Each node turns its signals into a
    /// state by evidence with hysteresis: bad observations add evidence, good ones take it away; a node warns at
    /// <see cref="WarnEvidence"/>, fails at <see cref="FailEvidence"/> and is cleared only when the evidence is back at zero.
    /// Every change of state is an event: kept in a ring of <see cref="RingSize"/> and appended to a local file under the
    /// app's data folder (bounded, never sent anywhere). <see cref="Snapshot"/> answers a query in one JSON line; in the editor
    /// and test builds it is read directly (script eval on <see cref="Active"/>). Presentation only: the Core is never touched.
    /// Plain C#, so the rules are tested without a scene.
    /// </summary>
    public sealed class NeuroWaechter
    {
        public const string Spielstand = "spielstand", Anzeige = "anzeige", Bildbudget = "bildbudget", Kunst = "kunst", Region = "region";
        public const int WarnEvidence = 8, FailEvidence = 24, RingSize = 128, FrameWindow = 120, SnapshotEvents = 16;
        public const string FileName = "neuro-waechter.jsonl";
        public const long FileLimitBytes = 256 * 1024;
        /// <summary>Managed and native memory the game should stay under on a phone.</summary>
        public const long MemoryLimitBytes = 1536L << 20;
        /// <summary>A frame slower than this counts as slow; more than a tenth of slow frames in the window is bad evidence.</summary>
        public const float SlowFrameSeconds = .05f;
        /// <summary>The hero may trail the Core by interpolation between ticks; beyond this he is out of place.</summary>
        public const float PresentationToleranceMetres = 2.5f;

        public static NeuroWaechter Active { get; private set; }

        private readonly Dictionary<string, NeuroKnoten> _nodes = new Dictionary<string, NeuroKnoten>(StringComparer.Ordinal);
        private readonly List<NeuroEreignis> _events = new List<NeuroEreignis>(RingSize);
        private readonly float[] _frames = new float[FrameWindow];
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly string _file;
        private int _frameCount, _frameIndex, _slowFrames;

        // A healthy observation needs no text. Remember only the most recent
        // value per diagnostic so a sustained warning does not format every frame.
        private long _lastMemoryMiB;
        private int _lastSlowCount;
        private float _lastDistance;
        private string _memoryMessage, _slowMessage, _distanceMessage;

        public IReadOnlyList<NeuroEreignis> Events => _events;
        public int EventCount { get; private set; }

        public NeuroWaechter(string folder)
        {
            foreach (string id in new[] { Spielstand, Anzeige, Bildbudget, Kunst, Region }) _nodes[id] = new NeuroKnoten { Id = id };
            _file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, FileName);
            Active = this;
        }

        public NeuroKnoten Node(string id) => _nodes[id];

        /// <summary>One observation for a node: bad adds evidence, good takes it away.</summary>
        public void Evidence(string id, bool good, string message)
        {
            var node = _nodes[id];
            node.Evidenz = good ? Math.Max(0, node.Evidenz - 1) : Math.Min(FailEvidence, node.Evidenz + 1);
            var next = node.Zustand;
            if (node.Evidenz == 0) next = NeuroZustand.Ok;
            else if (node.Evidenz >= FailEvidence) next = NeuroZustand.Fehler;
            else if (node.Evidenz >= WarnEvidence && node.Zustand == NeuroZustand.Ok) next = NeuroZustand.Warnung;
            if (!good && !string.IsNullOrEmpty(message)) node.Nachricht = message;
            node.AktuelleNachricht = node.Evidenz == 0 ? "" : node.Nachricht;
            Change(node, next, next == NeuroZustand.Ok ? "wieder in Ordnung" : node.Nachricht);
        }

        /// <summary>A direct finding (a check with a definite answer): the node takes this state at once.</summary>
        public void Report(string id, NeuroZustand state, string message)
        {
            var node = _nodes[id];
            node.Evidenz = state == NeuroZustand.Ok ? 0 : state == NeuroZustand.Warnung ? WarnEvidence : FailEvidence;
            node.Nachricht = message ?? "";
            node.AktuelleNachricht = node.Nachricht;
            Change(node, state, node.Nachricht);
        }

        /// <summary>Reads a checkpoint back with the given check; an unreadable one (or a crashing check) is a failure.</summary>
        public void CheckSaveNow(string saved, Func<string, bool> readsBack)
        {
            bool ok;
            try { ok = readsBack != null && readsBack(saved); }
            catch (Exception) { ok = false; }
            Report(Spielstand, ok ? NeuroZustand.Ok : NeuroZustand.Fehler, ok ? "Spielstand liest sich zurück" : "Spielstand liest sich nicht zurück");
        }

        /// <summary>One frame: its duration (unscaled seconds) and the memory in use.</summary>
        public void ObserveFrame(float seconds, long allocatedBytes)
        {
            if (_frameCount == FrameWindow && _frames[_frameIndex] > SlowFrameSeconds) _slowFrames--;
            _frames[_frameIndex] = seconds;
            if (seconds > SlowFrameSeconds) _slowFrames++;
            _frameIndex = (_frameIndex + 1) % FrameWindow;
            if (_frameCount < FrameWindow) _frameCount++;
            bool memory = allocatedBytes > MemoryLimitBytes;
            bool slow = _frameCount == FrameWindow && _slowFrames * 10 > FrameWindow;
            if (memory)
            {
                long used = allocatedBytes >> 20;
                if (_memoryMessage == null || _lastMemoryMiB != used)
                {
                    _memoryMessage = "Speicher über " + (MemoryLimitBytes >> 20) + " MB: " + used + " MB";
                    _lastMemoryMiB = used;
                }
                Evidence(Bildbudget, false, _memoryMessage);
            }
            else if (slow)
            {
                if (_slowMessage == null || _lastSlowCount != _slowFrames)
                {
                    _slowMessage = "Langsame Bilder: " + _slowFrames + " von " + FrameWindow + " über " + (int)(SlowFrameSeconds * 1000) + " ms";
                    _lastSlowCount = _slowFrames;
                }
                Evidence(Bildbudget, false, _slowMessage);
            }
            else Evidence(Bildbudget, true, null);
        }

        /// <summary>The hero on screen against the Core's position (metres).</summary>
        public void ObservePresentation(float coreX, float coreZ, float heroX, float heroZ)
        {
            float dx = heroX - coreX, dz = heroZ - coreZ;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (distance <= PresentationToleranceMetres)
            {
                Evidence(Anzeige, true, null);
                return;
            }
            if (_distanceMessage == null || !_lastDistance.Equals(distance))
            {
                // Compare exactly what the player sees, even near a rounding boundary.
                const string prefix = "Held ", suffix = " m neben seiner Core-Position";
                Span<char> digits = stackalloc char[48];
                if (!distance.TryFormat(digits, out int n, "0.0", CultureInfo.InvariantCulture))
                    _distanceMessage = prefix + distance.ToString("0.0", CultureInfo.InvariantCulture) + suffix;
                else if (_distanceMessage == null || _distanceMessage.Length != prefix.Length + n + suffix.Length ||
                         !_distanceMessage.AsSpan(prefix.Length, n).SequenceEqual(digits.Slice(0, n)))
                    _distanceMessage = prefix + new string(digits.Slice(0, n)) + suffix;
                _lastDistance = distance;
            }
            Evidence(Anzeige, false, _distanceMessage);
        }

        private void Change(NeuroKnoten node, NeuroZustand next, string message)
        {
            if (next == node.Zustand) return;
            node.Zustand = next; node.Meldungen++;
            var e = new NeuroEreignis { Zeit = _clock.Elapsed.TotalSeconds, Knoten = node.Id, Zustand = next, Nachricht = message ?? "" };
            if (_events.Count == RingSize) _events.RemoveAt(0);
            _events.Add(e);
            EventCount++;
            Append(e);
        }

        private void Append(NeuroEreignis e)
        {
            if (_file == null) return;
            try
            {
                File.AppendAllText(_file, EventJson(e) + "\n", Utf8);
                var info = new FileInfo(_file);
                if (info.Length > FileLimitBytes)
                {
                    // Keep the newest half: whole lines from the end.
                    var lines = File.ReadAllLines(_file, Utf8);
                    var kept = new List<string>(); long size = 0;
                    for (int i = lines.Length - 1; i >= 0 && size + lines[i].Length + 1 <= FileLimitBytes / 2; i--) { kept.Add(lines[i]); size += Utf8.GetByteCount(lines[i]) + 1; }
                    kept.Reverse();
                    File.WriteAllText(_file, string.Join("\n", kept) + "\n", Utf8);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>All nodes and the newest events in one JSON line.</summary>
        public string Snapshot()
        {
            var b = new StringBuilder("{\"knoten\":{");
            bool first = true;
            foreach (string id in new[] { Spielstand, Anzeige, Bildbudget, Kunst, Region })
            {
                var n = _nodes[id];
                if (!first) b.Append(','); first = false;
                b.Append('"').Append(id).Append("\":{\"zustand\":\"").Append(Name(n.Zustand)).Append("\",\"evidenz\":").Append(n.Evidenz.ToString(CultureInfo.InvariantCulture))
                 .Append(",\"meldungen\":").Append(n.Meldungen.ToString(CultureInfo.InvariantCulture)).Append(",\"nachricht\":").Append(Quote(n.AktuelleNachricht)).Append('}');
            }
            b.Append("},\"ereignisse\":[");
            for (int i = Math.Max(0, _events.Count - SnapshotEvents); i < _events.Count; i++)
            {
                if (i > Math.Max(0, _events.Count - SnapshotEvents)) b.Append(',');
                b.Append(EventJson(_events[i]));
            }
            return b.Append("]}").ToString();
        }

        private static string EventJson(NeuroEreignis e) =>
            "{\"t\":" + e.Zeit.ToString("0.000", CultureInfo.InvariantCulture) + ",\"knoten\":" + Quote(e.Knoten) + ",\"zustand\":\"" + Name(e.Zustand) + "\",\"nachricht\":" + Quote(e.Nachricht) + "}";

        private static string Name(NeuroZustand state) => state == NeuroZustand.Ok ? "ok" : state == NeuroZustand.Warnung ? "warnung" : "fehler";

        private static string Quote(string text)
        {
            var b = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
