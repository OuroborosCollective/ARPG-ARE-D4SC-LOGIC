using System;
using AreArpg.Core;

internal static class Program
{
    private static int _checks;

    private static void TestSelectedWorldPickup()
    {
        var world = new ArenaSimulation(123, CharacterProgression.CreateEntryProfile(), 1, LootCatalog.Version2);
        var first = new LootState { Id = 1001, Xmm = world.PlayerXmm, Zmm = world.PlayerZmm, WeaponBonus = 11 };
        var second = new LootState { Id = 1002, Xmm = world.PlayerXmm, Zmm = world.PlayerZmm, WeaponBonus = 12 };
        world.GroundLoot.Add(first);
        world.GroundLoot.Add(second);
        var firstBag = LootCatalog.Version2.Supply(123, 1, 1, 1, 0, 1);
        var secondBag = LootCatalog.Version2.Supply(123, 1, 2, 2, 0, 2);
        world.Progression.Supplies.Add(firstBag, world.PlayerXmm, world.PlayerZmm);
        world.Progression.Supplies.Add(secondBag, world.PlayerXmm, world.PlayerZmm);
        var selected = world.Progression.Supplies.Ground[1];
        Require(world.TryTakeWorldSupply(selected) && world.LastSupply == secondBag &&
            world.Progression.Supplies.Ground.Count == 1 && world.GroundLoot.Contains(first), "world-tap-selected-bag-not-weapon");
        Require(!world.TryTakeWorldSupply(selected) && world.Progression.Supplies.Ground.Count == 1, "world-tap-stale-bag-does-not-take-another");
        Require(world.TryTakeWorldLoot(second) && !world.GroundLoot.Contains(second) &&
            world.GroundLoot.Contains(first), "world-tap-selected-loot-not-nearest");
        Require(!world.TryTakeWorldLoot(second) && world.GroundLoot.Contains(first), "world-tap-stale-loot-does-not-take-another");
    }


