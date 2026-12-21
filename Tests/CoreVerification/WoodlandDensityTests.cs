using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AreArpg.Core;

internal static class WoodlandDensityTests
{
    public static void Run(Action<bool,string> check)
    {
        var world = WoodlandTests.Enter();
        check(world.InForest && world.Monsters.Count == 24, "woodland-density-new-run-has-24-authoritative-monsters");
        IndependentGenerationBaseline(check);
        HistoricalSavesAndShapes(check);
        AppendedLootAndEquipment(check);
        CollectedGuaranteedReceiptsRequireNewGeneration(check);
        PendingSupplyMustBelongToCurrentPopulation(check);
        foreach (bool legacy in new[] { true, false })
        {
            Lifecycle(check, legacy);
            CooldownsAndReplay(check, legacy);
        }
        OldAcquiredPauldronSurvivesActualNewRun(check);
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string Numbers(params object[] values) => string.Join(",", values.Select(v => Convert.ToString(v, Inv)));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
    private static Dictionary<string,string> Saves() => File.ReadLines(Fixture("woodland-legacy-9ef9b1d-saves.txt"))
        .Where(line => !line.StartsWith("#", StringComparison.Ordinal)).Select(line => line.Split('\t'))
        .ToDictionary(fields => fields[0], fields => fields[1]);

    private static CharacterProgression Read(string saved)
    {
        if (!CharacterProgression.TryLoad(saved, out var p) || p.SaveString() != saved)
            throw new Exception("Woodland checkpoint failed canonical full-progression restore");
        return p;
    }

    private static ArenaSimulation Start(bool legacy) => legacy
        ? new ArenaSimulation(71, Read(Saves()["forest"]), 1, LootCatalog.Version1)
        : WoodlandTests.Enter();
    private static ArenaSimulation Reload(ArenaSimulation world, LootCatalog catalog = null) =>
        new ArenaSimulation(71, Read(world.Progression.SaveString()), 1, catalog ?? LootCatalog.Version1);

    private static string Spawns(WoodlandLayout layout) => string.Join("/", Enumerable.Range(0,16).Select(i =>
    {
        var m=layout.Monster(i);
        return Numbers(m.Id,m.Kind,m.Xmm,m.Zmm,m.PreviousXmm,m.PreviousZmm,m.Health,m.MaxHealth);
    }));

    private static string LegacyLoot(WoodlandLayout layout)
    {
        var loot=new List<string>();
        for(int i=0;i<16;i++)
        {
            var m=layout.Monster(i);ulong tick=(ulong)(101+i*17);int ordinal=i+1;
            loot.Add(LootCatalog.Version1.Generate(layout.Seed,1,tick,m.Id,m.Kind,ordinal).Token());
            loot.Add(LootCatalog.Version2.Generate(layout.Seed,1,tick,m.Id,m.Kind,ordinal)?.Token()??"-");
            loot.Add(LootCatalog.Version2.Supply(layout.Seed,1,tick,m.Id,m.Kind,ordinal)?.Token()??"-");
            if(m.Kind==1)loot.Add(LootCatalog.Version2.GenerateFlagged(layout.Seed,1,tick,m.Id,m.Kind,ordinal,LootCatalog.GuaranteedFlag).Token());
        }
        return Hash(string.Join("\n",loot));
    }

    private static void IndependentGenerationBaseline(Action<bool,string> check)
    {
        var rows=File.ReadLines(Fixture("woodland-legacy-9ef9b1d-layouts.txt")).Where(line=>!line.StartsWith("#",StringComparison.Ordinal)).ToArray();
        check(rows.Length==128,"woodland-density-independent-original-source-covers-128-seeds");
        foreach(string row in rows)
        {
            var f=row.Split('\t');ulong seed=ulong.Parse(f[0],Inv);
            var legacy=new WoodlandLayout(seed,false);var expanded=new WoodlandLayout(seed, true);
            check(legacy.MonsterCount==16&&expanded.MonsterCount==24,"woodland-density-both-generation-counts-"+seed);
            foreach(var layout in new[]{legacy,expanded})
            {
                string label="woodland-density-original-"+seed+"-"+layout.MonsterCount;
                var floor=new StringBuilder();var heights=new List<string>();
                for(int x=-10;x<=10;x++)for(int z=-13;z<=13;z++)
                {
                    floor.Append(layout.IsFloor(x,z)?'1':'0');
                    heights.Add(layout.HeightMm(x*4000L+137,z*4000L-253).ToString(Inv));
                }
                var chests=new List<string>{layout.ChestMask.ToString(Inv)};
                for(int i=0;i<4;i++){layout.Chest(i,out var x,out var z);chests.Add(Numbers(x,z));}
                check(Hash(floor.ToString())==f[1],label+"-terrain");
                check(Hash(string.Join(",",heights))==f[2],label+"-heights");
                check(string.Join("/",chests)==f[3],label+"-chest-draws-and-positions");
                check(Spawns(layout)==f[4],label+"-first-sixteen-spawns");
                check(LegacyLoot(layout)==f[5],label+"-v1-v2-loot-and-supply-provenance");
            }
            check(string.Join(",",Enumerable.Range(16,8).Select(i=>expanded.Monster(i).Kind))==f[7],
                "woodland-density-extra-kinds-follow-frozen-original-forty-draws-"+seed);
            check(Enumerable.Range(0,24).Select(i=>expanded.Monster(i).Id).SequenceEqual(Enumerable.Range(200,24))&&
                Enumerable.Range(16,8).All(i=>{var m=expanded.Monster(i);return expanded.CanStand(m.Xmm,m.Zmm)&&Math.Abs(m.Zmm)<40000;}),
                "woodland-density-appended-unique-identities-on-walkable-ground-"+seed);
        }
    }

    private static string Field(string token,int index,string value)
    {var f=token.Split(';');f[index]=value;return string.Join(";",f);}

    private static bool AcceptsToken(string token,CharacterProgression p) =>
        WoodlandState.TryRead(token,p.EntryAct,p.LootOrdinal,p.Items,Array.Empty<LootState>(),out _);

    private static void HistoricalSavesAndShapes(Action<bool,string> check)
    {
        var saves=Saves();
        foreach(var pair in saves.Where(pair=>!pair.Key.EndsWith("-token",StringComparison.Ordinal)))
        {
            var p=Read(pair.Value);string token=saves[pair.Key+"-token"];
            check(p.Woodland.Monsters.Length==16&&p.Woodland.Layout.MonsterCount==16&&
                p.Woodland.Monsters.Select(m=>m.Id).SequenceEqual(Enumerable.Range(200,16)),"woodland-density-historical-population-"+pair.Key);
            check(p.Woodland.Token()==token&&p.SaveString()==pair.Value,"woodland-density-historical-canonical-bytes-"+pair.Key);
            check(token.StartsWith(pair.Key.StartsWith("pending-",StringComparison.Ordinal)?"2;":"1;",StringComparison.Ordinal),
                "woodland-density-historical-inner-version-"+pair.Key);
            var rows=token.Split(';')[13].Split('/');
            check(!AcceptsToken(Field(token,13,string.Join("/",rows.Take(15))),p)&&
                !AcceptsToken(Field(token,13,string.Join("/",rows.Concat(new[]{rows[0]}))),p),"woodland-density-legacy-rejects-short-and-extra-roster-"+pair.Key);
            check(!AcceptsToken(Field(token,0,token[0]=='1'?"5":"6"),p),"woodland-density-relabeling-legacy-cannot-upgrade-population-"+pair.Key);
        }
        var pending=Read(saves["pending-pauldron-low-hp-combat-fixture"]);
        check(pending.Woodland.Loot.Single().HasFieldPauldron&&!pending.Equipment.FieldPauldronOwned,
            "woodland-density-original-token-two-retains-pending-pauldron");
        var before=Read(saves["accepted-before-entry"]);
        var mill=new ArenaSimulation(71,before,1,LootCatalog.Version1);
        HunterEncounterTests.Move(mill,ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
        var firstEntry=mill.TryTraversePassage();
        check(firstEntry!=null&&firstEntry.Monsters.Count==16&&firstEntry.Progression.Woodland.Run==1&&
            firstEntry.Progression.Woodland.Token().StartsWith("1;",StringComparison.Ordinal),
            "woodland-density-loading-an-already-generated-unentered-legacy-run-preserves-it");
        var awaiting=new ArenaSimulation(71,Read(saves["mill-awaiting-next-run"]),1,LootCatalog.Version1);
        check(awaiting.Progression.Woodland.NeedsNewRun&&awaiting.Progression.Woodland.Monsters.Length==16,
            "woodland-density-load-of-pending-next-run-does-not-migrate");
        HunterEncounterTests.Move(awaiting,ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
        var next=awaiting.TryTraversePassage();
        check(next!=null&&next.Monsters.Count==24&&next.Progression.Woodland.Run==2,
            "woodland-density-historical-pending-next-run-migrates-only-at-passage");

        var fresh=WoodlandTests.Enter();string newToken=fresh.Progression.Woodland.Token();
        check(newToken.StartsWith("5;",StringComparison.Ordinal)&&Reload(fresh).Progression.Woodland.Token()==newToken,
            "woodland-density-new-token-five-full-progression-roundtrip");
        var newRows=newToken.Split(';')[13].Split('/');
        check(!AcceptsToken(Field(newToken,0,"1"),fresh.Progression)&&
            !AcceptsToken(Field(newToken,13,string.Join("/",newRows.Take(16))),fresh.Progression)&&
            !AcceptsToken(Field(newToken,13,string.Join("/",newRows.Concat(new[]{newRows[0]}))),fresh.Progression),
            "woodland-density-new-roster-rejects-downgrade-short-and-extra-shapes");
        check(!AcceptsToken(Field(newToken,0,"7"),fresh.Progression)&&!AcceptsToken(newToken+";216",fresh.Progression)&&
            !AcceptsToken(Field(newToken,0,"6"),fresh.Progression),"woodland-density-rejects-unknown-and-mismatched-version-shapes");
        string historicalToken=Field(newToken,0,"3");
        string historicalSave=AreArpg.TestFixtures.WoodlandCollisionFixtureContract.ReplaceWoodlandToken(fresh.Progression.SaveString(),historicalToken);
        var historical=Read(historicalSave);
        check(historical.Woodland.LayoutRevision==WoodlandLayout.FirstRevision&&historical.Woodland.Expanded&&
            historical.Woodland.Monsters.Length==24&&!historical.Woodland.Layout.HasRidgeTrail&&
            historical.Woodland.Token()==historicalToken&&historical.SaveString()==historicalSave,
            "woodland-density-historical-three-with-24-rows-full-progression-roundtrip");
    }

    private static void KillAtEntry(ArenaSimulation world,int id)
    {
        // Explicit low-HP/position fixture; damage, kill attribution, loot and checkpoints use production paths.
        var target=world.Monsters.Single(m=>m.Id==id);
        target.Xmm=world.PlayerXmm+700;target.Zmm=world.PlayerZmm;target.Health=1;
        for(int tick=0;tick<80&&!target.IsDead&&!world.GameOver;tick++){world.ActivateSkill(0);world.Step();}
        if(!target.IsDead||!target.LootGranted||world.GameOver)throw new Exception("Appended-source combat fixture failed "+id);
    }

    private static ArenaSimulation KnightWorld(int id)
    {
        for(ulong seed=1;seed<=128;seed++)
        {
            var world=WoodlandTests.Enter(seed);
            if(world.Monsters.Single(m=>m.Id==id).Kind!=1)continue;
            world.Progression.Equipment.Enable(world.Progression);
            return new ArenaSimulation(seed,world.Progression,1,LootCatalog.Version2);
        }
        throw new Exception("No real generated knight for appended identity "+id);
    }

    private static void AppendedLootAndEquipment(Action<bool,string> check)
    {
        foreach(int id in Enumerable.Range(216,8))
        {
            var ordinary=WoodlandTests.Enter();KillAtEntry(ordinary,id);
            var item=ordinary.GroundLoot.Single().Item;
            check(item.SourceEnemyId==id&&item.EnemyKind==ordinary.Monsters.Single(m=>m.Id==id).Kind&&
                LootItem.TryRead(item.Token(),out var parsed)&&parsed.Token()==item.Token(),"woodland-density-appended-v1-real-kill-receipt-"+id);
            var fromPending=Reload(ordinary);
            check(fromPending.GroundLoot.Single().Item.Token()==item.Token()&&fromPending.TryCollectLoot()&&
                Read(fromPending.Progression.SaveString()).Items.Single().Token()==item.Token(),
                "woodland-density-appended-v1-pending-pickup-full-restore-"+id);

            var world=KnightWorld(id);KillAtEntry(world,id);
            var drop=world.GroundLoot.Single();var bag=world.GroundSupplies.Single().Bag;
            check(drop.Id==id&&drop.HasFieldPauldron&&drop.Item.Flags==LootCatalog.GuaranteedFlag&&
                LootItem.TryRead(drop.Item.Token(),out _)&&SupplyBag.TryRead(bag.Token(),out _),
                "woodland-density-appended-v2-knight-guaranteed-weapon-pauldron-and-supply-"+id);
            string token=world.Progression.Woodland.Token();
            check(token.StartsWith("6;",StringComparison.Ordinal)&&token.EndsWith(";"+id,StringComparison.Ordinal),
                "woodland-density-new-token-four-binds-actual-appended-pauldron-"+id);
            var resumed=Reload(world,LootCatalog.Version2);
            check(resumed.Monsters.Count==24&&resumed.Progression.Woodland.Token()==token&&resumed.GroundSupplies.Single().Bag.Token()==bag.Token(),
                "woodland-density-new-token-four-and-supplies-full-progression-roundtrip-"+id);
            check(!AcceptsToken(Field(token,0,"2"),world.Progression)&&
                !AcceptsToken(token.Substring(0,token.LastIndexOf(';')),world.Progression),
                "woodland-density-new-pending-pauldron-rejects-legacy-version-and-missing-id-"+id);
            var coins=resumed.Progression.Social.Coins;
            check(resumed.TryCollectLoot()&&resumed.Progression.Equipment.FieldPauldronOwned&&
                resumed.TrySetFieldPauldronEquipped(true)&&resumed.TryCollectLoot()&&!resumed.TryCollectLoot()&&
                resumed.Progression.Social.Coins==coins+bag.Coins,"woodland-density-appended-real-pickup-equipment-supply-once-"+id);
            var saved=Read(resumed.Progression.SaveString());
            check(saved.Equipment.FieldPauldronEquipped&&saved.Equipment.FieldPauldronOrdinal==drop.Item.KillOrdinal&&
                saved.Items.Single().Token()==drop.Item.Token()&&saved.Supplies.Ground.Count==0,
                "woodland-density-appended-collected-equipment-and-supply-restored-"+id);
        }

        var legacy=Read(Saves()["pending-pauldron-low-hp-combat-fixture"]);
        foreach(int id in Enumerable.Range(216,9))
        {
            var item=LootCatalog.Version1.Generate(legacy.Woodland.Seed,1,legacy.Woodland.Tick,id,1,legacy.LootOrdinal);
            check(!item.IsFieldPauldronSource(legacy),"woodland-density-forged-current-legacy-pauldron-rejected-without-index-error-"+id);
            var drop=legacy.Woodland.Loot.Single();
            string row=Numbers(id,drop.Xmm,drop.Zmm,17)+","+item.Token();
            string forged=Field(Field(legacy.Woodland.Token(),0,"1"),14,row);
            forged=forged.Substring(0,forged.LastIndexOf(';'));
            check(!AcceptsToken(forged,legacy),"woodland-density-forged-current-legacy-normal-pending-weapon-rejected-"+id);
        }
        var invalid=LootCatalog.Version2.GenerateFlagged(5,1,1,224,1,1,LootCatalog.GuaranteedFlag);
        var invalidBag=LootCatalog.Version2.Supply(5,1,1,224,1,1,LootCatalog.GuaranteedFlag);
        check(!LootItem.TryRead(invalid.Token(),out _)&&!SupplyBag.TryRead(invalidBag.Token(),out _),
            "woodland-density-first-outside-id-224-rejected-for-guaranteed-weapon-and-supply");
    }

    private static void PendingSupplyMustBelongToCurrentPopulation(Action<bool,string> check)
    {
        foreach(int id in Enumerable.Range(216,9))
        {
            var p=Read(Saves()["pending-pauldron-low-hp-combat-fixture"]);
            var world=new ArenaSimulation(71,p,1,LootCatalog.Version2);
            var forged=LootCatalog.Version2.Supply(p.Woodland.Seed,1,p.Woodland.Tick,id,1,p.LootOrdinal,LootCatalog.GuaranteedFlag);
            p.Supplies.Add(forged,world.PlayerXmm,world.PlayerZmm);
            check(!CharacterProgression.TryLoad(p.SaveString(),out _),"woodland-density-rejects-forged-current-legacy-pending-supply-"+id);
        }
        var legitimate=Read(Saves()["pending-pauldron-low-hp-combat-fixture"]);
        var restored=new ArenaSimulation(71,legitimate,1,LootCatalog.Version2);
        var corpse=legitimate.Woodland.Monsters.Single(m=>m.IsDead);
        var valid=LootCatalog.Version2.Supply(legitimate.Woodland.Seed,1,legitimate.Woodland.Tick,corpse.Id,corpse.Kind,legitimate.LootOrdinal,LootCatalog.GuaranteedFlag);
        legitimate.Supplies.Add(valid,corpse.Xmm,corpse.Zmm);
        var reload=Reload(restored,LootCatalog.Version2);
        check(reload.Monsters.Count==16&&reload.GroundSupplies.Single().Bag.Token()==valid.Token(),
            "woodland-density-preserves-valid-same-map-legacy-supply");
        foreach(string mutation in new[]{"seed","future-tick","living-source","family"})
        {
            var p=Read(Saves()["pending-pauldron-low-hp-combat-fixture"]);
            var world=new ArenaSimulation(71,p,1,LootCatalog.Version2);
            var source=p.Woodland.Monsters.Single(m=>m.IsDead);
            if(mutation=="living-source")source=p.Woodland.Monsters.First(m=>!m.IsDead);
            var bag=LootCatalog.Version2.Supply(mutation=="seed"?p.Woodland.Seed+1:p.Woodland.Seed,1,
                mutation=="future-tick"?p.Woodland.Tick+1:p.Woodland.Tick,source.Id,
                mutation=="family"?1-source.Kind:source.Kind,p.LootOrdinal);
            check(SupplyBag.TryRead(bag.Token(),out _),"woodland-density-malformed-pending-context-has-canonical-bag-"+mutation);
            p.Supplies.Add(bag,world.PlayerXmm,world.PlayerZmm);
            check(!CharacterProgression.TryLoad(p.SaveString(),out _),"woodland-density-pending-supply-rejects-current-map-"+mutation);
        }
    }

    private static void CollectedGuaranteedReceiptsRequireNewGeneration(Action<bool,string> check)
    {
        foreach(int id in Enumerable.Range(216,8))foreach(bool otherSeed in new[]{false,true})
        {
            var p=Read(Saves()["forest"]);p.RecordKill();
            ulong seed=otherSeed?new DeterministicRng(p.Woodland.Seed).Next64():p.Woodland.Seed;
            var forged=LootCatalog.Version2.GenerateFlagged(seed,1,p.Woodland.Tick,id,1,p.LootOrdinal,LootCatalog.GuaranteedFlag);
            check(p.CollectItem(forged)&&!p.Equipment.FieldPauldronOwned,
                "woodland-density-forgery-fixture-is-plain-inventory-without-armour-"+id+"-"+otherSeed);
            check(!CharacterProgression.TryLoad(p.SaveString(),out _),
                "woodland-density-legacy-rejects-new-guaranteed-inventory-"+id+"-"+otherSeed);
        }
        var historical=Read(Saves()["forest"]);historical.RecordKill();
        var generic=LootCatalog.Version1.Generate(historical.Woodland.Seed,1,historical.Woodland.Tick,216,1,historical.LootOrdinal);
        historical.CollectItem(generic);
        check(CharacterProgression.TryLoad(historical.SaveString(),out _),
            "woodland-density-preexisting-generic-inventory-validation-is-unchanged");
        var terminalMember=new CryptDungeonLayout(7,3).Monster(0);
        foreach(var otherOrigin in new[]{(catalog:LootCatalog.Version2,depth:1,id:2,kind:1,flags:LootCatalog.GuaranteedFlag),
            (catalog:LootCatalog.Version2,depth:1,id:ArenaSimulation.AschbeterLootId,kind:2,flags:LootCatalog.GuaranteedFlag),
            (catalog:LootCatalog.Version4,depth:3,id:LootCatalog.RattlerEnemyId,kind:2,flags:LootCatalog.FinalCryptFlag|LootCatalog.BossFlag),
            (catalog:LootCatalog.Version4,depth:3,id:terminalMember.Id,kind:terminalMember.Kind,flags:LootCatalog.FinalCryptFlag)})
        {
            var p=Read(Saves()["forest"]);p.RecordKill();LootItem valid=null;
            for(ulong tick=0;tick<128&&valid==null;tick++)
                valid=otherOrigin.catalog.GenerateFlagged(7,otherOrigin.depth,tick,otherOrigin.id,otherOrigin.kind,p.LootOrdinal,otherOrigin.flags);
            check(valid!=null&&LootItem.TryRead(valid.Token(),out _)&&p.CollectItem(valid)&&
                Read(p.SaveString()).Items.Single().Token()==valid.Token(),
                "woodland-density-legacy-keeps-valid-other-area-inventory-"+otherOrigin.id+"-"+otherOrigin.flags);
        }

        var world=KnightWorld(216);KillAtEntry(world,216);
        string receipt=world.GroundLoot.Single().Item.Token();ulong origin=world.Progression.Woodland.Seed;
        check(world.TryCollectLoot()&&world.TryCollectLoot(),"woodland-density-new-guaranteed-origin-actually-acquired");
        WoodlandTests.Walk(world,0,-48000);var mill=world.TryTraversePassage();
        if(mill==null)throw new Exception("Expanded equipped character could not leave woodland");
        HunterEncounterTests.Move(mill,ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
        var next=mill.TryTraversePassage();
        check(next!=null&&next.Monsters.Count==24&&next.Progression.Woodland.Seed!=origin&&
            Read(next.Progression.SaveString()).Items.Single().Token()==receipt,
            "woodland-density-legitimate-collected-appended-receipt-survives-24-to-24-seed-change");
    }

    private static void Lifecycle(Action<bool,string> check,bool legacy)
    {
        int count=legacy?16:24;string label="woodland-density-lifecycle-"+count;
        var world=Start(legacy);var seed=world.Progression.Woodland.Seed;var run=world.Progression.Woodland.Run;
        string before=world.Progression.SaveString();world=Reload(world);
        check(world.Monsters.Count==count&&world.Progression.SaveString()==before,label+"-load-keeps-generation");
        world.Progression.UseCombatV2();world.ApplyEnvironmentalDamage(world.MaxPlayerHealth);
        var dead=Read(world.SaveHealthCheckpoint());
        var fallen=new ArenaSimulation(71,dead,1,LootCatalog.Version1);
        check(fallen.GameOver&&dead.Woodland.Monsters.Length==count,label+"-death-checkpoint-keeps-generation");
        ulong rng0=dead.Woodland.Rng0,rng1=dead.Woodland.Rng1;
        dead.Woodland.RestartPlayer();
        var respawned=new ArenaSimulation(71,Read(dead.SaveString()),1,LootCatalog.Version1);
        check(!respawned.GameOver&&respawned.Monsters.Count==count&&respawned.Progression.Woodland.Seed==seed&&
            respawned.Progression.Woodland.Run==run&&respawned.PlayerXmm==0&&respawned.PlayerZmm==-45000,
            label+"-actual-player-restart-does-not-migrate");
        respawned.Step();
        check(respawned.Progression.Woodland.Rng0==rng0&&respawned.Progression.Woodland.Rng1==rng1,label+"-restart-keeps-run-rng");

        world=Start(legacy);WoodlandTests.Walk(world,-36000,0);WoodlandTests.Collect(world);WoodlandTests.Walk(world,-36000,0);
        int deadCount=world.Monsters.Count(m=>m.IsDead);var cave=world.TryTraversePassage();
        check(cave!=null&&cave.Progression.EntryAct==9,label+"-actual-bear-cave-entry");
        cave=Reload(cave);HunterEncounterTests.Move(cave,0,-18000);world=cave.TryTraversePassage();
        check(world!=null&&world.Monsters.Count==count&&world.Progression.Woodland.Seed==seed&&world.Progression.Woodland.Run==run&&
            world.Monsters.Count(m=>m.IsDead)==deadCount&&!world.Progression.Woodland.NeedsNewRun,label+"-cave-return-preserves-current-run");
        WoodlandTests.Walk(world,0,-48000);WoodlandTests.Collect(world);WoodlandTests.Walk(world,0,-48000);
        var mill=world.TryTraversePassage();
        check(mill!=null&&mill.Progression.EntryAct==4&&mill.Progression.Woodland.NeedsNewRun&&mill.Progression.Woodland.Monsters.Length==count,
            label+"-full-exit-marks-but-does-not-rebuild");
        mill=Reload(mill);HunterEncounterTests.Move(mill,ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
        var next=mill.TryTraversePassage();
        check(next!=null&&next.Monsters.Count==24&&next.Progression.Woodland.Run==run+1&&
            next.Progression.Woodland.Seed==new DeterministicRng(seed).Next64()&&!next.Progression.Woodland.NeedsNewRun&&
            next.Monsters.All(m=>!m.IsDead)&&next.GroundLoot.Count==0&&next.Progression.Woodland.Token().StartsWith("5;",StringComparison.Ordinal),
            label+"-actual-reentry-builds-24-and-advances-once");
        check(Reload(next).Progression.Woodland.Run==run+1,label+"-subsequent-load-does-not-advance-again");
    }

    // Independent wire values for the two forest kinds. Compare the real woodland parser
    // with the rev. 7 and rev. 8 warning bands, including the gap at 18 for knights.
    private static void SavedCooldownBands(Action<bool,string> check, CharacterProgression owner)
    {
        var forest = owner.Woodland;
        string token = forest.Token();
        string[] rows = token.Split(';')[13].Split('/');
        foreach (int kind in new[] { 0, 1 })
        {
            int index = Array.FindIndex(forest.Monsters, m => m.Role == MonsterRole.None && m.Kind == kind && !m.IsDead);
            string label = "woodland-cooldown-band-" + rows.Length + "-" + kind;
            check(index >= 0, label + "-has-live-control");
            int longest = kind == 0 ? 24 : 26;
            int firstOldWarning = kind == 0 ? 13 : 12;
            int firstWarning = kind == 0 ? 18 : 19;
            var fields = rows[index].Split(',');
            for (int encoded = -1; encoded <= 63; encoded++)
            {
                bool marked = encoded >= 32;
                int ticks = marked ? encoded - 32 : encoded;
                bool warning = (ticks >= firstOldWarning && ticks <= 17) || ticks >= firstWarning;
                bool valid = ticks >= 0 && ticks <= longest && (!marked || warning);
                fields[3] = encoded.ToString(Inv);
                var changed = (string[])rows.Clone();
                changed[index] = string.Join(",", fields);
                string candidate = Field(token, 13, string.Join("/", changed));
                bool accepted = WoodlandState.TryRead(candidate, owner.EntryAct, owner.LootOrdinal,
                    owner.Items, Array.Empty<LootState>(), out var parsed);
                check(accepted == valid, label + "-encoded-" + encoded);
                if (accepted)
                {
                    var restored = parsed.Monsters[index];
                    check(restored.AttackCooldownTicks == ticks && restored.WindupAtCompanion == marked &&
                        parsed.Token() == candidate, label + "-roundtrip-" + encoded);
                }
            }
        }
    }

    private static void CooldownsAndReplay(Action<bool,string> check,bool legacy)
    {
        var world=Start(legacy);int count=world.Monsters.Count;
        world.Progression.UseCombatV2();var m=world.Monsters[0];
        // Encoding fixture for an already announced companion strike, matching the current main save contract: the
        // cooldown of the tick the blow is announced, its whole swing (revision 8: a ghoul's 24 ticks, no longer 17).
        int swing=CombatV2Rules.EnemyWindupTicks(m.Role,m.Kind)+1+CombatV2Rules.EnemyRecoveryTicks(m.Role,m.Kind);
        int overLongest=MonsterState.LongestSavedCooldownFor(m.Role,m.Kind)+1;
        m.AttackCooldownTicks=swing;m.WindupAtCompanion=true;
        var loaded=Read(world.Progression.SaveString());var restored=loaded.Woodland.Monsters[0];
        check(restored.AttackCooldownTicks==swing&&restored.WindupAtCompanion&&restored.SavedCooldown==MonsterState.SavedCompanionTarget+swing,
            "woodland-density-main-companion-cooldown-encoding-kept-"+count);
        string token=loaded.Woodland.Token();var rows=token.Split(';')[13].Split('/');
        foreach(int bad in new[]{overLongest,31,32,MonsterState.SavedCompanionTarget+overLongest})
        {
            var cells=rows[0].Split(',');cells[3]=bad.ToString(Inv);var forged=(string[])rows.Clone();forged[0]=string.Join(",",cells);
            check(!AcceptsToken(Field(token,13,string.Join("/",forged)),loaded),"woodland-density-main-cooldown-rejects-invalid-"+count+"-"+bad);
        }
        SavedCooldownBands(check, loaded);
        var a=Start(legacy);var b=Reload(a);
        check(ArenaSimulation.TickMs==100,"woodland-density-authoritative-100ms-contract-"+count);
        for(int tick=0;tick<120;tick++)
        {
            ulong prior=a.CurrentTick;long dx=tick%20<10?10000:-10000;
            a.SetMoveInput(dx,0);b.SetMoveInput(dx,0);a.Step();b.Step();
            check(a.CurrentTick==prior+1&&a.CurrentTick==b.CurrentTick&&a.ComputeWorldHash()==b.ComputeWorldHash()&&
                a.Progression.SaveString()==b.Progression.SaveString(),"woodland-density-deterministic-100ms-replay-"+count+"-"+tick);
        }
    }

    private static void OldAcquiredPauldronSurvivesActualNewRun(Action<bool,string> check)
    {
        var p=Read(Saves()["acquired-pauldron-low-hp-combat-fixture"]);string receipt=p.Items.Single().Token();
        ulong seed=p.Woodland.Seed;var ordinal=p.Equipment.FieldPauldronOrdinal;
        var world=new ArenaSimulation(71,p,1,LootCatalog.Version1);
        WoodlandTests.Walk(world,0,-48000);var mill=world.TryTraversePassage();
        if(mill==null)throw new Exception("Historical equipped character could not leave woodland");
        HunterEncounterTests.Move(mill,ArenaSimulation.MillForestXmm,ArenaSimulation.MillForestZmm);
        var next=mill.TryTraversePassage();
        check(next!=null&&next.Monsters.Count==24&&next.Progression.Woodland.Seed!=seed&&
            next.Progression.Items.Single().Token()==receipt&&next.Progression.Equipment.FieldPauldronEquipped,
            "woodland-density-historical-collected-pauldron-survives-real-seed-change");
        var loaded=Read(next.Progression.SaveString());
        check(loaded.Equipment.FieldPauldronOrdinal==ordinal&&loaded.Equipment.FieldPauldronEquipped&&
            loaded.Items.Single().Token()==receipt&&loaded.Items.Single().IsFieldPauldronSource(loaded),
            "woodland-density-old-source-seed-revalidated-separately-from-current-map");
    }
}
