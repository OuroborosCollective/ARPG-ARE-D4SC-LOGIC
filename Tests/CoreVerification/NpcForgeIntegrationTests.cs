using System;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

internal static class NpcForgeIntegrationTests
{
    public static void Run(Action<bool,string> check)
    {
        var p=CharacterProgression.CreateEntryProfile();p.EnterVillage();p.Social.EnableForge();
        var world=new ArenaSimulation(71,p,BigInteger.One,LootCatalog.Version1);
        check(world.CompleteArrivalScene(),"forge-help-needs-real-arrival-scene-first");
        var ilyan=world.Npcs.First(n=>n.Id==0);
        // Explicit contact fixture; the real accepted transaction and simulation are under test.
        ilyan.Xmm=world.PlayerXmm+1000;ilyan.Zmm=world.PlayerZmm;
        check(world.InteractNpc(0,NpcAction.Help).Accepted,"forge-real-ilyan-provisions-help");
        var mind=p.Social.Forge.Archive.Get("ilyan");
        check(mind.Known.Count==1&&mind.Known[0].Event.Kind==MemoryKind.Help&&mind.RelationshipTo("player").Gratitude==2000,"forge-real-help-observation-memory-relationship");
        check(p.Social.GetMemory(0).HelpfulActions==1&&p.Social.GetMemory(0).PositivePoints==8&&p.Social.Provisions==2,"forge-real-help-not-double-rewarded");
        world.Step();
        check(mind.DecisionState.Action==ForgeAction.Observe,"forge-gratitude-changes-later-core-action");
        string saved=p.SaveString();
        check(saved.StartsWith("AC17|")&&CharacterProgression.TryLoad(saved,out var restored),"forge-ac17-verified-save");
        CharacterProgression.TryLoad(saved,out restored);
        var loaded=new ArenaSimulation(71,restored,BigInteger.One,LootCatalog.Version1);
        check(world.ComputeWorldHash()==loaded.ComputeWorldHash(),"forge-village-full-world-readback");
        for(int i=0;i<40;i++)
        {
            world.Step();loaded.Step();
            check(world.ComputeWorldHash()==loaded.ComputeWorldHash(),"forge-replay-after-load-"+i);
        }
        var greeting=loaded.InteractNpc(0,NpcAction.Greet);
        check(greeting.Accepted&&greeting.Text.Contains("Proviant"),"forge-later-greeting-remembers-specific-help");
        check(restored.Social.Forge.Archive.Get("mara").Known.Count==0,"forge-actual-help-not-globally-known");
        foreach(bool hidden in new[]{false,true})
        {
            var crimeProfile=CharacterProgression.CreateEntryProfile();crimeProfile.EnterVillage();crimeProfile.Social.EnableForge();
            var crime=new ArenaSimulation(72,crimeProfile,BigInteger.One,LootCatalog.Version1);
            check(crime.CompleteArrivalScene(),"forge-crime-arrival-scene-witnessed-"+hidden);
            // Legal positions on either side of a real village building; only the Core sight query decides witnessing.
            Move(crime,0,-8700);Move(crime,-9000,-8700);
            var merchant=crime.Npcs[1];merchant.Xmm=-8000;merchant.Zmm=-8700;
            var guardNpc=crime.Npcs[2];guardNpc.Xmm=hidden?-16000:-7000;guardNpc.Zmm=-8700;
            check(crime.TakeCampRation().Accepted,"forge-local-theft-transaction-"+hidden);
            check(merchant.Mind.Known.Count==1&&merchant.Mind.Known[0].Origin==KnowledgeOrigin.Self,"forge-victim-remembers-actual-theft-"+hidden);
            check(guardNpc.Mind.Known.Count==(hidden?0:1),"forge-building-occlusion-gates-personal-knowledge-"+hidden);
            if(!hidden)check(guardNpc.Mind.Known[0].Origin==KnowledgeOrigin.Witnessed,"forge-guard-witness-provenance");
            var theft = merchant.Mind.Known.Single().Event;
            var decision = crimeProfile.Social.Forge.Archive.Events.Single(e => e.Context == "camp.decision.stolen");
            check(decision.CauseEventId == theft.Id && (hidden || guardNpc.Mind.Known.Single().Event.Id == theft.Id),
                  "causal-theft-decision-victim-and-visible-witness-share-one-id-" + hidden);
            var token=crimeProfile.SaveString();
            check(!crime.TakeCampRation().Accepted&&crimeProfile.SaveString()==token,"forge-rejected-repeat-produces-no-memory-"+hidden);
            check(CharacterProgression.TryLoad(token,out var afterCrime)&&afterCrime.Social.Forge.Archive.Get("dorn").Known.Count==(hidden?0:1),"forge-witness-versus-occluded-state-persists-"+hidden);
            for(int i=0;i<15;i++)crime.Step();
            merchant.Xmm=crime.PlayerXmm+1000;merchant.Zmm=crime.PlayerZmm;guardNpc.Xmm=hidden?-16000:-7000;guardNpc.Zmm=-8700;
            int prior=guardNpc.Mind.Known.Count;
            check(crime.InteractNpc(1,NpcAction.Rob).Accepted,"forge-personal-robbery-accepted-"+hidden);
            check(guardNpc.Mind.Known.Count==prior+(hidden?0:1),"forge-personal-robbery-respects-actual-building-sight-"+hidden);
        }
        VillageHeadingAfterReload(check);
        PilgrimAfterVillageMotion(check);
        PilgrimGateReplayTests.Run(check);
        VillageHealingAndPilgrimRelicCheckpoint(check);
        PilgrimFieldPauldronCheckpoint(check);
    }

