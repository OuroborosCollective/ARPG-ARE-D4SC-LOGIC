using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AreArpg.Core;

/// <summary>
/// #204 package A follow-up: world-hash revision 2. Every AC22 section is part of the canonical simulation hash,
/// in ordinal name order, with its name and value. A world without any section keeps the historical golden hash;
/// only once a section exists does the revision marker and the section set join the hash.
/// </summary>
internal static class WorldHashRevisionTests
{
    private const ulong LegacyGoldenHash = 778990259245021324UL;
    private const ulong Revision = 2UL;

    public static void Run(Action<bool, string> check)
    {
        WorldsWithoutSectionsKeepTheLegacyGoldenHash(check);
        RealStateAndDirectSectionsChangeTheWorldHash(check);
        EverySectionInTheSaveIsHashed(check);
        SectionInsertionOrderDoesNotMatter(check);
        SectionNameAndValueAreDistinctInputs(check);
        Utf8SectionValuesAreBound(check);
        SectionedWorldRoundTripsWithTheSameHash(check);
    }

    private static void WorldsWithoutSectionsKeepTheLegacyGoldenHash(Action<bool, string> check)
    {
        var plain = new ArenaSimulation(123);
        check(!plain.Progression.HasSections && plain.ComputeWorldHash() == LegacyGoldenHash,
            "world-hash-revision-2-legacy-without-sections-keeps-golden");
    }

    private static void RealStateAndDirectSectionsChangeTheWorldHash(Action<bool, string> check)
    {
        var plain = new ArenaSimulation(4242);
        check(!plain.Progression.HasSections, "world-hash-revision-2-probe-starts-without-sections");
        ulong plainHash = plain.ComputeWorldHash();

        var craft = new ArenaSimulation(4242);
        craft.Progression.Crafting.AddMaterial(MaterialKind.Holz, 3);
        ulong threeLogs = craft.ComputeWorldHash();
        check(craft.Progression.TryGetSection("crafting", out _) && threeLogs != plainHash,
            "world-hash-revision-2-binds-crafting-state");
        craft.Progression.Crafting.AddMaterial(MaterialKind.Holz, 1);
        check(craft.ComputeWorldHash() != threeLogs, "world-hash-revision-2-binds-the-crafting-value");

        var direct = new ArenaSimulation(4242);
        direct.Progression.SetSection("mansion-candle.v1", "received");
        check(direct.ComputeWorldHash() != plainHash, "world-hash-revision-2-binds-a-direct-section");
    }

    /// <summary>
    /// The save container is the canonical section list. Parse it independently, hash the parsed pairs with the
    /// documented revision-2 algorithm, and demand that the production hash matches every one of them.
    /// </summary>
    private static void EverySectionInTheSaveIsHashed(Action<bool, string> check)
    {
        var world = new ArenaSimulation(4242);
        var p = world.Progression;
        p.Crafting.AddMaterial(MaterialKind.Holz, 3);
        p.SetSection("mansion-candle.v1", "received");
        p.SetSection("mansion-guest-book.v1", "Eintrag");
        p.SetSection("mansion-traveler.v1", "Gast");
        p.SetSection("wildwood-watch.v1", "watched");
        p.SetSection("serach.quest", "1");
        p.SetSection("serach.person", "1");
        p.SetSection("serach.flame", "1");
        p.SetSection("serach.warmth", "1");
        p.SetSection("serach.chapel", "1");
        p.SetSection("lantern", "1;1");
        p.SetSection("flask", "1");
        p.SetSection("chronicle.v1", "1");

        string saved = p.SaveString();
        SortedDictionary<string, string> sections = SectionsOf(saved);
        check(sections.Count == 12 && sections.ContainsKey("crafting") && sections.ContainsKey("lantern") &&
            sections.ContainsKey("serach.flame") && sections.ContainsKey("chronicle.v1"),
            "world-hash-revision-2-save-carries-the-canonical-section-set");
        check(p.WorldHashSections() == ExpectedSectionHash(sections),
            "world-hash-revision-2-hashes-every-section-in-the-save");
        check(p.SaveString() == saved, "world-hash-revision-2-hashing-does-not-rewrite-the-save");
    }

