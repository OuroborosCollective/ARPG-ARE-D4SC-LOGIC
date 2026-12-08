using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using AreArpg.Core;

namespace AreArpg.TestFixtures
{
    /// <summary>
    /// Explicitly manipulated validation input, derived from a frozen sixteen-creature save. This is neither
    /// original-writer output nor evidence of an earned drop. Both consumers execute the shipped loader.
    /// </summary>
    internal sealed class WoodlandGenericPauldronCase
    {
        internal readonly string Id, OriginalId, OriginalSaveSha256, OriginalWoodlandToken;
        internal readonly string InventorySave, ForgedOwnedSave, InventoryEquipmentToken, ForgedEquipmentToken;
        internal readonly string ReceiptToken, InventorySaveSha256, ForgedOwnedSaveSha256;
        internal readonly int LayoutRevision, CatalogRevision, EnemyId;
        internal readonly bool ForeignSeed, ExpandedSourceIsKnight;
        internal readonly ulong SourceSeed, ReceiptHash;
        internal readonly BigInteger FirstOrdinal, ReceiptOrdinal;

        internal WoodlandGenericPauldronCase(WoodlandCollisionOriginal original, int catalogRevision, int enemyId,
            bool foreignSeed, ulong sourceSeed, LootItem receipt, string receiptToken, BigInteger firstOrdinal,
            string inventorySave, string inventoryEquipmentToken, string forgedEquipmentToken, string forgedOwnedSave)
        {
            OriginalId = original.Id; OriginalSaveSha256 = original.SaveSha256; OriginalWoodlandToken = original.Token;
            LayoutRevision = original.LayoutRevision; CatalogRevision = catalogRevision; EnemyId = enemyId;
            ForeignSeed = foreignSeed; SourceSeed = sourceSeed; ReceiptHash = receipt.StableHash;
            ReceiptOrdinal = receipt.KillOrdinal; FirstOrdinal = firstOrdinal; ReceiptToken = receiptToken;
            InventorySave = inventorySave; InventoryEquipmentToken = inventoryEquipmentToken;
            ForgedEquipmentToken = forgedEquipmentToken; ForgedOwnedSave = forgedOwnedSave;
            InventorySaveSha256 = WoodlandCollisionFixtureContract.Sha256(inventorySave);
            ForgedOwnedSaveSha256 = WoodlandCollisionFixtureContract.Sha256(forgedOwnedSave);
            ExpandedSourceIsKnight = new WoodlandLayout(sourceSeed, original.LayoutRevision, true).Monster(enemyId - 200).Kind == 1;
            Id = original.Id + "-v" + catalogRevision.ToString(CultureInfo.InvariantCulture) +
                (foreignSeed ? "-foreign-" : "-same-") + enemyId.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Shared Core/Unity fixture builder. Generate and CollectItem are the existing production methods, called
    /// with the established test reflection pattern. Only the complete AC16 ownership claim is forged afterward.
    /// </summary>
    internal static class WoodlandGenericPauldronFixture
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const BindingFlags InternalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int SearchLimit = 256;

        internal static WoodlandGenericPauldronCase Create(string originalId, int catalogRevision, bool foreignSeed, int enemyId)
        {
            if (catalogRevision != 1 && catalogRevision != 2) throw new ArgumentOutOfRangeException(nameof(catalogRevision));
            if (enemyId < 216 || enemyId > 223) throw new ArgumentOutOfRangeException(nameof(enemyId));
            var original = WoodlandCollisionOriginals.All.Single(f => f.Id == originalId);
            if (original.MonsterCount != 16 || original.Id.EndsWith("-pending", StringComparison.Ordinal) ||
                WoodlandCollisionFixtureContract.Sha256(original.Save) != original.SaveSha256 ||
                !CharacterProgression.TryLoad(original.Save, out var p) || p.SaveString() != original.Save ||
                p.Woodland.LayoutRevision != original.LayoutRevision || p.Woodland.Monsters.Length != 16 ||
                p.Woodland.Loot.Any(l => l.HasFieldPauldron) || p.Equipment.FieldPauldronOwned)
                throw new InvalidOperationException("The generic-receipt fixture requires an unchanged authentic sixteen-creature forest.");

            // Explicit normalization of this derived test input prevents Awake's one-time combat migration from
            // obscuring the receipt assertion. The six historical golden strings are never rewritten.
            p.UseCombatV2();
            p.Equipment.Enable(p);
            ulong seed = foreignSeed ? ForeignKnightSeed(p.Woodland.Seed, original.LayoutRevision, enemyId) : p.Woodland.Seed;
            var catalog = catalogRevision == 1 ? LootCatalog.Version1 : LootCatalog.Version2;
            var generate = typeof(LootCatalog).GetMethod("Generate", InternalInstance);
            var collect = typeof(CharacterProgression).GetMethod("CollectItem", InternalInstance);
            var token = typeof(LootItem).GetMethod("Token", InternalInstance);
            var ordinal = typeof(CharacterProgression).GetProperty("LootOrdinal", InternalInstance);
            if (generate == null || collect == null || token == null || ordinal == null)
                throw new MissingMethodException("The existing production loot methods or ordinal required by this test fixture were not found.");
            LootItem receipt = null;
            // Recording ordinals is deliberate fixture arrangement, not a claim that a nonexistent enemy died.
            // V2 may return null for an ordinary drop, so search only this bounded deterministic ordinal range.
            for (int attempt = 0; attempt < SearchLimit && receipt == null; attempt++)
            {
                p.RecordKill();
                receipt = (LootItem)generate.Invoke(catalog, new object[] { seed, BigInteger.One, 0UL, enemyId, 1, (BigInteger)ordinal.GetValue(p) });
            }
            if (receipt == null || !(bool)collect.Invoke(p, new object[] { receipt }))
                throw new InvalidOperationException("No ordinary production receipt was collected within 256 ordinals.");
            string inventory = p.SaveString();
            if (WoodlandCollisionFixtureContract.WoodlandToken(inventory) != original.Token)
                throw new InvalidOperationException("The derived inventory fixture changed the historical woodland token.");
            string equipment = "1," + p.Equipment.FirstOrdinal.ToString(Inv) + ",0,0";
            if (EquipmentToken(inventory) != equipment || RewriteEquipmentToken(inventory, equipment) != inventory)
                throw new InvalidOperationException("The ordinary inventory control must have the unowned AC16 equipment shape.");
            string forgedEquipment = "2," + p.Equipment.FirstOrdinal.ToString(Inv) + ",0,0," + receipt.KillOrdinal.ToString(Inv) + ",0";
            string forged = RewriteEquipmentToken(inventory, forgedEquipment);
            // Do not call TryLoad(forged) here: the native negative must reach actual ArenaRuntime.Awake first.
            return new WoodlandGenericPauldronCase(original, catalogRevision, enemyId, foreignSeed, seed, receipt,
                (string)token.Invoke(receipt, null), p.Equipment.FirstOrdinal, inventory, equipment, forgedEquipment, forged);
        }

        private static ulong ForeignKnightSeed(ulong originalSeed, int revision, int enemyId)
        {
            for (ulong attempt = 1; attempt <= SearchLimit; attempt++)
            {
                ulong candidate = unchecked(originalSeed + attempt);
                if (candidate != originalSeed && new WoodlandLayout(candidate, revision, true).Monster(enemyId - 200).Kind == 1)
                    return candidate;
            }
            throw new InvalidOperationException("No foreign seed with the selected appended knight exists within the 256-seed fixture search.");
        }

        internal static string EquipmentToken(string save)
        {
            for (int nesting = 0; nesting < 16; nesting++)
            {
                string[] fields = CheckedFields(save);
                if (fields[0] == "AC16")
                {
                    if (fields.Length != 4) throw new FormatException("Incomplete AC16 fixture envelope.");
                    return fields[2];
                }
                save = Encoding.UTF8.GetString(Convert.FromBase64String(fields[InnerField(fields[0])]));
            }
            throw new FormatException("Equipment fixture has too many envelopes.");
        }

        internal static string RewriteEquipmentToken(string save, string equipment) => RewriteEquipmentToken(save, equipment, 0);

        private static string RewriteEquipmentToken(string save, string equipment, int nesting)
        {
            if (nesting >= 16) throw new FormatException("Equipment fixture has too many envelopes.");
            string[] fields = CheckedFields(save);
            if (fields[0] == "AC16")
            {
                if (fields.Length != 4) throw new FormatException("Incomplete AC16 fixture envelope.");
                fields[2] = equipment;
            }
            else
            {
                int inner = InnerField(fields[0]);
                string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(fields[inner]));
                fields[inner] = Convert.ToBase64String(Encoding.UTF8.GetBytes(RewriteEquipmentToken(decoded, equipment, nesting + 1)));
            }
            string body = string.Join("|", fields, 0, fields.Length - 1);
            return body + "|" + WoodlandCollisionFixtureContract.Fnv(body).ToString("X16", Inv);
        }

        private static string[] CheckedFields(string save)
        {
            string[] fields = save.Split('|');
            if (fields.Length < 4) throw new FormatException("Incomplete fixture envelope.");
            string body = string.Join("|", fields, 0, fields.Length - 1);
            if (fields[fields.Length - 1] != WoodlandCollisionFixtureContract.Fnv(body).ToString("X16", Inv))
                throw new FormatException("Invalid outer checksum in the equipment fixture.");
            return fields;
        }

        private static int InnerField(string version)
        {
            switch (version)
            {
                case "AC17": case "AC18": case "AC19": case "AC20": case "AC21": return 1;
                case "AC22": return 2;
                case "AC23": return 4;
                default: throw new FormatException("Unexpected envelope around the equipment fixture: " + version);
            }
        }
    }
}