    private static void Require(bool expression, string name)
    {
        _checks++;
        if (!expression) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length != 0)
            {
                if (args.Length == 1 && args[0] == "--duel-target-lock-880") { DuelTargetLock880Tests.Run(Require); Console.WriteLine("ALL PASS: " + _checks + " scoped lock Core assertions"); return 0; }
                if (args.Length == 1 && args[0] == "--duel-target-observation-880") { DuelTargetObservation880.Run(Require); Console.WriteLine("ALL PASS: " + _checks + " scoped public Core assertions"); return 0; }
                if (args.Length == 1 && args[0] == "--combat-benchmark") return CombatBenchmark.Run();
                if (args.Length == 1 && args[0] == "--combat-sensitivity") return CombatBenchmark.RunSensitivity();
                if (args.Length == 1 && args[0] == "--woodland-generic-pauldron") return WoodlandGenericPauldronTests.Diagnose();
                if (args.Length == 1 && args[0] == "--pilot-encounter-matrix")
                {
                    PilotEncounterMatrixTests.Run(Require, true);
                    Console.WriteLine("ALL PASS: " + _checks + " authored pilot encounter matrix assertions");
                    return 0;
                }
                throw new ArgumentException("Expected no arguments, --combat-benchmark, --combat-sensitivity, --woodland-generic-pauldron, --pilot-encounter-matrix, --duel-target-lock-880 or --duel-target-observation-880.");
            }
            WoodlandDensityTests.Run(Require);
            TestMath();
            LongRoadMovementTests.Run(Require);
            TestReplay();
            TestCollisionAndMovement();
            TestCombatLootAndCooldown();
            TestAiAndDeath();
            TestGameOverPickupGate();
            ProgressionTests.Run(Require);
            MasteryTests.Run(Require);
            CryptLoopTests.Run(Require);
            ChapterTwoTests.Run(Require);
            CheckpointTests.Run(Require);
            PracticeWorldTests.Run(Require);
            NpcSocialTests.Run(Require);
            CoinDenominationTests.Run(Require);
            WeaponMasteryTests.Run(Require);
            WeaponProfileTests.Run(Require);
            NpcSpeechTests.Run(Require);
            NpcCalmTests.Run(Require);
            ArrivalSceneTests.Run(Require);
            CourtTests.Run(Require);
            SerachEmberTests.Run(Require);
            SerachTradeTests.Run(Require);
            SettlementRulesTests.Run(Require);
            HealingFlaskTests.Run(Require);
            FlaskUpgradeTests.Run(Require);
            GlockenlaterneTests.Run(Require);
            TotenhainMemorialTests.Run(Require);
            SerachCourtReturnTests.Run(Require);
            CourtCompanionTests.Run(Require);
            KilnYardTests.Run(Require);
            SerachLoreTests.Run(Require);
            SerachPersonTests.Run(Require);
            SerachFlameTests.Run(Require);
            SerachIntegrationTests.Run(Require);
            WorldHashRevisionTests.Run(Require);
            TestSelectedWorldPickup();
            AschbeterTests.Run(Require);
            OssuaryWalkTests.Run(Require);
            AschenwachtGearTests.Run(Require);
            NachtvesperTests.Run(Require);
            HunterCantorTests.Run(Require);
            ThreeOrderSetTests.Run(Require);
            CampDecisionTests.Run(Require);
            CausalCampSliceTests.Run(Require);
            CausalKnowledgeGraphTests.Run(Require);
            CausalRegressionTests.Run(Require);
            LearningEvidenceTests.Run(Require);
            ShadowEvaluationTests.Run(Require);
            OfflineNeuralTests.Run(Require);
            ChainInputTests.Run(Require);
            CombatV2Tests.Run(Require);
            DuelTargetLock880Tests.Run(Require);
            HealingCourseTests.Run(Require);
            LivingChronicleTests.Run(Require);
            SupplyTheftTests.Run(Require);
            LootAffixTests.Run(Require);
            LootV2Tests.Run(Require);
            GlutLootTests.Run(Require);
            SchwarzLootTests.Run(Require);
            SkillContractTests.Run(Require);
            CombatStatsTests.Run(Require);
            PracticeRuleTests.Run(Require);
            EntryJourneyTests.Run(Require);
            HungerJourneyTests.Run(Require);
            BorderlandVisitTests.Run(Require);
            AuthoredHungerTests.Run(Require);
            HunterEncounterTests.Run(Require);
            WaysideBorderlandSaveTests.Run(Require);
            KillCheckpointTests.Run(Require);
            ChapterSweepTests.Run(Require);
            PassageCrawlTests.Run(Require);
            WalkthroughTests.Run(Require);
            RoadReportTests.Run(Require);
            InvestigationJourneyTests.Run(Require);
            RattlerEncounterTests.Run(Require);
            CryptDungeonTests.Run(Require);
            WoodlandTests.Run(Require);
            WoodlandRidgeTrailTests.Run(Require);
            WoodlandGenericPauldronTests.Run(Require);
            WoodlandTokenCollisionTests.Run(Require);
            WeaponEquipmentTests.Run(Require);
            PersonalCognitionTests.Run(Require);
            NpcForgeTests.Run(Require);
            NpcForgeIntegrationTests.Run(Require);
            CompanionForgeTests.Run(Require);
            CompanionRestartTests.Run(Require);
            AschenzollTests.Run(Require);
            FjordWorldTests.Run(Require);
            NordwechselTests.Run(Require);
            ForgePolicyTests.Run(Require);
            CausalPolicyTests.Run(Require);
            ForgePopulationTests.Run(Require);
            JourneyPilotTests.Run(Require);
            ImmergruenTests.Run(Require);
            ImmergruenCastleTests.Run(Require);
            RouteEncounterTests.Run(Require);
            WaysideGroupTests.Run(Require);
            WorldSkyClockTests.Run(Require);
            WorldHorizonSiteTests.Run(Require);
            VillageHeroLayoutTests.Run(Require);
            SaveSectionTests.Run(Require);
            ResourceLandVestibuleTests.Run(Require);
            RegionNetworkTests.Run(Require);
            DungeonBuilderTests.Run(Require);
            CryptRoomNetworkTests.Run(Require);
            GeneratedWalkwayRevisionTests.Run(Require);
            BonusFloorTests.Run(Require);
            QuestContentTests.Run(Require);
            MonsterRoleTests.Run(Require);
            MonsterTacticsTests.Run(Require);
            AttackTokenTests.Run(Require);
            EnemyFamilyTests.Run(Require);
            CraftingTests.Run(Require);
            CompanionDefeatTests.Run(Require);
            VillageServicesTests.Run(Require);
            VillageEconomyTests.Run(Require);
            VillageProductionTests.Run(Require);
            VillageEconomyMigrationTests.Run(Require);
            VillageEconomyCommunityTests.Run(Require);
            VillageEconomyJourneyTests.Run(Require);
            VillageEconomyErrandTests.Run(Require);
            VillagePlaceTests.Run(Require);
            WildwoodFightTests.Run(Require);
            PilotEncounterMatrixTests.Run(Require);
            JewelryTests.Run(Require);
        VillageBuildingSiteTests.Run(Require);
            Console.WriteLine("ALL PASS: " + _checks + " deterministic core assertions");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void TestMath()
    {
        Require(FixedMath.IntegerSqrt(0) == 0, "sqrt-zero");
        Require(FixedMath.IntegerSqrt(long.MaxValue) == 3037000499L, "sqrt-long-max-overflow-safe");
        Require(FixedMath.IntegerSqrt(81) == 9 && FixedMath.IntegerSqrt(80) == 8, "sqrt-floor");
        bool crit;
        long damage = FixedMath.Damage(100, 10000, 220, 2500, 0, 0, new DeterministicRng(1), out crit);
        Require(damage == 152 && !crit, "wolfram-fixed-point-reference-152");
    }

