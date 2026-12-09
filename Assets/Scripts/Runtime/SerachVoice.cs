using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Serach's recorded voice (owner choice 2026-12-09: the TTS voice Charon, one file per sentence). The recordings are
    /// private game content in Resources/ARE/Voice/Serach with an index of "clip TAB sentence" lines, written by
    /// Tools/Audio/serach_voice_index.py. A page is spoken only when every sentence on it has a recording, in the page's
    /// own order, so a half-recorded page stays silent until its missing sentences arrive. Presentation only.
    /// </summary>
    public static class SerachVoice
    {
        public const string Folder = "ARE/Voice/Serach/";
        public const string IndexResource = Folder + "serach-voice-index";

        private static List<KeyValuePair<string, string>> _index;
        private static readonly Dictionary<string, AudioClip> Loaded = new Dictionary<string, AudioClip>();

        /// <summary>Sentences and their clips, one "clip TAB sentence" per line; malformed lines are ignored.</summary>
        public static List<KeyValuePair<string, string>> ParseIndex(string text)
        {
            var index = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(text)) return index;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length - 1) continue;
                index.Add(new KeyValuePair<string, string>(Normalize(line.Substring(tab + 1)), line.Substring(0, tab)));
            }
            return index;
        }

        /// <summary>
        /// The clips that speak this page, in order, or none. From the start of the page the longest recorded sentence
        /// that fits there is taken, word boundary required; any text without a recording leaves the whole page silent.
        /// </summary>
        public static string[] Plan(string page, IList<KeyValuePair<string, string>> index)
        {
            string text = Normalize(page);
            if (text.Length == 0 || index == null || index.Count == 0) return new string[0];
            var sentences = new string[index.Count];
            for (int i = 0; i < index.Count; i++) sentences[i] = Normalize(index[i].Key);
            var clips = new List<string>();
            int at = 0;
            while (at < text.Length)
            {
                if (text[at] == ' ') { at++; continue; }
                int best = -1, bestLength = 0;
                for (int i = 0; i < index.Count; i++)
                {
                    string sentence = sentences[i];
                    int length = sentence.Length;
                    if (length <= bestLength || at + length > text.Length) continue;
                    if (string.CompareOrdinal(text, at, sentence, 0, length) != 0) continue;
                    if (at + length < text.Length && text[at + length] != ' ') continue;
                    best = i; bestLength = length;
                }
                if (best < 0) return new string[0];
                clips.Add(index[best].Value);
                at += bestLength;
            }
            return clips.ToArray();
        }

        /// <summary>Runs of whitespace (paragraph breaks, line breaks) count as one space; the ends are trimmed.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var result = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { space = result.Length > 0; continue; }
                if (space) { result.Append(' '); space = false; }
                result.Append(c);
            }
            return result.ToString();
        }

        /// <summary>How long the recordings of a page take, with a breath between sentences.</summary>
        public static float Duration(IList<AudioClip> clips)
        {
            if (clips == null || clips.Count == 0) return 0f;
            float seconds = AshenAtmosphere.SentencePause * (clips.Count - 1);
            foreach (var clip in clips) if (clip != null) seconds += clip.length;
            return seconds;
        }

        /// <summary>How long a bark stays: its reading time, and never shorter than its spoken recording.</summary>
        public static float BarkSeconds(string text, IList<AudioClip> clips)
        {
            float reading = Mathf.Max(4f, (text ?? "").Length / 12f);
            float spoken = Duration(clips);
            return spoken > 0f ? Mathf.Max(reading, spoken + BarkTail) : reading;
        }

        /// <summary>The bark stays this long after its last spoken word.</summary>
        public const float BarkTail = .5f;

        /// <summary>The loaded recordings for a page; empty without private recordings or with any sentence missing.</summary>
        public static AudioClip[] Clips(string page)
        {
            if (_index == null)
            {
                var asset = Resources.Load<TextAsset>(IndexResource);
                _index = ParseIndex(asset != null ? asset.text : null);
            }
            string[] names = Plan(page, _index);
            var clips = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                if (!Loaded.TryGetValue(names[i], out var clip) || clip == null)
                    Loaded[names[i]] = clip = Resources.Load<AudioClip>(Folder + names[i]);
                if (clip == null) return new AudioClip[0];
                clips[i] = clip;
            }
            return clips;
        }
    }
}
