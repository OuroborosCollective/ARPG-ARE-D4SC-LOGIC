using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;

// #880: public-Core observation ONLY. Free attacks intentionally reacquire at impact.
// The explicit target input has its own Core tests; this probe exercises only historical free input.
// Fixture mutates only initial positions/recovery of existing spawned actors, before Start.
internal static class DuelTargetObservation880
{
    private sealed class Observation
    {
        public int AcceptedId, HitId = -1, Damage, BeforeA, BeforeB, AfterA, AfterB;
        public long AcceptedX, AcceptedZ, FacingAtImpactX, FacingAtImpactZ;
        public string Trace, Save, Gear;
        public int ImpactTicks, ImpactRecords;
    }

    private static LootItem CanonicalHand(CharacterProgression p, WeaponFamily family)
    {
        for (ulong seed = 0; seed < 10000; seed++)
        {
            var item = LootCatalog.Version1.Generate(seed, 1, 1, 1, 0, p.LifetimeKills + 1);
            var gear = new WeaponItem(item);
            if (gear.Definition.Family != family || gear.Definition.TwoHanded) continue;
            p.RecordKill();
            if (!p.CollectItem(item)) throw new InvalidOperationException("Rejected real hand receipt");
            return item;
        }
        throw new InvalidOperationException("No canonical hand receipt");
    }