    // Explicit deterministic contact fixtures; heal, travel, equip and saves use actual Core entry points.
    private static void VillageHealingAndPilgrimRelicCheckpoint(Action<bool,string> check)
    {
        var road=CompanionForgeTests.RescueFixture();
        road.Progression.Social.EnableForge();
        road.Progression.UseCombatV2();
        if(!road.RecruitHunter().Accepted)throw new Exception("hunter fixture");
        foreach(var loot in road.GroundLoot.ToArray()){
         HunterEncounterTests.Move(road,loot.Xmm,loot.Zmm);
         if(!road.TryTakeWorldLoot(loot))throw new Exception("loot fixture");
        }
        var p=road.Progression;
        for(int i=p.HungerStage;i<3;i++)p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect);
        p.TravelHunger(4,false);
        p.DiscoverHungerClue();
        if(!p.Village.UnlockOrselTeaches(p))throw new Exception("Mill quest fixture");
        p.Houses.Complete(VillagePlace.SickRoom);
        p.TravelHunger(2,false);
        p.Social.EnableForge();
        var village2=new ArenaSimulation(73,p,p.UnlockedCryptDepth,LootCatalog.Version1);
        if(village2.ArrivalScenePending)village2.CompleteArrivalScene();
        check(CharacterProgression.TryLoad(village2.SaveHealthCheckpoint(),out _),"village-before-lesson-canonical");
        long ox=VillageBuildRules.AskerXmm(VillagePlace.SickRoom),oz=VillageBuildRules.AskerZmm(VillagePlace.SickRoom);
        VillagePlaceTests.Walk(village2,ox+900,oz+500);
        check(village2.HelpOrsel(HealingCoursePath.Supplies).Accepted&&village2.LearnWundschluss().Accepted,"healing-lesson-real");
        check(CharacterProgression.TryLoad(village2.SaveHealthCheckpoint(),out _),"village-trained-canonical");
        HunterEncounterTests.Move(village2,0,-16000);
        var c=village2.Progression.Companion;
        c.Health=100;c.Xmm=c.PreviousXmm=village2.PlayerXmm+1000;c.Zmm=c.PreviousZmm=village2.PlayerZmm+501;
        var pre=village2.SaveHealthCheckpoint();
        check(CharacterProgression.TryLoad(pre,out _),"fixture-before-heal-canonical");
        var heal=village2.CastWundschluss();
        check(heal.Activated&&heal.Target==HealTargetKind.Companion,"healing-actual-companion-target");
        var saved=village2.SaveHealthCheckpoint();
        bool loadedOk=CharacterProgression.TryLoad(saved,out var loaded);
        check(loadedOk,"heading-roundtrip");
        if(!loadedOk)throw new InvalidOperationException("Healing heading checkpoint failed readback");
                {
         var cold=new ArenaSimulation(73,loaded,loaded.UnlockedCryptDepth,LootCatalog.Version1);
         check(cold.ResumeHealthCheckpoint()&&cold.FacingXbp==village2.FacingXbp&&cold.FacingZbp==village2.FacingZbp,"heading-cold-vector");
         HunterEncounterTests.Move(cold,0,ArenaSimulation.ReturnPassageZmm);
         var next=cold.TryTraversePassage();
         check(next!=null&&CharacterProgression.TryLoad(next.SaveHealthCheckpoint(),out _),"healing-travel-canonical");
        }
        var armor=CharacterProgression.CreateEntryProfile();armor.EnterVillage();armor.Social.EnableForge();armor.UseCombatV2();armor.Equipment.Enable(armor);
        foreach(var id in NachtvesperSet.Pieces){armor.Equipment.ClaimRegionalRelic(armor,id);armor.Equipment.SetRegionalRelicEquipped(id,true);}
        var walk=new ArenaSimulation(456,armor,armor.UnlockedCryptDepth,LootCatalog.Version4);
        walk.CompleteArrivalScene();
        walk.SetMoveInput(0,-10000);
        for(int i=0;i<10&&!walk.AtVillageCourtGate;i++)walk.Step();
        walk.SetMoveInput(0,0);walk.Step();
        check(walk.AtVillageCourtGate&&walk.TryBeginPilgrimWalk(),"pilgrim-full-armour-start");
        var before=walk.SaveHealthCheckpoint();
        check(!walk.TrySetRegionalRelicEquipped(RegionalRelic.N_Kuerass,false),"pilgrim-reject-remove-nachtvesper");
        check(CharacterProgression.TryLoad(walk.SaveHealthCheckpoint(),out var p2),"pilgrim-armor-save-valid");
        check(walk.SaveHealthCheckpoint()==before,"pilgrim-equipment-unchanged");
        walk.SetMoveInput(0,-10000);walk.Step();
        check(walk.Progression.PilgrimWalk.HasValue && walk.Progression.PilgrimWalk.Value.DistanceMm>0,"pilgrim-armoured-can-advance");
        walk.SetMoveInput(0,10000);
        for(int i=0;i<10 && walk.Progression.PilgrimWalk.Value.DistanceMm>0;i++)walk.Step();
        walk.SetMoveInput(0,0);
        check(walk.TryCancelPilgrimWalk() && !walk.Progression.PilgrimWalk.HasValue,"pilgrim-armoured-can-cancel");
        check(walk.TrySetRegionalRelicEquipped(RegionalRelic.N_Kuerass,false)&&CharacterProgression.TryLoad(walk.SaveHealthCheckpoint(),out _),"pilgrim-relic-removal-works-after-cancel");
    }

    private static void PilgrimFieldPauldronCheckpoint(Action<bool,string> check)
    {
        // Obtain the actual field pauldron with the same knight encounter/loot API as the equipment regression.
        var p = CharacterProgression.CreateEntryProfile();
        p.Equipment.Enable(p);
        var crypt = new ArenaSimulation(77,p,1,LootCatalog.Version1);
        var enemy = crypt.Monsters.Find(m=>m.Id==2);
        HunterEncounterTests.Move(crypt,enemy.Xmm,enemy.Zmm);
        for(int i=0;i<300&&!enemy.IsDead;i++)
        {
            crypt.ActivateSkill(0); crypt.ActivateSkill(3); crypt.ActivateSkill(1); crypt.Step();
        }
        check(enemy.IsDead,"pilgrim-pauldron-real-knight-defeated");
        HunterEncounterTests.Move(crypt,enemy.Xmm,enemy.Zmm);
        for(int i=0;i<10&&!p.Equipment.FieldPauldronOwned;i++)crypt.TryCollectLoot();
        check(p.Equipment.FieldPauldronOwned&&p.EnterVillage(),"pilgrim-pauldron-legitimate-owned-receipt");
        p.Social.EnableForge();p.UseCombatV2();
        foreach(var id in NachtvesperSet.Pieces)
        { p.Equipment.ClaimRegionalRelic(p,id);p.Equipment.SetRegionalRelicEquipped(id,true); }
        var walk=new ArenaSimulation(77,p,p.UnlockedCryptDepth,LootCatalog.Version4);
        walk.CompleteArrivalScene();
        walk.SetMoveInput(0,-10000);
        for(int i=0;i<10&&!walk.AtVillageCourtGate;i++)walk.Step();
        walk.SetMoveInput(0,0);walk.Step();
        check(walk.AtVillageCourtGate&&walk.TryBeginPilgrimWalk(),"pilgrim-pauldron-walk-start");
        string before=walk.SaveHealthCheckpoint();
        check(CharacterProgression.TryLoad(before,out _),"pilgrim-pauldron-before-canonical");
        check(!walk.TrySetFieldPauldronEquipped(true),"pilgrim-pauldron-block-equip");
        check(walk.SaveHealthCheckpoint()==before&&CharacterProgression.TryLoad(before,out _),"pilgrim-pauldron-preserve-checkpoint");
        if(walk.Progression.PilgrimWalk.HasValue && walk.Progression.PilgrimWalk.Value.DistanceMm==0)
            check(walk.TryCancelPilgrimWalk(),"pilgrim-pauldron-cancel");
        check(walk.TrySetFieldPauldronEquipped(true)&&CharacterProgression.TryLoad(walk.SaveHealthCheckpoint(),out _),"pilgrim-pauldron-allowed-after-cancel");
    }

    // #878. A client without a pilgrim reader keeps the opaque path while
    // advancing the real village. Pin both saves from the same parked step.
    private static void PilgrimAfterVillageMotion(Action<bool, string> check)
    {
        const ulong seed = 0xA11CE2026UL;
        const string key = OpenWorldPilotPilgrimWalk.Id;
        var profile = CharacterProgression.CreateEntryProfile();
        check(profile.EnterVillage(), "pilgrim-age-enter");
        profile.Social.EnableForge();
        check(new ArenaSimulation(seed, profile).CompleteArrivalScene(), "pilgrim-age-dialogue");
        profile.UseCombatV2();

        CharacterProgression Read(string bytes)
        {
            if (!CharacterProgression.TryLoad(bytes, out var saved) || saved.SaveString() != bytes)
                throw new InvalidOperationException("Village changed during canonical read");
            return saved;
        }
        ArenaSimulation Cold(string bytes)
        {
            var p = Read(bytes);
            var game = new ArenaSimulation(seed, p, p.UnlockedCryptDepth, LootCatalog.Version4);
            if (!game.ResumeHealthCheckpoint()) throw new InvalidOperationException("Village health missing");
            return game;
        }
        var game = Cold(profile.SaveString());
        string earlier = game.SaveHealthCheckpoint();
        game.SetMoveInput(0, -10000);
        for (int i = 0; i < 10 && !game.AtVillageCourtGate; ++i) game.Step();
        game.SetMoveInput(0, 0);
        game.Step();
        var parked = game.SaveHealthCheckpoint();
        check(game.AtVillageCourtGate && game.TryBeginPilgrimWalk(), "pilgrim-age-begin");
        game.SetMoveInput(0, -10000);
        for (int i = 0; i < 11; ++i) game.Step();
        string live = game.SaveHealthCheckpoint();
        var savedWalk = Read(live);
        check(savedWalk.PilgrimWalk.HasValue && savedWalk.PilgrimWalk.Value.DistanceMm > 0 &&
            Cold(live).SaveHealthCheckpoint() == live, "pilgrim-age-live-path");
        check(savedWalk.TryGetSection(key, out var token), "pilgrim-age-section");

        string Carry(string checkpoint, string value)
        {
            var p = Read(checkpoint);
            p.SetSection(key, value);
            return p.SaveString();
        }
        check(!CharacterProgression.TryLoad(Carry(earlier, token), out _), "pilgrim-age-reject-future-path");
        var other = Cold(earlier);
        other.SetMoveInput(10000, 0);
        for (int i = 0; i < 12 && other.CurrentTick < game.CurrentTick; i++) other.Step();
        check(other.CurrentTick == game.CurrentTick, "pilgrim-age-same-tick-control");
        check(!CharacterProgression.TryLoad(Carry(other.SaveHealthCheckpoint(), token), out _),
            "pilgrim-age-reject-conflicting-same-tick");
        var next = Cold(parked);
        next.SetMoveInput(10000, 0);
        next.Step();
        next.SetMoveInput(0, 0);
        next.Step();
        var advanced = next.SaveHealthCheckpoint();
        check(next.CurrentTick > game.CurrentTick && next.PlayerXmm != game.PlayerXmm &&
            next.Progression.Social.Forge.ProcessedTicks > savedWalk.Social.Forge.ProcessedTicks,
            "pilgrim-age-village-advanced");
        check(!CharacterProgression.TryLoad(Carry(advanced, token + ";"), out _),
            "pilgrim-age-reject-malformed-stale-path");
        string carried = Carry(advanced, token);
        check(CharacterProgression.TryLoad(carried, out var parsed) && parsed.SaveString() == carried &&
            !parsed.PilgrimWalk.HasValue, "pilgrim-age-read-newer-village");
        var resumed = Cold(carried);
        var control = Cold(advanced);
        check(!resumed.Progression.TryGetSection(key, out _) &&
            resumed.SaveHealthCheckpoint() == control.SaveHealthCheckpoint() &&
            resumed.ComputeWorldHash() == control.ComputeWorldHash(), "pilgrim-age-consume-only-stale-path");
        foreach (var actor in new[] { resumed, control })
        {
            actor.SetMoveInput(10000, 0);
            actor.Step();
        }
        check(resumed.ComputeWorldHash() == control.ComputeWorldHash() &&
            resumed.SaveHealthCheckpoint() == control.SaveHealthCheckpoint(), "pilgrim-age-next-tick-identical");
    }

    // Exercise a real input sequence. No fixture sets the actor's pose or its heading.
    private static void VillageHeadingAfterReload(Action<bool, string> check)
    {
        const ulong seed = 0xA11CE2026UL;
        const string key = "village.facing";
        var profile = CharacterProgression.CreateEntryProfile();
        check(profile.EnterVillage(), "village-heading-enter");
        profile.Social.EnableForge();
        check(new ArenaSimulation(seed, profile).CompleteArrivalScene(), "village-heading-arrival");
        profile.UseCombatV2();

        ArenaSimulation Cold(string bytes)
        {
            if (!CharacterProgression.TryLoad(bytes, out var saved) || saved.SaveString() != bytes)
                throw new InvalidOperationException("Village heading lost a valid checkpoint.");
            var game = new ArenaSimulation(seed, saved, saved.UnlockedCryptDepth, LootCatalog.Version4);
            if (!game.ResumeHealthCheckpoint()) throw new InvalidOperationException("Village health readback failed.");
            return game;
        }

        string start = profile.SaveString();
        check(ArenaSimulation.TickMs == 100 && !profile.TryGetSection(key, out _),
            "village-heading-legacy-default-without-extension");
        foreach (var axis in new[] { (10000, 0), (-10000, 0), (0, -10000), (8191, -4093), (-142, 141) })
        {
            var warm = Cold(start);
            warm.SetMoveInput(10000, 0);
            for (int i = 0; i < 10; ++i) warm.Step();
            warm.SetMoveInput(axis.Item1, axis.Item2);
            warm.Step();
            warm.SetMoveInput(0, 0);
            for (int i = 0; i < 3; ++i) warm.Step();
            long x = warm.PlayerXmm, z = warm.PlayerZmm;
            var bytes = warm.SaveHealthCheckpoint();
            var cold = Cold(bytes);
            check(warm.IsVillage && cold.FacingXbp == warm.FacingXbp && cold.FacingZbp == warm.FacingZbp &&
                cold.ComputeWorldHash() == warm.ComputeWorldHash() && cold.SaveHealthCheckpoint() == bytes,
                "village-heading-cold-read-" + axis);
            var nested = Convert.FromBase64String(cold.Progression.Social.Forge.Checkpoint);
            check(nested.Length == 324 && nested[0] == 1 && nested[1] == 0 && nested[2] == 0 && nested[3] == 0,
                "village-heading-keeps-forge-v1-" + axis);
            warm.Step();
            cold.Step();
            check(cold.PlayerXmm == x && cold.PlayerZmm == z && warm.StartDodge(0, 0) && cold.StartDodge(0, 0),
                "village-heading-no-stale-input-" + axis);
            for (int i = 0; i < CombatV2Rules.Dodge.Total + 2; ++i)
            {
                warm.Step();
                cold.Step();
                check(cold.CurrentTick == warm.CurrentTick && cold.PlayerXmm == warm.PlayerXmm &&
                    cold.PlayerZmm == warm.PlayerZmm && cold.ComputeWorldHash() == warm.ComputeWorldHash() &&
                    cold.SaveHealthCheckpoint() == warm.SaveHealthCheckpoint(),
                    "village-heading-neutral-dodge-replay-" + axis + "-" + i);
            }
            check(cold.PlayerXmm != x || cold.PlayerZmm != z, "village-heading-roll-moves-" + axis);
        }

        var moving = Cold(start);
        moving.SetMoveInput(10000, 0);
        moving.Step();
        moving.SetMoveInput(0, 0);
        moving.Step();
        var east = Cold(moving.SaveHealthCheckpoint());
        check(east.Progression.TryGetSection(key, out string token), "village-heading-east-saved");
        moving.SetMoveInput(-10000, 0);
        moving.Step();
        moving.SetMoveInput(0, 0);
        moving.Step();
        // An older writer advances the Forge token and passes through unknown sections.
        check(CharacterProgression.TryLoad(moving.SaveHealthCheckpoint(), out var later), "village-heading-next-save");
        later.SetSection(key, token);
        var resumed = Cold(later.SaveString());
        check(resumed.CurrentTick == moving.CurrentTick && resumed.PlayerXmm == moving.PlayerXmm &&
            resumed.FacingXbp == 0 && resumed.FacingZbp == 10000, "village-heading-stale-extension-never-drives-pose");
        resumed.SaveHealthCheckpoint();
        check(!resumed.Progression.TryGetSection(key, out _), "village-heading-stale-extension-retired");
        later.SetSection(key, token + ",0");
        check(!CharacterProgression.TryLoad(later.SaveString(), out _), "village-heading-malformed-extension-rejected");
        east.PrepareVillagePlayerRestart();
        var restart = Cold(east.SaveHealthCheckpoint());
        check(restart.FacingXbp == 0 && restart.FacingZbp == 10000 && !restart.Progression.TryGetSection(key, out _),
            "village-heading-explicit-restart-clears-heading");
    }

    private static void Move(ArenaSimulation world,long x,long z)
    {
        for(int i=0;i<200;i++)
        {
            long dx=x-world.PlayerXmm,dz=z-world.PlayerZmm;
            if(Math.Abs(dx)<500&&Math.Abs(dz)<500){world.SetMoveInput(0,0);return;}
            world.SetMoveInput(Math.Abs(dx)<500?0:Math.Sign(dx)*10000,Math.Abs(dz)<500?0:Math.Sign(dz)*10000);world.Step();
        }
        throw new Exception("Witness test route failed");
    }
}
