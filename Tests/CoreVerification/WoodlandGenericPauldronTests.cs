using System;
using System.Linq;
using AreArpg.Core;
using AreArpg.TestFixtures;

/// <summary>Ordinary generic inventory is not field-pauldron entitlement in either historical sixteen-creature family.</summary>
internal static class WoodlandGenericPauldronTests
{
    public static void Run(Action<bool, string> check)
    {
        int cases = 0;
        foreach (string originalId in new[] { "legacy-forest", "main-forest" })
        foreach (int revision in new[] { 1, 2 })
        foreach (bool foreign in new[] { false, true })
        foreach (int enemyId in Enumerable.Range(216, 8))
        {
            var fixture = WoodlandGenericPauldronFixture.Create(originalId, revision, foreign, enemyId);
            string id = fixture.Id;
            check(LootItem.TryRead(fixture.ReceiptToken, out var receipt) && receipt.Flags == 0 &&
                receipt.CatalogRevision == revision && receipt.SourceEnemyId == enemyId && receipt.EnemyKind == 1 &&
                receipt.KillOrdinal == fixture.ReceiptOrdinal && fixture.ReceiptOrdinal >= fixture.FirstOrdinal,
                "woodland-generic-receipt-canonical-" + id);
            check(!foreign || fixture.ExpandedSourceIsKnight, "woodland-generic-foreign-source-would-be-a-real-expanded-knight-" + id);
            check(CharacterProgression.TryLoad(fixture.InventorySave, out var p), "woodland-generic-ordinary-inventory-loads-" + id);
            if (p == null) continue;
            check(p.SaveString() == fixture.InventorySave &&
                WoodlandCollisionFixtureContract.WoodlandToken(p.SaveString()) == fixture.OriginalWoodlandToken &&
                p.Woodland.LayoutRevision == fixture.LayoutRevision && p.Woodland.Monsters.Length == 16 && !p.Woodland.Expanded &&
                p.Items.Count(i => i.StableHash == fixture.ReceiptHash) == 1 &&
                p.Equipment.Active && !p.Equipment.FieldPauldronOwned && !p.Equipment.FieldPauldronEquipped,
                "woodland-generic-ordinary-inventory-preserves-family-and-no-award-" + id);
            check((fixture.SourceSeed != p.Woodland.Seed) == foreign &&
                WoodlandGenericPauldronFixture.EquipmentToken(fixture.ForgedOwnedSave) == fixture.ForgedEquipmentToken &&
                WoodlandGenericPauldronFixture.RewriteEquipmentToken(fixture.ForgedOwnedSave, fixture.InventoryEquipmentToken) == fixture.InventorySave &&
                WoodlandCollisionFixtureContract.WoodlandToken(fixture.ForgedOwnedSave) == fixture.OriginalWoodlandToken,
                "woodland-generic-only-equipment-claim-and-outer-checksums-change-" + id);
            check(!CharacterProgression.TryLoad(fixture.ForgedOwnedSave, out _),
                "woodland-generic-rejects-forged-complete-equipment-save-" + id);
            cases++;
        }
        check(cases == 64, "woodland-generic-both-sixteen-families-two-catalogs-two-seed-contexts-eight-ids-covered");
    }

    // A diagnostic runs the exact same assertions to completion and retains every failure. Default CoreVerification
    // remains fail-fast through Program.Require; this focused mode is never a substitute for the complete suite.
    public static int Diagnose()
    {
        int checks = 0, failures = 0;
        Run((passed, name) =>
        {
            checks++;
            if (!passed) failures++;
            Console.WriteLine((passed ? "PASS " : "FAIL ") + name);
        });
        Console.WriteLine("WOODLAND GENERIC DIAGNOSTIC: " + checks + " assertions, " + failures + " failures");
        return failures == 0 ? 0 : 1;
    }
}