    private static Observation Probe(string name, bool reversed, Action<bool, string> require)
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        p.Equipment.Enable(p);
        var sword = CanonicalHand(p, WeaponFamily.Sword);
        var shield = CanonicalHand(p, WeaponFamily.Shield);
        var world = new ArenaSimulation(4711, p);
        require(world.TryEquipWeapon(sword.KillOrdinal) && world.TryEquipWeapon(shield.KillOrdinal) &&
            p.Equipment.Weapon.Definition.Family == WeaponFamily.Sword && !p.Equipment.Weapon.Definition.TwoHanded &&
            p.Equipment.Shield.Definition.Family == WeaponFamily.Shield, "880-canonical-sword-shield-" + name);
        var foes = world.Monsters.Where(m => (m.Kind == 0 || m.Kind == 1) && !m.IsDead).Take(2).ToArray();
        require(foes.Length == 2 && foes[0].Id != foes[1].Id, "880-real-spawn-ids-" + name);
        var a = foes[0]; var b = foes[1];
        long x = world.PlayerXmm, z = world.PlayerZmm;
        foreach (var m in world.Monsters)
        {
            m.Xmm = m.PreviousXmm = 20000;
            m.Zmm = m.PreviousZmm = 20000;
            m.AttackCooldownTicks = CombatV2Rules.EnemyRecoveryTicks(m.Role, m.Kind);
        }
        long initialA = name == "miss" ? world.AttackRange(0) - 100 : 1500;
        long initialB = name == "tie" ? -1500 : -1700;
        a.Xmm = a.PreviousXmm = x + initialA; a.Zmm = a.PreviousZmm = z;
        if (name != "miss") { b.Xmm = b.PreviousXmm = x + initialB; b.Zmm = b.PreviousZmm = z; }
        if (reversed) world.Monsters.Reverse(); // prior to acceptance; isolate equal-distance ordering
        var o = new Observation { BeforeA = a.Health, BeforeB = b.Health,
            Gear = p.Equipment.Weapon.Definition.Id + "/" + p.Equipment.Shield.Definition.Id };
        var accepted = world.ActivateSkill(0);
        require(accepted.Activated && accepted.HasTarget && world.ActionSequence == 1 &&
            world.ActionPhase == CombatPhase.Windup && a.Health == o.BeforeA && b.Health == o.BeforeB,
            "880-start-windup-no-damage-" + name);
        o.AcceptedX = accepted.TargetXmm; o.AcceptedZ = accepted.TargetZmm;
        o.AcceptedId = accepted.TargetXmm == a.Xmm && accepted.TargetZmm == a.Zmm ? a.Id :
            accepted.TargetXmm == b.Xmm && accepted.TargetZmm == b.Zmm ? b.Id : -1;
        require(o.AcceptedId != -1, "880-start-coordinate-identifies-real-actor-" + name);
        var trace = new List<string>();
        var timing = CombatV2Rules.Primary(p.Equipment.Weapon.Definition, p.GearBonus(WeaponAffix.Haste));
        if (name == "cross" || name == "miss") world.SetMoveInput(-10000, 0);
        for (int tick = 1; tick <= timing.Total; tick++)
        {
            world.Step();
            if (tick >= timing.Startup + 1) world.SetMoveInput(0, 0);
            if (world.Impacts.Count != 0)
            {
                o.ImpactTicks++;
                o.ImpactRecords += world.Impacts.Count;
                require(world.Impacts.Count == 1 && tick == timing.Startup + 1 && world.ActionSequence == 1,
                    "880-single-impact-phase-" + name);
                var hit = world.Impacts[0];
                require(hit.HitMonsterIds.Count <= 1, "880-primary-single-target-" + name);
                o.HitId = hit.HitMonsterIds.Count == 0 ? -1 : hit.HitMonsterIds[0];
                o.Damage = hit.TotalDamage;
                o.FacingAtImpactX = world.FacingXbp; o.FacingAtImpactZ = world.FacingZbp;
            }
            trace.Add(string.Join(",", tick, world.ComputeWorldHash(), world.PlayerXmm, world.PlayerZmm,
                a.Xmm, a.Zmm, b.Xmm, b.Zmm, a.Health, b.Health, world.ActionSequence, world.ActionPhase,
                world.Stamina, world.Resource, world.Impacts.Count,
                string.Join(";", world.Impacts.SelectMany(h => h.HitMonsterIds))));
        }
        o.AfterA = a.Health; o.AfterB = b.Health; o.Trace = string.Join("\n", trace); o.Save = p.SaveString();
        require(o.ImpactTicks == 1 && o.ImpactRecords == 1 && world.ActionKind == CombatActionKind.None &&
            world.Impacts.Count == 0 && o.Damage == o.BeforeA - o.AfterA + o.BeforeB - o.AfterB,
            "880-damage-receipt-and-no-repeat-" + name);
        require(CharacterProgression.TryLoad(o.Save, out var loaded) && loaded.SaveString() == o.Save,
            "880-canonical-progression-roundtrip-" + name);
        Console.WriteLine("DUEL_880 " + name + " reversed=" + reversed + " gear=" + o.Gear +
            " startId=" + o.AcceptedId + " start=" + o.AcceptedX + "," + o.AcceptedZ +
            " hitId=" + o.HitId + " damage=" + o.Damage + " facing=" + o.FacingAtImpactX + "," + o.FacingAtImpactZ +
            " hpA=" + o.BeforeA + "->" + o.AfterA + " hpB=" + o.BeforeB + "->" + o.AfterB);
        return o;
    }

    private static Observation Replay(string name, bool reversed, Action<bool, string> require)
    {
        var a = Probe(name, reversed, require);
        var b = Probe(name, reversed, require);
        require(a.Trace == b.Trace && a.Save == b.Save && a.AcceptedId == b.AcceptedId &&
            a.HitId == b.HitId && a.Damage == b.Damage, "880-byte-identical-tick-and-save-replay-" + name + "-" + reversed);
        return a;
    }

    public static void Run(Action<bool, string> require)
    {
        var still = Replay("still", false, require);
        require(still.HitId == still.AcceptedId && still.Damage > 0, "880-stationary-free-strike-hits-initial-actor");
        var cross = Replay("cross", false, require);
        require(cross.AcceptedId != cross.HitId && cross.HitId != -1 && cross.Damage > 0 &&
            cross.FacingAtImpactX > 0 && cross.BeforeA == cross.AfterA && cross.BeforeB > cross.AfterB,
            "880-free-attack-reacquires-after-real-windup-steering");
        Console.WriteLine("DUEL_880 LOCK_POLICY_COUNTEREXAMPLE: free strike faces accepted actor but hits different actor; the separate explicit-input path is not exercised here.");
        var miss = Replay("miss", false, require);
        require(miss.HitId == -1 && miss.Damage == 0 && miss.BeforeA == miss.AfterA && miss.BeforeB == miss.AfterB,
            "880-impact-rechecks-range-and-misses");
        var tie = Replay("tie", false, require);
        var reverse = Replay("tie", true, require);
        require(tie.AcceptedId != reverse.AcceptedId && tie.HitId == tie.AcceptedId && reverse.HitId == reverse.AcceptedId,
            "880-equal-distance-free-selection-depends-on-initial-iteration-order");
        Console.WriteLine("DUEL_880 target-selection tie-break is not part of this free-input probe; both free ordering variants replay identically.");
    }
}
