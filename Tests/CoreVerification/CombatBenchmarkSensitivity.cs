using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AreArpg.Core;

internal static partial class CombatBenchmark
{
    internal static int RunSensitivity()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var reference = Loadouts().Values.Where(loadout => loadout.Receipt != null)
            .ToDictionary(loadout => loadout.Definition.Id, StringComparer.Ordinal);
        var alternatives = AlternateRolls(reference);
        Console.WriteLine("weapon,level,encounter,policy,world_seed,roll,receipt_hash,rarity,upgrade_points,power_bp,haste_bp,ward_bp,siphon_bp,outcome,ticks,enemy_hp_removed,hp_lost_on_damage_ticks,input_hash,world_hash");
        foreach (var weaponId in reference.Keys.OrderBy(id => id, StringComparer.Ordinal))
        foreach (int level in new[] { 1, 25, 50, 99 })
        foreach (string encounter in new[] { "ghoul", "ork.shaman", "crypt-boss", "ember-warden" })
        foreach (Policy policy in Enum.GetValues<Policy>())
        foreach (ulong seed in new ulong[] { 123, 98765 })
        foreach (var loadout in new[] { reference[weaponId], alternatives[weaponId] })
        {
            var outcome = VerifiedSimulation(loadout, level, encounter, policy, null, seed);
            var receipt = loadout.Receipt;
            var item = new WeaponItem(receipt);
            Console.WriteLine(string.Join(",", weaponId, level, encounter, policy, seed,
                loadout == reference[weaponId] ? "reference" : "alternate", receipt.StableHash.ToString("x16"),
                receipt.Rarity, receipt.AffixValue, item.Bonus(WeaponAffix.Power), item.Bonus(WeaponAffix.Haste),
                item.Bonus(WeaponAffix.Ward), item.Bonus(WeaponAffix.Siphon), outcome.Result, outcome.Ticks,
                outcome.EnemyHealthRemoved, outcome.HpLostOnDamageTicks, outcome.Inputs.ToString("x16"),
                outcome.FinalHash.ToString("x16")));
        }
        return 0;
    }

    // The first later real receipt with the same ID, rarity, upgrade points and active affix types,
    // but a different magnitude, isolates the rolled equipment values from the weapon and upgrade itself.
    private static Dictionary<string, Loadout> AlternateRolls(Dictionary<string, Loadout> reference)
    {
        var result = new Dictionary<string, Loadout>(StringComparer.Ordinal);
        var affixes = Enum.GetValues<WeaponAffix>();
        for (ulong lootSeed = 2501; lootSeed <= 500000 && result.Count < reference.Count; lootSeed++)
        {
            var receipt = LootCatalog.Version4.GenerateFlagged(lootSeed, 3, 50, 42, 2, 1,
                LootCatalog.FinalCryptFlag | LootCatalog.BossFlag);
            if (receipt == null) continue;
            var rolled = new WeaponItem(receipt);
            string id = rolled.Definition.Id;
            if (result.ContainsKey(id)) continue;
            var original = reference[id].Receipt;
            if (original.Rarity != receipt.Rarity || original.AffixValue != receipt.AffixValue) continue;
            var baseline = new WeaponItem(original);
            if (!affixes.All(affix => (baseline.Bonus(affix) > 0) == (rolled.Bonus(affix) > 0))) continue;
            if (!affixes.Any(affix => baseline.Bonus(affix) != rolled.Bonus(affix))) continue;
            result.Add(id, new Loadout(rolled.Definition, receipt, RegionalRelic.None));
        }
        if (result.Count != reference.Count) throw new InvalidDataException($"Only {result.Count}/{reference.Count} matched alternate rolls");
        return result;
    }
}
