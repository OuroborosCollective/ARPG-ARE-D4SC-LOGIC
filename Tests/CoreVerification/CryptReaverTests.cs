using System;
using System.Linq;
using AreArpg.Core;

internal static class CryptReaverTests
{
    // Captured with the unmodified Pallisade CoreVerification binary via CryptDungeonTests.Enter(seed:123).
    internal const string BeforeReavers = "5;1;1;0;11331631892366585271;1;0;0~0,16000,530,0,0/16000,-4000,360,0,0/17600,-2800,360,0,0/14400,-2800,530,0,0/-20000,16000,530,0,0/-18400,17200,360,0,0/-21600,17200,360,0,0/0,-4000,360,0,0~~000^0~0,16000,580,0,0/-16000,-4000,400,0,0/-14400,-2800,400,0,0/-17600,-2800,580,0,0/20000,16000,580,0,0/21600,17200,400,0,0/18400,17200,400,0,0/16000,-4000,400,0,0~~000^0~20000,16000,440,0,0/21600,17200,440,0,0/18400,17200,630,0,0/16000,-20000,630,0,0/17600,-18800,440,0,0/14400,-18800,440,0,0/-16000,-20000,440,0,0/-16000,-4000,440,0,0~~000;0;0";
    private static readonly string[] Names = { "undead.graveborn-ravager", "undead.skullhorn-reaver", "undead.dreadclaw-warlord" };
    private static readonly MonsterRole[] Roles = { MonsterRole.Swarm, MonsterRole.Shield, MonsterRole.Elite };

