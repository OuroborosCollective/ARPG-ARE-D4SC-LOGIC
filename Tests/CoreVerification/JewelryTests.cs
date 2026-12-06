using System;
using System.Linq;
using AreArpg.Core;

internal static class JewelryTests
{
    public static void Run(Action<bool, string> require)
    {
        // A real cleared crypt creates its next world from a freshly loaded progression.
        var start = new ArenaSimulation(0xA11CEUL);
        start.Progression.EnableJewelryDrops();
        foreach (var monster in start.Monsters) { monster.Xmm = 1000; monster.Zmm = 0; monster.Health = 1; }
        require(start.ActivateSkill(3).Kills == 3, "jewelry-travel-real-kills");
        while (start.GroundLoot.Count > 0) require(start.TryCollectLoot(), "jewelry-travel-pickup");
        var next = start.TryAdvanceCrypt();
        require(next != null, "jewelry-travel-world-created");
        bool won = false;
        for (int i = 0; i < 200 && !won; i++)
        {
            next.Progression.RecordKill();
            if (JewelryItem.Roll(73, next.Progression.LootOrdinal) != null)
                won = next.Progression.AwardJewelry(73);
        }
        require(won, "jewelry-remains-enabled-after-crypt-travel");

        var a = new CharacterProgression();
        var b = new CharacterProgression();
        b.EnableJewelryDrops();
        for (int i = 0; i < 200; i++)
        {
            a.RecordKill();
            b.RecordKill();
            bool expected = JewelryItem.Roll(73, b.LootOrdinal) != null;
            require(!a.AwardJewelry(73), "jewelry-opt-in-only");
            require(b.AwardJewelry(73) == expected && !b.AwardJewelry(73), "jewelry-replay-and-no-duplicate");
        }
        var ring = b.Jewelry.First(i => i.IsRing);
        var necklace = b.Jewelry.First(i => !i.IsRing);
        require(b.ToggleJewelry(ring.Ordinal) && b.ToggleJewelry(necklace.Ordinal), "jewelry-two-independent-slots");
        require(b.GearBonus(ring.Affix) == ring.BonusBp + (ring.Affix == necklace.Affix ? necklace.BonusBp : 0), "jewelry-contributes-equipped-affixes");
        var token = b.SaveString();
        require(CharacterProgression.TryLoad(token, out var restored) && restored.SaveString() == token &&
            restored.EquippedRing?.ModelKey == ring.ModelKey && restored.EquippedRing.BonusBp == ring.BonusBp &&
            restored.EquippedNecklace?.Ordinal == necklace.Ordinal, "jewelry-checkpoint-preserves-model-stats-and-equipment");
        require(a.Jewelry.Count == 0 && !a.HasSections, "jewelry-does-not-migrate-old-saves");
    }
}
