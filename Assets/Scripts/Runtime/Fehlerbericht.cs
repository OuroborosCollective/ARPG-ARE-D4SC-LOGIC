using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public enum FehlerArt { Keiner, Fehler, Ausnahme, Pruefung }

    /// <summary>One kept error. A repeat of the newest error only raises <see cref="Anzahl"/>.</summary>
    [Serializable]
    public sealed class FehlerEintrag
    {
        public string Wann = "";
        public string Art = "";
        public string Nachricht = "";
        public string Stack = "";
        // Legacy JSONL has no provenance: leave it unknown rather than
        // implicitly assigning the version of the report's current process.
        public string Build = "";
        public string Sitzung = "";
        public int Anzahl = 1;
    }

    /// <summary>What the report says about the game and the device; never the save game.</summary>
    public sealed class FehlerKontext
    {
        public string Version = "", Build = "", Geraet = "", System = "", Grafik = "", Gebiet = "", WeltHash = "", Neuro = "", Startup = "";
        public int SpeicherMb, Akt;
    }

    /// <summary>
    /// Issue #337 (owner 2026-12-14): the game keeps its newest errors and exceptions on the device and builds one report
    /// the player can share. Bounded ring, bounded local file (rewritten atomically, so it survives a crash or freeze),
    /// safe from any thread. Nothing leaves the device here; sharing is the player's own tap (see FehlerberichtPresentation).
    /// </summary>
    public sealed class Fehlerbericht
    {
        public const int RingSize = 50, MessageLimit = 600, StackLimit = 1500, ReportLimit = 48000;
        public const string FileName = "fehlerbericht.jsonl";

        public static Fehlerbericht Active { get; private set; }

        private readonly object _gate = new object();
        private readonly List<FehlerEintrag> _entries = new List<FehlerEintrag>(RingSize);
        private readonly string _file;
        private readonly string _session = Guid.NewGuid().ToString("N");
        private string _build = "";

        public Fehlerbericht(string folder)
        {
            _file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, FileName);
            Load();
            Active = this;
        }

        // Called on the main thread; never read Unity APIs from Record's log thread.
        public void SetBuildIdentity(string build)
        {
            lock (_gate) { _build = Cut(build, 120).Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '); }
        }

        public int Count { get { lock (_gate) return _entries.Count; } }

        /// <summary>A copy of the kept errors, oldest first.</summary>
        public IReadOnlyList<FehlerEintrag> Entries { get { lock (_gate) return _entries.ConvertAll(Copy); } }

        /// <summary>Keeps an error; returns false for anything that is not one. Safe from any thread.</summary>
        public bool Record(FehlerArt art, string message, string stack)
        {
            if (art == FehlerArt.Keiner) return false;
            message = Cut(message, MessageLimit);
            stack = Cut(stack, StackLimit);
            lock (_gate)
            {
                var last = _entries.Count > 0 ? _entries[_entries.Count - 1] : null;
                if (last != null && last.Nachricht == message && last.Stack == stack && last.Art == Name(art)
                    && last.Build == _build && last.Sitzung == _session)
                {
                    last.Anzahl++;
                    // An error repeated every frame must not rewrite the file every frame.
                    if ((last.Anzahl & (last.Anzahl - 1)) == 0) Save();
                    return true;
                }
                if (_entries.Count == RingSize) _entries.RemoveAt(0);
                _entries.Add(new FehlerEintrag
                {
                    Wann = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    Art = Name(art), Nachricht = message, Stack = stack, Build = _build, Sitzung = _session
                });
                Save();
            }
            return true;
        }

        public void Clear()
        {
            lock (_gate) { _entries.Clear(); Save(); }
        }

        /// <summary>The shareable text: header, newest errors first, the Neuro-Wächter snapshot; at most <see cref="ReportLimit"/> characters.</summary>
        public string Build(FehlerKontext k)
        {
            var head = new StringBuilder();
            head.Append("ASHEN CRYPT FEHLERBERICHT\n");
            head.Append("Erstellt: ").Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)).Append('\n');
            head.Append("Version: ").Append(k.Version).Append(" (Build ").Append(k.Build).Append(")\n");
            head.Append("Gerät: ").Append(k.Geraet).Append(" | ").Append(k.System).Append(" | ").Append(k.Grafik)
                .Append(" | Speicher ").Append(k.SpeicherMb.ToString(CultureInfo.InvariantCulture)).Append(" MB\n");
            head.Append("Ort: ").Append(k.Gebiet).Append(", Akt ").Append(k.Akt.ToString(CultureInfo.InvariantCulture))
                .Append(", Welt-Hash ").Append(k.WeltHash).Append('\n');
            if (!string.IsNullOrEmpty(k.Startup)) head.Append('\n').Append(Cut(k.Startup, 4096)).Append('\n');
            var entries = Entries;
            string tail = "\nNeuro-Wächter: " + (k.Neuro ?? "") + "\n";
            if (entries.Count == 0) return head.Append("\nKeine Fehler gespeichert.\n").Append(tail).ToString();
            head.Append("\nFehler (").Append(entries.Count.ToString(CultureInfo.InvariantCulture)).Append(", neueste zuerst):\n");
            var body = new StringBuilder();
            int budget = ReportLimit - head.Length - tail.Length - 64;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                string block = "\n[" + (entries.Count - i).ToString(CultureInfo.InvariantCulture) + "] " + e.Wann + "  " + e.Art +
                               (e.Anzahl > 1 ? " ×" + e.Anzahl.ToString(CultureInfo.InvariantCulture) : "") +
                               "  [Build: " + (string.IsNullOrEmpty(e.Build)
                                   ? (string.IsNullOrEmpty(e.Sitzung) ? "unbekannt (Altbestand)" : "unbekannt (nicht erfasst)")
                                   : e.Build) + "]\n" + e.Nachricht + "\n" +
                               (string.IsNullOrEmpty(e.Stack) ? "" : e.Stack + "\n");
                if (body.Length + block.Length > budget) { body.Append("\n… ").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(" ältere Fehler gekürzt\n"); break; }
                body.Append(block);
            }
            return head.Append(body).Append(tail).ToString();
        }

        private void Load()
        {
            if (_file == null || !File.Exists(_file)) return;
            try
            {
                foreach (string line in File.ReadAllLines(_file, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    FehlerEintrag e;
                    try { e = JsonUtility.FromJson<FehlerEintrag>(line); }
                    catch (ArgumentException) { continue; }
                    if (e == null || string.IsNullOrEmpty(e.Art)) continue;
                    e.Nachricht = Cut(e.Nachricht, MessageLimit); e.Stack = Cut(e.Stack, StackLimit); e.Anzahl = Math.Max(1, e.Anzahl);
                    e.Build = Cut(e.Build, 120).Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
                    e.Sitzung = Cut(e.Sitzung, 32);
                    if (_entries.Count == RingSize) _entries.RemoveAt(0);
                    _entries.Add(e);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Called under the gate. Temp file beside the real one, then replace: a crash never leaves half a file.</summary>
        private void Save()
        {
            if (_file == null) return;
            string temp = _file + ".tmp";
            try
            {
                var b = new StringBuilder();
                foreach (var e in _entries) b.Append(JsonUtility.ToJson(e)).Append('\n');
                File.WriteAllText(temp, b.ToString(), new UTF8Encoding(false));
                if (File.Exists(_file)) File.Replace(temp, _file, null);
                else File.Move(temp, _file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static FehlerEintrag Copy(FehlerEintrag e) =>
            new FehlerEintrag { Wann = e.Wann, Art = e.Art, Nachricht = e.Nachricht, Stack = e.Stack, Anzahl = e.Anzahl, Build = e.Build, Sitzung = e.Sitzung };

        private static string Name(FehlerArt art) => art == FehlerArt.Ausnahme ? "Ausnahme" : art == FehlerArt.Pruefung ? "Prüfung" : "Fehler";

        private static string Cut(string text, int limit)
        {
            text = text ?? "";
            return text.Length <= limit ? text : text.Substring(0, limit - 1) + "…";
        }
    }
}