    private static void TestReplay()
    {
        var a = new ArenaSimulation(0xBEEF1234UL);
        var b = new ArenaSimulation(0xBEEF1234UL);
        for (int t = 0; t < 150; t++)
        {
            long x = t < 20 ? 10000 : (t < 40 ? -10000 : 0);
            long z = t < 35 ? 10000 : 0;
            a.SetMoveInput(x, z); b.SetMoveInput(x, z);
            if (t % 7 == 0) { a.ActivateSkill(0); b.ActivateSkill(0); }
            if (t % 17 == 0) { a.ActivateSkill(2); b.ActivateSkill(2); }
            if (t % 19 == 0) { a.TryCollectLoot(); b.TryCollectLoot(); }
            a.Step(); b.Step();
            Require(a.ComputeWorldHash() == b.ComputeWorldHash(), "replay-tick-" + t);
        }
        a.SetMoveInput(0, 0);
        b.SetMoveInput(-10000, 0);
        a.Step();
        b.Step();
        Require(a.ComputeWorldHash() != b.ComputeWorldHash(), "different-input-different-state");
    }

    private static void TestCollisionAndMovement()
    {
        var singleStep = new ArenaSimulation(0xBEEFUL);
        singleStep.SetMoveInput(10000, 0);
        singleStep.Step();
        Require(singleStep.PlayerXmm > 0, "smoke-single-step-moves-player");
        Require(ArenaSimulation.TickMs == 100, "smoke-simulation-step-is-100-ms");

        var world = new ArenaSimulation(42);
        Require(!world.CanStand(7000, 7000), "pillar-blocked");
        Require(!world.CanStand(28000, 0), "arena-outside-blocked");
        Require(world.CanStand(0, 0), "spawn-walkable");
        world.SetMoveInput(10000, 0);
        world.Step();
        Require(world.PlayerXmm > 0, "player-moves");
        world.SetMoveInput(10000, 10000);
        for (int t = 0; t < 120; t++)
        {
            world.Step();
            Require(world.CanStand(world.PlayerXmm, world.PlayerZmm), "collision-tick-" + t);
        }
    }

    private static void TestCombatLootAndCooldown()
    {
        var world = new ArenaSimulation(100);
        MonsterState monster = world.Monsters[0];
        monster.Xmm = 1000; monster.Zmm = 0; monster.Health = 1;
        SkillResult attack = world.ActivateSkill(0);
        Require(attack.Activated && attack.Kills == 1 && monster.IsDead, "real-hit-kills-monster");
        Require(world.GroundLoot.Count == 1 && world.Kills == 1, "one-drop-on-kill");
        world.ActivateSkill(0);
        Require(world.GroundLoot.Count == 1 && world.Kills == 1, "no-duplicate-loot");
        Require(world.TryCollectLoot(), "loot-pickup-in-range");
        Require(world.WeaponBonus == 8 && world.LootCollected == 1 && world.GroundLoot.Count == 0,
            "pickup-upgrades-weapon-once");
        Require(!world.TryCollectLoot(), "no-second-pickup");
        SkillResult distantAttack = world.ActivateSkill(1);
        Require(!distantAttack.Activated && world.Resource == 100, "no-cost-for-missed-cast");
        int oldHealth = world.PlayerHealth;
        SkillResult guard = world.ActivateSkill(2);
        Require(guard.Activated && world.PlayerHealth >= oldHealth, "guard-available");
        Require(!world.ActivateSkill(2).Activated, "guard-cooldown-enforced");
        for (int i = 0; i < 50; i++) world.Step();
        Require(world.Cooldowns[2] == 0, "cooldown-decrements-on-ticks");
    }

    private static void TestAiAndDeath()
    {
        var world = new ArenaSimulation(65);
        world.SetMoveInput(0, 0);
        int healthBefore = world.PlayerHealth;
        long startMonsterX = world.Monsters[0].Xmm;
        for (int i = 0; i < 200; i++) world.Step();
        Require(world.Monsters[0].Xmm != startMonsterX, "monster-ai-pursues");
        Require(world.PlayerHealth < healthBefore, "monster-ai-damages-player");
        Require(world.GameOver && world.PlayerHealth == 0, "game-over-at-zero-hp");
        Require(!world.ActivateSkill(0).Activated, "cannot-attack-when-dead");
    }
    private static void TestGameOverPickupGate()
    {
        var world = new ArenaSimulation(78);
        MonsterState first = world.Monsters[0];
        first.Xmm = 1000;
        first.Zmm = 0;
        first.Health = 1;
        Require(world.ActivateSkill(0).Kills == 1 && world.GroundLoot.Count == 1,
            "dead-pickup-fixture-has-real-drop");
        world.Monsters[1].Xmm = 1200;
        world.Monsters[1].Zmm = 0;
        world.Monsters[2].Xmm = -1200;
        world.Monsters[2].Zmm = 0;
        for (int i = 0; i < 300 && !world.GameOver; i++) world.Step();
        Require(world.GameOver, "dead-pickup-fixture-reaches-real-death");
        Require(!world.TryCollectLoot(), "dead-player-cannot-collect-loot");
        Require(world.GroundLoot.Count == 1 && world.LootCollected == 0 && world.WeaponBonus == 0,
            "dead-pickup-cannot-change-loot-state");
    }

}