    internal static void Run(Action<bool, string> check)
    {
        var world = CryptDungeonTests.Enter();
        var run = world.Progression.Dungeon;
        var previous = new CryptDungeonState(run.Seed, CryptDungeonLayout.BurialVaultRevision);
        check(run.Current.Monsters.Length == previous.Current.Monsters.Length + 1, "crypt-extra-independent-spawn-alongside-originals");
        check(previous.Token() == BeforeReavers && CryptDungeonState.TryRead(BeforeReavers, 6, out var saved) &&
            saved.Token() == BeforeReavers, "crypt-prior-run-still-byte-identical");
        check(Names.Distinct().Count() == 3 && Names.All(n => MonsterCatalog.Definition(n) != null), "crypt-three-named-monster-definitions");
        check(CryptDungeonState.TryRead(run.Token(), 6, out var reloaded) && reloaded.Token() == run.Token(), "crypt-extra-saves");
        check(run.LayoutRevision == CryptDungeonLayout.ReaverRevision && run.Token().StartsWith("6;", StringComparison.Ordinal) &&
            !CryptDungeonState.TryRead("6" + BeforeReavers.Substring(1), 6, out _) &&
            !CryptDungeonState.TryRead("5" + run.Token().Substring(1), 6, out _), "crypt-roster-version-and-monster-count-bound-together");

        // No RNG draw and no shift to a pre-existing actor, even when the eight original slots were full.
        for (ulong seed = 0; seed < 256; seed++)
        {
            var next = new CryptDungeonState(seed, CryptDungeonLayout.ReaverRevision, true);
            var prior = new CryptDungeonState(seed, CryptDungeonLayout.BurialVaultRevision, true);
            var ids = new System.Collections.Generic.HashSet<int>();
            for (int d = 1; d <= 4; d++)
            {
                var old = prior.Floor(d); var now = next.Floor(d);
                var map = now.Layout;
                bool kept = now.Monsters.Length == old.Monsters.Length + (d == 4 ? 0 : 1)
                    && now.Monsters.Length <= CryptDungeonLayout.MaximumCreatures
                    && now.Monsters.All(m => ids.Add(m.Id)) && now.Layout.MonsterCount == now.Monsters.Length
                    && old.Layout.ChestMask == map.ChestMask && old.Layout.KeyXmm == map.KeyXmm && old.Layout.KeyZmm == map.KeyZmm;
                for (int i = 0; i < old.Monsters.Length; i++)
                {
                    var a = old.Monsters[i]; var b = now.Monsters[i];
                    kept &= b.DefinitionId == null && a.Id == b.Id && a.Kind == b.Kind && a.Family == b.Family &&
                        a.Role == b.Role && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth;
                }
                check(kept, "crypt-original-roster-and-id-space-" + seed + "-" + d);
                if (d == 4) continue;
                var extra = now.Monsters.Last();
                var def = MonsterCatalog.Definition(Names[d - 1]);
                check(extra.DefinitionId == def.Id && extra.Id == 100 + 10 * d + 8 &&
                    extra.Family == MonsterFamily.Undead && extra.Role == Roles[d - 1] && extra.Kind == def.LootKind &&
                    extra.MaxHealth == def.BaseHealth + (d - 1) * 40 && extra.Health == extra.MaxHealth &&
                    map.CanStand(extra.Xmm, extra.Zmm) && !map.BehindClosedGate(extra.Xmm, extra.Zmm) &&
                    !map.InBurialVault((int)extra.Xmm / 4000, (int)extra.Zmm / 4000) &&
                    old.Monsters.All(m => Math.Abs(m.Xmm - extra.Xmm) >= 2100 || Math.Abs(m.Zmm - extra.Zmm) >= 2100),
                    "crypt-distinct-named-spawn-away-from-originals-" + seed + "-" + d);
            }
            check(CryptDungeonState.TryRead(next.Token(), 6, out var decoded) && decoded.Token() == next.Token() &&
                Enumerable.Range(1, 3).All(d => decoded.Floor(d).Monsters.Last().DefinitionId == Names[d - 1]),
                "crypt-unopened-floors-rebuild-all-three-identities-" + seed);
        }

        // Save while wounded, defeat the extra via gameplay, then keep the real unclaimed drop across load.
        var victim = run.Current.Monsters.Last();
        victim.Health -= 17;
        var wounded = CryptDungeonTests.Reload(world);
        var twin = CryptDungeonTests.Reload(world);
        check(wounded.Monsters.Single(m => m.Id == victim.Id).Health == victim.Health &&
            wounded.Monsters.Where(m => m.Id != victim.Id).All(m => m.Health == m.MaxHealth), "crypt-extra-wound-independent");
        for (int tick = 0; tick < 10; tick++) { wounded.Step(); twin.Step(); }
        check(wounded.ComputeWorldHash() == twin.ComputeWorldHash(), "crypt-extra-replay-same-ticks");
        var target = wounded.Monsters.Single(m => m.Id == victim.Id);
        CryptDungeonTests.WalkFight(wounded, target.Xmm, target.Zmm, collectLoot:false);
        var after = CryptDungeonTests.Reload(wounded);
        check(target.IsDead && target.LootGranted && after.Monsters.Single(m => m.Id == target.Id).IsDead &&
            after.GroundLoot.Count(l => l.Id == target.Id) == 1, "crypt-extra-defeat-unclaimed-loot-once");
        var warlord = run.Floor(3).Monsters.Last();
        check(LootCatalog.ValidFinalCryptKill(run.Seed, 3, warlord.Id, warlord.Kind, LootCatalog.FinalCryptFlag) &&
            !LootCatalog.ValidFinalCryptKill(run.Seed, 3, warlord.Id, 0, LootCatalog.FinalCryptFlag) &&
            !LootCatalog.ValidFinalCryptKill(run.Seed, 3, warlord.Id, 1, LootCatalog.FinalCryptFlag | LootCatalog.BossFlag),
            "crypt-warlord-bound-to-its-actual-loot-kind");
        previous.NextRun();
        check(previous.LayoutRevision == CryptDungeonLayout.ReaverRevision && previous.Current.Monsters.Last().DefinitionId == Names[0],
            "crypt-preexisting-save-switches-only-on-next-run");
    }
}
