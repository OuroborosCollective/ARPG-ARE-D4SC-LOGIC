using System;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;

public static class ChainInputTests
{
    public static void Run(Action<bool, string> check)
    {
        BufferPhases(check);
        HoldBoundary(check);
        SteeringKeepsTheChainAndWalkingOffStartsOver(check);
        HumanTapRhythms(check);
    }

    private static ArenaSimulation World()
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        var world = new ArenaSimulation(899, p, 1, LootCatalog.Version3);
        foreach (var monster in world.Monsters)
        { monster.Xmm = 20000; monster.Zmm = 20000; monster.AttackCooldownTicks = 100000; }
        return world;
    }

    private static void BufferPhases(Action<bool, string> check)
    {
        for (int slot = 0; slot <= 1; slot++)
        {
            int duration = slot == 0 ? CombatV2Rules.Primary(null).Total : CombatV2Rules.Heavy(null).Total;
            for (int tapTick = 0; tapTick < duration; tapTick++)
            {
                var world = World();
                var chain = new StandingMeleeChain();
                chain.Observe(world, false);
                check(world.ActivateSkill(slot).Activated && chain.Accept(world, slot) == 0,
                    "chain-phase-fixture-" + slot + "-" + tapTick);
                for (int tick = 0; tick < tapTick; tick++) world.Step();
                bool eligible = world.ActionPhase == CombatPhase.Active || world.ActionPhase == CombatPhase.Recovery;
                ulong hash = world.ComputeWorldHash();
                string save = world.Progression.SaveString();
                int stamina = world.Stamina, focus = world.Resource;
                check(chain.Buffer(world, slot) == eligible && chain.Buffer(world, slot) == eligible,
                    "chain-buffers-impact-and-all-recovery-" + slot + "-" + tapTick);
                check(!chain.Buffer(world, 1 - slot) && chain.TakeReady(world) == -1 &&
                    world.ComputeWorldHash() == hash && world.Progression.SaveString() == save &&
                    world.Stamina == stamina && world.Resource == focus,
                    "chain-tap-is-one-matching-input-not-authority-" + slot + "-" + tapTick);
                while (world.ActionKind != CombatActionKind.None) world.Step();
                chain.Observe(world, false);
                check(chain.TakeReady(world) == (eligible ? slot : -1) && chain.TakeReady(world) == -1,
                    "chain-tap-consumed-once-only-after-action-" + slot + "-" + tapTick);
                if (!eligible) continue;
                stamina = world.Stamina; focus = world.Resource;
                check(world.ActivateSkill(slot).Activated && chain.Accept(world, slot) == 1 &&
                    world.Stamina == stamina - world.CurrentActionTiming.Stamina &&
                    world.Resource == focus - SkillCatalog.Get(slot).FocusCost && world.ActionSequence == 2,
                    "chain-follow-up-core-authorizes-and-charges-once-" + slot + "-" + tapTick);
            }
        }
    }

    // Owner 2026-12-12 (#324): the stick only steers. A tap during a steered strike stays buffered and plays as the next
    // stroke, a short step between two strokes keeps the chain, and only walking off more than WalkOffMm starts it over.
    private static void SteeringKeepsTheChainAndWalkingOffStartsOver(Action<bool, string> check)
    {
        var world = World();
        var chain = new StandingMeleeChain();
        chain.Observe(world, false);
        check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 0, "chain-steered-strike-fixture");
        for (int tick = 0; tick < CombatV2Rules.Primary(null).Startup + 1; tick++) world.Step(); // to the impact tick
        check(world.ActionPhase == CombatPhase.Active && chain.Buffer(world, 0), "chain-steered-strike-has-early-tap");
        long before = world.PlayerZmm;
        world.SetMoveInput(0, 10000);
        while (world.ActionKind != CombatActionKind.None) { world.Step(); chain.Observe(world, false); }
        check(world.PlayerZmm > before && world.ActionSequence == 1 && chain.TakeReady(world) == 0 && chain.TakeReady(world) == -1,
            "chain-steering-keeps-the-strike-and-its-follow-up");
        check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 1, "chain-steered-follow-up-is-the-second-stroke");

        while (world.ActionKind != CombatActionKind.None) { world.Step(); chain.Observe(world, false); }
        long stepX = world.PlayerXmm, stepZ = world.PlayerZmm;
        world.Step(); chain.Observe(world, false);
        long step = System.Math.Abs(world.PlayerZmm - stepZ) + System.Math.Abs(world.PlayerXmm - stepX);
        check(step > 0 && step < StandingMeleeChain.WalkOffMm && world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 2,
            "chain-a-short-step-between-strokes-keeps-the-chain");

        while (world.ActionKind != CombatActionKind.None) { world.Step(); chain.Observe(world, false); }
        long walkX = world.PlayerXmm, walkZ = world.PlayerZmm;
        for (int tick = 0; tick < 3; tick++) { world.Step(); chain.Observe(world, false); }
        world.SetMoveInput(0, 0);
        long walked = System.Math.Abs(world.PlayerZmm - walkZ) + System.Math.Abs(world.PlayerXmm - walkX);
        check(walked > StandingMeleeChain.WalkOffMm && world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 0,
            "chain-walking-off-between-strokes-starts-over");
    }

    private static void HoldBoundary(Action<bool, string> check)
    {
        foreach (int idleTicks in new[] { 4, 5, 6 })
        {
            var world = World();
            var chain = new StandingMeleeChain();
            chain.Observe(world, false);
            check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 0,
                "chain-hold-fixture-" + idleTicks);
            while (world.ActionKind != CombatActionKind.None) world.Step();
            for (int tick = 0; tick < idleTicks; tick++) { world.Step(); chain.Observe(world, false); }
            check(!chain.Buffer(world, 0), "chain-idle-tap-is-not-buffered-" + idleTicks);
            check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == (idleTicks <= 5 ? 1 : 0),
                "chain-holds-through-five-ticks-not-six-" + idleTicks);
        }
    }

    // Use real catalog receipts, never fabricated weapon stats or direct equipment field assignments.
    private static void Equip(ArenaSimulation world, WeaponFamily family, bool twoHanded)
    {
        var p = world.Progression;
        p.Equipment.Enable(p);
        for (ulong seed = 1; seed <= 20000; seed++)
        {
            var receipt = LootCatalog.Version3.Generate(seed, 1, 1, 3, 3, p.LifetimeKills + 1);
            var weapon = p.Equipment.ForItem(receipt);
            if (weapon == null || weapon.Definition.Family != family || weapon.Definition.TwoHanded != twoHanded) continue;
            p.RecordKill();
            if (!p.CollectItem(receipt) || !world.TryEquipWeapon(receipt.KillOrdinal))
                throw new Exception("Rejected chain equipment fixture " + family);
            return;
        }
        throw new Exception("Missing chain equipment fixture " + family + "/" + twoHanded);
    }

    private static void HumanTapRhythms(Action<bool, string> check)
    {
        var profiles = new[]
        {
            (WeaponFamily.Sword, false), (WeaponFamily.Sword, true), (WeaponFamily.Axe, true),
            (WeaponFamily.Dagger, false), (WeaponFamily.Axe, false), (WeaponFamily.Mace, false),
            (WeaponFamily.Mace, true), (WeaponFamily.Spear, true), (WeaponFamily.Staff, true)
        };
        foreach (var profile in profiles)
        foreach (int interval in new[] { 6, 9 })
        {
            var world = World();
            Equip(world, profile.Item1, profile.Item2);
            string name = profile.Item1 + (profile.Item2 ? "-2h" : "-1h") + "-" + interval;
            var chain = new StandingMeleeChain();
            var taps = new Queue<int>();
            int accepted = 0, sent = 0;
            // Slow weapons can still be winding up on a periodic tap; those taps must remain rejected.
            // Mirror ArenaRuntime's Observe -> TakeReady -> queued taps -> ActivateSkill -> Accept -> Step.
            for (int tick = 0; tick < 60; tick++)
            {
                if (tick % interval == 0 && accepted < 3) { taps.Enqueue(0); sent++; }
                chain.Observe(world, false);
                int followUp = chain.TakeReady(world);
                while (followUp >= 0 || taps.Count > 0)
                {
                    int slot = followUp >= 0 ? followUp : taps.Dequeue();
                    followUp = -1;
                    if (chain.Buffer(world, slot)) continue;
                    ulong before = world.ComputeWorldHash();
                    var outcome = world.ActivateSkill(slot);
                    if (!outcome.Activated)
                    {
                        check(world.ActionPhase == CombatPhase.Windup && world.ComputeWorldHash() == before,
                            "chain-rhythm-windup-tap-is-rejected-without-mutation-" + name + "-" + tick);
                        continue;
                    }
                    int stage = chain.Accept(world, slot);
                    Console.WriteLine("CHAIN_ACCEPT " + name + " tick=" + world.CurrentTick +
                        " sequence=" + world.ActionSequence + " stage=" + stage);
                    check(stage == accepted && world.ActionSequence == (ulong)(accepted + 1),
                        "chain-rhythm-three-ordered-stages-" + name + "-" + accepted);
                    accepted++;
                }
                world.Step();
            }
            check(accepted == 3 && world.ActionKind == CombatActionKind.None && chain.TakeReady(world) == -1,
                "chain-rhythm-three-accepted-strokes-never-auto-repeat-" + name);
            if (world.CurrentActionTiming.Total <= interval)
                check(sent == 3, "chain-rhythm-three-taps-suffice-for-fast-weapon-" + name);
        }
    }
}
