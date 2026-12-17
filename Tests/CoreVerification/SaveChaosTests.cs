using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AreArpg.Core;

/// <summary>
/// Chaos engineering for checkpoints (open beta, 2026-12-16). Real checkpoints are taken from every chapter start while
/// the chapter sweep plays it, then damaged on purpose in two ways:
/// <list type="bullet">
/// <item>deep: one field somewhere inside the nested records (also inside base64 sections) is cut, flipped, blown up,
/// doubled or emptied, and every checksum on the way out is computed anew, so the parsers meet the damage and not only
/// the checksums (what a faulty writer or an old app version could leave behind);</item>
/// <item>raw: the stored text is cut, flipped or padded without new checksums (what storage damage leaves behind).</item>
/// </list>
/// A damaged checkpoint may be refused. It must never throw: the app reads it at start, and an exception there kept a
/// player out of the game before. A checkpoint that is accepted must open and play like any other, and read back.
/// </summary>
internal static class SaveChaosTests
{
    private const int SweepTicks = 480, TakeEvery = 160, DeepPerSave = 12, RawPerSave = 6, PlayTicks = 40;
    private static readonly string[] Blown = { "-1", "0", "2147483647", "-2147483648", "9223372036854775807", "99999999999999999999", "" };
    private const string Noise = "0123456789,-;:=xX ";

    internal static void Run(Action<bool, string> check, JourneyMapCatalog maps)
    {
        var saves = Collect(maps);
        var failures = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Fail(string rule, string detail) { if (!failures.ContainsKey(rule)) failures[rule] = detail; }
        ulong state = 0x9E3779B97F4A7C15UL;
        int Next(int n) { state ^= state << 13; state ^= state >> 7; state ^= state << 17; return (int)((state >> 33) % (ulong)n); }
        int deep = 0, raw = 0, deepChanged = 0, accepted = 0, opened = 0, played = 0;

        foreach (var (where, save) in saves)
        {
            for (int k = 0; k < RawPerSave; k++)
            {
                raw++;
                Load(Raw(save, Next), where + " raw " + k, "raw");
            }
            for (int k = 0; k < DeepPerSave; k++)
            {
                deep++;
                string damaged;
                try { damaged = Deep(save, Next, 0); }
                catch (Exception e) { Fail("save-chaos-test-damage-itself", where + " " + Describe(e)); continue; }
                if (damaged == save) continue;
                deepChanged++;
                Load(damaged, where + " deep " + k, "deep");
            }
        }

        void Load(string damaged, string label, string kind)
        {
            CharacterProgression loaded;
            bool ok;
            try { ok = CharacterProgression.TryLoad(damaged, maps, out loaded); }
            catch (Exception e) { Fail("save-chaos-" + kind + "-load-never-throws", label + " " + Describe(e)); return; }
            if (!ok) return;
            accepted++;
            try
            {
                string again = loaded.SaveString();
                if (!CharacterProgression.TryLoad(again, maps, out var reread) || reread.StableHash != loaded.StableHash)
                    Fail("save-chaos-accepted-checkpoint-reads-back", label);
            }
            catch (Exception e) { Fail("save-chaos-accepted-checkpoint-writes-without-exception", label + " " + Describe(e)); return; }
            ArenaSimulation w;
            try { w = ChapterSweepTests.Open(damaged, 4242, maps); }
            catch (Exception e) { Fail("save-chaos-accepted-checkpoint-opens-without-exception", label + " " + Describe(e)); return; }
            if (w == null) return;
            opened++;
            try
            {
                for (int tick = 0; tick < PlayTicks && !w.GameOver; tick++)
                {
                    w.SetMoveInput((Next(3) - 1) * 10000, (Next(3) - 1) * 10000);
                    int act = Next(10);
                    if (act < 3) w.ActivateSkill(Next(4));
                    else if (act == 3) w.StartDodge(10000, 0);
                    w.Step();
                }
                played++;
            }
            catch (Exception e) { Fail("save-chaos-accepted-world-plays-without-exception", label + " area '" + w.ChapterName + "' " + Describe(e)); }
        }

        foreach (var f in failures) Console.WriteLine("SAVE-CHAOS-FINDING " + f.Key + " | " + f.Value);
        Console.WriteLine("SAVE-CHAOS saves " + saves.Count + " deep " + deep + " (changed " + deepChanged + ") raw " + raw +
                          " accepted " + accepted + " opened " + opened + " played " + played);
        foreach (string rule in new[]
                 {
                     "save-chaos-test-damage-itself", "save-chaos-raw-load-never-throws", "save-chaos-deep-load-never-throws",
                     "save-chaos-accepted-checkpoint-reads-back", "save-chaos-accepted-checkpoint-writes-without-exception",
                     "save-chaos-accepted-checkpoint-opens-without-exception", "save-chaos-accepted-world-plays-without-exception",
                 })
            check(!failures.ContainsKey(rule), rule);
        check(saves.Count >= 24 && saves.Select(s => s.Where.Split(' ')[0]).Distinct().Count() >= 10 && deepChanged > 300 && raw > 200,
            "save-chaos-really-damaged-checkpoints-of-every-chapter");
    }