    private static SortedDictionary<string, string> SectionsOf(string saved)
    {
        string[] fields = saved.Split('|');
        int count = int.Parse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture);
        var sections = new SortedDictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string entry = fields[4 + i];
            int equals = entry.IndexOf('=');
            sections[entry.Substring(0, equals)] = Encoding.UTF8.GetString(Convert.FromBase64String(entry.Substring(equals + 1)));
        }
        return sections;
    }

    /// <summary>Independent reference implementation of the documented revision-2 section hash.</summary>
    private static ulong ExpectedSectionHash(SortedDictionary<string, string> sections)
    {
        ulong hash = 14695981039346656037UL;
        MixNumber(ref hash, Revision);
        MixNumber(ref hash, (ulong)sections.Count);
        foreach (var pair in sections)
        {
            MixText(ref hash, pair.Key);
            MixText(ref hash, pair.Value);
        }
        return hash;
    }

    private static void MixText(ref ulong hash, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        MixNumber(ref hash, (ulong)bytes.Length);
        unchecked
        {
            foreach (byte value in bytes)
            {
                hash ^= value;
                hash *= 1099511628211UL;
            }
        }
    }

    private static void MixNumber(ref ulong hash, ulong number)
    {
        unchecked
        {
            for (int i = 0; i < 8; i++)
            {
                hash ^= (byte)(number >> (i * 8));
                hash *= 1099511628211UL;
            }
        }
    }

    private static void SectionInsertionOrderDoesNotMatter(Action<bool, string> check)
    {
        var first = new ArenaSimulation(4242);
        first.Progression.SetSection("z.probe", "2");
        first.Progression.SetSection("a.probe", "1");

        var second = new ArenaSimulation(4242);
        second.Progression.SetSection("a.probe", "1");
        second.Progression.SetSection("z.probe", "2");

        check(first.ComputeWorldHash() == second.ComputeWorldHash(),
            "world-hash-revision-2-uses-ordinal-section-order");
    }

    private static void SectionNameAndValueAreDistinctInputs(Action<bool, string> check)
    {
        var first = new ArenaSimulation(4242);
        first.Progression.SetSection("probe.a", "1");
        var second = new ArenaSimulation(4242);
        second.Progression.SetSection("probe.b", "1");
        var third = new ArenaSimulation(4242);
        third.Progression.SetSection("probe.a", "2");

        check(first.ComputeWorldHash() != second.ComputeWorldHash(),
            "world-hash-revision-2-binds-the-section-name");
        check(first.ComputeWorldHash() != third.ComputeWorldHash(),
            "world-hash-revision-2-binds-the-section-value");
        check(second.ComputeWorldHash() != third.ComputeWorldHash(),
            "world-hash-revision-2-name-and-value-are-not-interchangeable");
    }

    private static void Utf8SectionValuesAreBound(Action<bool, string> check)
    {
        var ascii = new ArenaSimulation(4242);
        ascii.Progression.SetSection("probe", "ae");
        var umlaut = new ArenaSimulation(4242);
        umlaut.Progression.SetSection("probe", "ä");

        check(ascii.ComputeWorldHash() != umlaut.ComputeWorldHash(),
            "world-hash-revision-2-binds-utf8-section-values");
    }

    private static void SectionedWorldRoundTripsWithTheSameHash(Action<bool, string> check)
    {
        var world = new ArenaSimulation(4242);
        world.Progression.SetSection("mansion-candle.v1", "received");
        ulong before = world.ComputeWorldHash();
        string saved = world.Progression.SaveString();
        check(CharacterProgression.TryLoad(saved, out var loaded) && loaded.SaveString() == saved,
            "world-hash-revision-2-sectioned-save-round-trips");
        var replay = new ArenaSimulation(4242, loaded);
        check(replay.ComputeWorldHash() == before,
            "world-hash-revision-2-sectioned-world-keeps-its-hash-after-load");
    }
}
