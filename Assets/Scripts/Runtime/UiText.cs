using System;
using System.Collections.Generic;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Player-facing text in German or English (owner decision 2026-12-23: full English presentation,
    /// proper names stay German). The German text is the key; the
    /// English line comes from Resources/UiText.en.txt ("German<TAB>English", \n for a line break).
    /// Presentation only: the Core never sees the language, so saves, ticks and hashes stay identical.
    /// </summary>
    public static class UiText
    {
        public const string PrefKey = "ashen.language";
        private static Dictionary<string, string> _english;
        private static Dictionary<string, string> _spokenEnglish;
        [ThreadStatic] private static bool? _renderEnglish;
        private static int _mode = -1; // -1 not read yet, 0 German, 1 English

        /// <summary>True when the player chose English, or on a phone whose system language is not German.
        /// The editor and the test runner always start German and never store the choice, so a language
        /// tried out in the editor cannot leak into the German PlayMode tests.</summary>
        public static bool English
        {
            get
            {
                if (_renderEnglish.HasValue) return _renderEnglish.Value;
                if (_mode < 0 && Application.isEditor) _mode = 0;
                if (_mode < 0)
                {
                    string stored = PlayerPrefs.GetString(PrefKey, "");
                    if (stored == "en") _mode = 1;
                    else if (stored == "de") _mode = 0;
                    else _mode = Application.isMobilePlatform && Application.systemLanguage != SystemLanguage.German ? 1 : 0;
                }
                return _mode == 1;
            }
        }

        /// <summary>Evaluate a pure presentation in a specific language without changing the saved selection.</summary>
        public static TResult RenderInLanguage<TResult>(bool english, Func<TResult> render)
        {
            if (render == null) throw new ArgumentNullException(nameof(render));
            var previous = _renderEnglish;
            _renderEnglish = english;
            try { return render(); }
            finally { _renderEnglish = previous; }
        }

        /// <summary>Switches the language. remember=false changes it for this session only (tests).</summary>
        public static void SetEnglish(bool english, bool remember = true)
        {
            _mode = english ? 1 : 0;
            if (!remember || Application.isEditor) return;
            PlayerPrefs.SetString(PrefKey, english ? "en" : "de");
            PlayerPrefs.Save();
        }

        /// <summary>The text in the current language; German text without an English line stays German.</summary>
        public static string T(string german)
        {
            if (string.IsNullOrEmpty(german) || !English) return german;
            return Table.TryGetValue(german, out var english) ? english : german;
        }

        /// <summary>Translate display-only dialogue after the authoring system has flattened paragraph breaks.
        /// The unmodified German line remains available for voice, quest keys and evidence.</summary>
        public static string Dialogue(string canonical)
        {
            if (string.IsNullOrEmpty(canonical) || !English) return canonical;
            if (Table.TryGetValue(canonical, out var direct)) return direct;
            if (_spokenEnglish == null)
            {
                _spokenEnglish = new Dictionary<string, string>(StringComparer.Ordinal);
                var ambiguous = new HashSet<string>(StringComparer.Ordinal);
                foreach (var pair in Table)
                {
                    if (!pair.Key.Contains("\n\n")) continue;
                    string flattened = pair.Key.Replace("\n\n", " ");
                    string english = pair.Value.Replace("\n\n", " ");
                    if (_spokenEnglish.TryGetValue(flattened, out var previous) && previous != english)
                        ambiguous.Add(flattened);
                    else
                        _spokenEnglish[flattened] = english;
                }
                foreach (string key in ambiguous) _spokenEnglish.Remove(key);
            }
            return _spokenEnglish.TryGetValue(canonical, out var flattenedEnglish) ? flattenedEnglish : canonical;
        }

        /// <summary>"KLINGE" -> "Klinge", "BLADE" -> "Blade": a button label as a sheet row name.</summary>
        public static string TitleCase(string label) =>
            string.IsNullOrEmpty(label) ? label : label.Substring(0, 1) + label.Substring(1).ToLowerInvariant();

        // Play mode without a domain reload keeps statics: every play session starts from the stored choice again.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlay() => _mode = -1;

        /// <summary>The English line for a German key, or null (for tests and tools).</summary>
        public static string EnglishFor(string german) =>
            german != null && Table.TryGetValue(german, out var english) ? english : null;

        public static IReadOnlyDictionary<string, string> Table
        {
            get
            {
                if (_english == null)
                {
                    var asset = Resources.Load<TextAsset>("UiText.en");
                    _english = Parse(asset != null ? asset.text : "");
                }
                return _english;
            }
        }

        /// <summary>Parses "German&lt;TAB&gt;English" lines; # starts a comment, \n stands for a line break.
        /// A duplicate German key keeps its first line.</summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length - 1) continue;
                string german = line.Substring(0, tab).Replace("\\n", "\n");
                string english = line.Substring(tab + 1).Replace("\\n", "\n");
                if (!table.ContainsKey(german)) table.Add(german, english);
            }
            return table;
        }
    }
}