    /// <summary>Checkpoints of every chapter start, as the sweep's player reaches them.</summary>
    private static List<(string Where, string Save)> Collect(JourneyMapCatalog maps)
    {
        var saves = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var start in ChapterSweepTests.Starts(maps))
        {
            CharacterProgression fixture = start.Make();
            fixture.UseCombatV2();
            fixture.Crafting.RefillFlaskAtRest();
            string first = fixture.SaveString();
            if (seen.Add(first)) saves.Add((start.Name + " start", first));
            ChapterSweepTests.Sweep(start.Name, first, 4242, maps, new ChapterSweepTests.Report(), SweepTicks, (tick, w) =>
            {
                if (tick == 0 || tick % TakeEvery != 0) return;
                string save = w.Progression.SaveString();
                if (seen.Add(save)) saves.Add((start.Name + " tick " + tick + " in '" + w.ChapterName + "'", save));
            });
        }
        return saves;
    }

    /// <summary>Damage one field somewhere inside the nested records and compute every checksum on the way out anew.</summary>
    private static string Deep(string token, Func<int, int> next, int depth)
    {
        string[] f = token.Split('|');
        bool summed = f.Length >= 3 && IsSum(f[f.Length - 1]) && f[f.Length - 1] == Sum(string.Join("|", f, 0, f.Length - 1));
        int last = summed ? f.Length - 2 : f.Length - 1;
        if (last < 1) return Leaf(token, next);
        // Prefer fields that hold nested text (base64 records or name=base64 sections): that is where most parsers live.
        var nested = new List<int>();
        for (int i = 1; i <= last; i++) if (Nested(f[i], out _, out _)) nested.Add(i);
        int pick = depth < 4 && nested.Count > 0 && next(3) != 0 ? nested[next(nested.Count)] : 1 + next(last);
        if (Nested(f[pick], out string prefix, out string inner) && depth < 4 && next(4) != 0)
            f[pick] = prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(Deep(inner, next, depth + 1)));
        else
            f[pick] = Leaf(f[pick], next);
        if (summed) f[f.Length - 1] = Sum(string.Join("|", f, 0, f.Length - 1));
        return string.Join("|", f);
    }

    /// <summary>A field that is canonical base64 of UTF-8 text, optionally after a section name and '='.</summary>
    private static bool Nested(string field, out string prefix, out string inner)
    {
        prefix = ""; inner = null;
        string body = field;
        int eq = field.IndexOf('=');
        if (eq > 0 && eq < field.Length - 1 && field.Substring(0, eq).All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-'))
        { prefix = field.Substring(0, eq + 1); body = field.Substring(eq + 1); }
        if (body.Length < 8 || body.Length % 4 != 0) return false;
        try
        {
            byte[] bytes = Convert.FromBase64String(body);
            if (Convert.ToBase64String(bytes) != body) return false;
            inner = new UTF8Encoding(false, true).GetString(bytes);
            return inner.Length > 0 && inner.All(c => c >= ' ' && c < 127);
        }
        catch (FormatException) { return false; }
        catch (DecoderFallbackException) { return false; }
    }

    private static string Leaf(string value, Func<int, int> next)
    {
        switch (next(6))
        {
            case 0: return value.Length == 0 ? "x" : value.Substring(0, next(value.Length));
            case 1:
                if (value.Length == 0) return Noise[next(Noise.Length)].ToString();
                int at = next(value.Length);
                return value.Substring(0, at) + Noise[next(Noise.Length)] + value.Substring(at + 1);
            case 2:
            {
                // Replace one run of digits (a number) by an extreme one.
                var runs = new List<(int, int)>();
                for (int i = 0; i < value.Length; i++)
                    if (char.IsDigit(value[i]) && (i == 0 || !char.IsDigit(value[i - 1])))
                    { int j = i; while (j < value.Length && char.IsDigit(value[j])) j++; runs.Add((i, j - i)); }
                if (runs.Count == 0) return Blown[next(Blown.Length)];
                var (start, length) = runs[next(runs.Count)];
                return value.Substring(0, start) + Blown[next(Blown.Length)] + value.Substring(start + length);
            }
            case 3: return value + (value.Contains(',') ? "," : "") + value;
            case 4:
            {
                // Drop one comma- or semicolon-separated item.
                char sep = value.Contains(';') ? ';' : ',';
                var items = value.Split(sep).ToList();
                if (items.Count < 2) return "";
                items.RemoveAt(next(items.Count));
                return string.Join(sep.ToString(), items);
            }
            default: return "";
        }
    }

    private static string Raw(string save, Func<int, int> next)
    {
        switch (next(4))
        {
            case 0: return save.Substring(0, next(save.Length));
            case 1:
            {
                var chars = save.ToCharArray();
                for (int i = 1 + next(3); i > 0; i--) chars[next(chars.Length)] = (char)(32 + next(95));
                return new string(chars);
            }
            case 2: return save + new string('A', 1 + next(64));
            default: return save.Replace('|', next(2) == 0 ? ';' : ',');
        }
    }

    private static bool IsSum(string field) => field.Length == 16 && field.All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'));
    private static string Sum(string body) => LootCatalog.HashText(body).ToString("X16", CultureInfo.InvariantCulture);
    private static string Describe(Exception e) => e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim();
}
