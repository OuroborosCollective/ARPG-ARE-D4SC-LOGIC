using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;

internal static class BoneforgedLootTests
{
    internal static void Run(Action<bool,string> check)
    {
        var seen = new Dictionary<string,int>();
        int drops = 0, selected = 0;
        var catalog = LootCatalog.Version5;
        for (ulong seed = 1; seed <= 1200; seed++)
        {
            int depth = 1 + (int)(seed % 2);
            var layout = CryptDungeonLayout.Create(seed, depth, CryptDungeonLayout.CurrentRevision);
            var m = layout.Monster(0);
            var original = LootCatalog.Version4.Generate(seed,depth,50,m.Id,m.Kind,seed);
            var outside = catalog.Generate(seed,depth,50,m.Id,m.Kind,seed);
            if (original?.Token() != outside?.Token()) throw new Exception("Outside crypt roll changed");
            var item = catalog.GenerateCrypt(seed, depth, 50, m.Id, m.Kind, seed);
            if ((item == null) != (original == null) || item?.Rarity != original?.Rarity ||
                LootCatalog.KeepCombatDrop(item) != LootCatalog.KeepCombatDrop(original))
                throw new Exception("Changed drop chance or rarity");
            if (item == null || !LootCatalog.KeepCombatDrop(item)) continue;
            drops++;
            if (item.CatalogRevision != 5)
            {
                if (original.Token() != item.Token()) throw new Exception("Changed old item");
                continue;
            }
            if (!LootItem.TryRead(item.Token(), out var copy)) throw new Exception("Unreadable Boneforged receipt");
            var weapon = new WeaponItem(item);
            var replay = new WeaponItem(copy);
            if (weapon.Definition.Id != replay.Definition.Id || weapon.AffixDescription != replay.AffixDescription ||
                weapon.Tier != depth || !weapon.Definition.VisualKey.StartsWith("Boneforged/", StringComparison.Ordinal))
                throw new Exception("Boneforged replay mismatch");
            string id = weapon.Definition.Id;
            seen[id] = seen.TryGetValue(id, out int n) ? n + 1 : 1;
            selected++;
            if (LootItem.TryRead(item.Token().Replace(",weapon.upgrade,", ",wrong,"), out _))
                throw new Exception("Tampered receipt accepted");
        }
        check(seen.Count == 6 && selected > drops * .16 && selected < drops * .34, "boneforged-six-crypt-weapons-only");
        Console.WriteLine("BONEFORGED_SAMPLE " + selected + "/" + drops + " " +
            string.Join(" ", seen.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value)));
        check(!LootCatalog.ValidBoneforgedKill(1, 3, 42, 2) && !LootCatalog.ValidBoneforgedKill(1, 1, 99999, 0),
            "boneforged-invalid-origin");
        var boss = LootCatalog.BossFlag | LootCatalog.FinalCryptFlag;
        check(catalog.GenerateFlagged(8,3,40,42,2,2,boss).Token() == LootCatalog.Version4.GenerateFlagged(8,3,40,42,2,2,boss).Token(),
            "boneforged-preserves-royal-boss");
        bool collected = false;
        for (ulong seed = 123; seed < 150 && !collected; seed++)
        {
            var progress = CryptDungeonTests.Enter(seed:seed).Progression;
            progress.Equipment.Enable(progress);
            var w = new ArenaSimulation(seed, progress, 1, catalog);
            CryptDungeonTests.ClearFloor(w);
            var loot = progress.Items.FirstOrDefault(x => x.CatalogRevision == 5);
            if (loot == null) continue;
            if (!w.TryEquipWeapon(loot.KillOrdinal)) throw new Exception("Cannot equip crypt weapon");
            var save = progress.SaveString();
            collected = CharacterProgression.TryLoad(save, out var saved) && save == saved.SaveString() &&
                saved.Equipment.Weapon?.Definition.Id == progress.Equipment.Weapon.Definition.Id &&
                saved.Items.Count(x => x.KillOrdinal == loot.KillOrdinal) == 1;
            if (!collected) throw new Exception("Crypt weapon save roundtrip");
            Console.WriteLine("BONEFORGED_FLOOR seed=" + seed + " id=" + progress.Equipment.Weapon.Definition.Id);
        }
        check(collected,"boneforged-real-kill-collect-equip-save");
    }
}
