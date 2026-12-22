using System;
using System.Collections.Generic;
using System.Numerics;

namespace AreArpg.Core
{
    // Kind stays the loot identity. A transformation never creates a second actor.
    public enum RiftFoe { None, LittleDemon, HellBrute, DeathKnight, Archmage, Destroyer, Warlord }

    public enum RiftTask { Warden, Demon, Pair, Knight, Mage, Destroyer, Spur, Duel, Loot, Exit }

    public sealed partial class ArenaSimulation
    {
        // Only a new journey through the western arch enables this roster. Old saves at the
        // same depth still reconstruct exactly their original three enemies and loot sources.
        private const int RiftRoute = 1 << 20;
        private const int RiftBrute = 1 << 21;
        private const int RiftDuel = 1 << 22;
        private const int RiftOre = 1 << 23;
        private const int RiftRevision = 1;

        private static int FloorFor(CharacterProgression p, BigInteger depth)
        {
            if (p.EntryAct != CharacterProgression.NordwechselAct || p.CombatVersion < 2 ||
                depth < 2 || depth > 4 || (p.Regions.Events(RegionNetwork.Glutklamm) & RiftRoute) == 0) return 0;
            return (int)depth - 1;
        }

        public int RiftFloor => FloorFor(Progression, CryptDepth);
        public bool RiftBossAwake => RiftFloor == 3 && HasRiftEvent(RiftDuel);
        private bool HasRiftEvent(int flag) => (Progression.Regions.Events(RegionNetwork.Glutklamm) & flag) != 0;
        private static void RememberRift(CharacterProgression p, int flag)
        {
            p.Regions.SetEvent(RegionNetwork.Glutklamm, p.Regions.Events(RegionNetwork.Glutklamm) | flag);
        }

        private void MarkBrute(MonsterState enemy)
        {
            enemy.Rift = RiftFoe.HellBrute;
            enemy.Role = MonsterRole.Elite;
            RememberRift(Progression, RiftBrute);
        }

        private bool SleepingWarlord(MonsterState m) => m.Rift == RiftFoe.Warlord && !RiftBossAwake;

        private void EnterRiftSpur()
        {
            if (PlayerXmm >= 12000 && PlayerZmm >= -2000 && PlayerZmm <= 11000 &&
                RiftFloor == 3 && !RiftBossAwake) RememberRift(Progression, RiftDuel);
        }

        internal static void AddJourneyRoster(List<MonsterState> list, BigInteger depth, CharacterProgression p)
        {
            int floor = FloorFor(p, depth);
            if (floor <= 1) AddCryptRoster(list, depth);
            if (floor == 1)
            {
                bool changed = (p.Regions.Events(RegionNetwork.Glutklamm) & RiftBrute) != 0;
                list.Add(RiftActor(4, changed ? RiftFoe.HellBrute : RiftFoe.LittleDemon,
                    changed ? MonsterRole.Elite : MonsterRole.Melee, 0, -7000, 720));
            }
            else if (floor == 2)
            {
                list.Add(RiftActor(1, RiftFoe.DeathKnight, MonsterRole.Shield, 0, -7000, 1080));
                list.Add(RiftActor(2, RiftFoe.Archmage, MonsterRole.Ranged, 0, 10000, 870));
            }
            else if (floor == 3)
            {
                list.Add(RiftActor(1, RiftFoe.Destroyer, MonsterRole.Elite, 0, -6000, 1540));
                list.Add(RiftActor(2, RiftFoe.Warlord, MonsterRole.Elite, 18500, 4500, 3600));
            }
        }

        private static MonsterState RiftActor(int id, RiftFoe foe, MonsterRole role, long x, long z, int health)
        {
            var enemy = NewMonster(id, foe == RiftFoe.Warlord ? 3 : 2, x, z, health);
            enemy.Rift = foe;
            enemy.Role = role;
            enemy.Family = MonsterFamily.AshBrut;
            return enemy;
        }

        private static void MixRift(ref ulong hash, MonsterState enemy)
        {
            Mix(ref hash, 0x52494654UL);
            Mix(ref hash, RiftRevision);
            Mix(ref hash, (ulong)enemy.Rift);
            Mix(ref hash, (ulong)enemy.RiftTargetXmm);
            Mix(ref hash, (ulong)enemy.RiftTargetZmm);
            Mix(ref hash, (ulong)enemy.RiftRadiusMm);
            Mix(ref hash, (ulong)enemy.RiftDamage);
            Mix(ref hash, (ulong)enemy.RiftWarningTotalTicks);
            Mix(ref hash, (ulong)enemy.RiftComboLeft);
            Mix(ref hash, enemy.RiftCasting ? 1UL : 0UL);
        }

        // Guaranteed once per journey even if the player restarts after the kill.
        private void CreditRiftOre(MonsterState enemy)
        {
            if (enemy.Rift != RiftFoe.Destroyer || HasRiftEvent(RiftOre)) return;
            Progression.Crafting.AddMaterial(MaterialKind.Runenerz, 1);
            RememberRift(Progression, RiftOre);
        }

        public RiftTask RiftGoal
        {
            get
            {
                if (CryptCleared)
                {
                    if (LootOnGround) return RiftTask.Loot;
                    if (RiftFloor == 3 && Monsters.Exists(m => m.Rift == RiftFoe.Warlord && !m.IsDead))
                        return RiftBossAwake ? RiftTask.Duel : RiftTask.Spur;
                    return RiftTask.Exit;
                }
                if (RiftFloor == 1) return Monsters.Exists(m => !m.IsDead && m.Rift == RiftFoe.None)
                    ? RiftTask.Warden : RiftTask.Demon;
                if (RiftFloor == 2)
                {
                    if (!Monsters.Exists(m => !m.IsDead && m.Rift == RiftFoe.DeathKnight)) return RiftTask.Mage;
                    return Monsters.Exists(m => !m.IsDead && m.Rift == RiftFoe.Archmage) ? RiftTask.Pair : RiftTask.Knight;
                }
                return RiftTask.Destroyer;
            }
        }

        private string RiftObjective()
        {
            switch (RiftGoal)
            {
                case RiftTask.Warden: return "Besiege den Ember Warden und seine Wächter in der Glutklamm.";
                case RiftTask.Demon: return "Besiege den Dämon am Eingang.";
                case RiftTask.Pair: return "Umgehe den Schild. Unterbrich den Magier mit einem Treffer.";
                case RiftTask.Knight: return "Umgehe den Ritter oder kontere nach seinem Ansturm.";
                case RiftTask.Mage: return "Unterbrich den Erzmagier mit einem Treffer.";
                case RiftTask.Destroyer: return "Besiege den Zerstörer. Der Ostweg ist freiwillig.";
                case RiftTask.Spur: return "Im Norden geht es weiter. Im Osten wartet ein freiwilliges Duell.";
                case RiftTask.Duel: return "Besiege den Kriegsherrn oder verlasse die Kammer nach Norden.";
                case RiftTask.Loot: return "Sammle vor dem Aufbruch die Beute ein.";
                default: return "Verlasse die Glutklamm im Norden.";
            }
        }

        // Called after the common cooldown/stance step. A rift creature never advances the
        // legacy swing or Warden pulse on the same tick, even when it misses or is interrupted.
        private bool StepRiftEnemy(MonsterState enemy)
        {
            if (enemy.Rift == RiftFoe.None) return false;
            if (enemy.Rift == RiftFoe.Warlord && !RiftBossAwake) return true;
            if (GameOver || enemy.IsDead) return true;
            if (enemy.BossWindupTicks > 0)
            {
                if (--enemy.BossWindupTicks == 0) ResolveRiftStrike(enemy);
                return true;
            }
            if (enemy.AttackCooldownTicks > 0) return true;

            var hunter = Progression.Companion;
            bool atHunter = CompanionIsNearerTarget(enemy, out _) && !Progression.CompanionRecovery.Wounded;
            long x = atHunter ? hunter.Xmm : PlayerXmm;
            long z = atHunter ? hunter.Zmm : PlayerZmm;
            long distance2 = DistanceSquared(enemy.Xmm, enemy.Zmm, x, z);
            if (distance2 > FixedMath.Square(MonsterTactics.AggroMm) ||
                !CombatSight(enemy.Xmm, enemy.Zmm, x, z) || !ForgeCreatureMayAttack(enemy))
            {
                enemy.RiftComboLeft = 0;
                return true;
            }

            bool fireWave = enemy.Rift == RiftFoe.Warlord && enemy.RiftPhase == 2 && enemy.BossPulseCooldownTicks == 0;
            long reach = enemy.Rift == RiftFoe.Archmage ? 8000 : fireWave ? 3600 :
                enemy.Rift == RiftFoe.Destroyer ? 2650 : enemy.Rift == RiftFoe.Warlord ? 2100 : 1650;
            if (!atHunter && _lurkers.Contains(enemy))
            {
                enemy.RiftComboLeft = 0;
                return true;
            }
            if (distance2 > FixedMath.Square(reach))
            {
                enemy.RiftComboLeft = 0;
                MoveCreatureToward(enemy, x, z, CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role, enemy.Family, enemy.Kind));
                return true;
            }
            // Recheck the cap here. Another attacker may have committed since turns were assigned.
            if (!atHunter && !AttackPlaceFree())
            {
                enemy.RiftComboLeft = 0;
                return true;
            }
            BeginRiftStrike(enemy, atHunter, x, z, distance2, fireWave);
            return true;
        }

        private static void BeginRiftStrike(MonsterState enemy, bool atHunter, long x, long z, long distance2, bool fireWave)
        {
            long cx = enemy.Xmm, cz = enemy.Zmm;
            switch (enemy.Rift)
            {
                case RiftFoe.LittleDemon:
                    CommitRiftStrike(enemy, atHunter, cx, cz, 2600, 9, 19, 105);
                    break;
                case RiftFoe.HellBrute:
                    CommitRiftStrike(enemy, atHunter, cx, cz, 2600, 10, 19, 115);
                    break;
                case RiftFoe.DeathKnight:
                    // This offset also fixes the shield's facing until the blow is spent.
                    long distance = Math.Max(1L, FixedMath.IntegerSqrt(distance2));
                    CommitRiftStrike(enemy, atHunter, cx + (x - cx) * 850 / distance,
                        cz + (z - cz) * 850 / distance, 1900, 12, 22, 130);
                    break;
                case RiftFoe.Archmage:
                    if (distance2 > FixedMath.Square(2100))
                    {
                        enemy.RiftComboLeft = 0;
                        CommitRiftStrike(enemy, atHunter, x, z, 1800, 12, 18, 112, true);
                    }
                    else BeginRiftCombo(enemy, atHunter, 2, 2250, 16, 62);
                    break;
                case RiftFoe.Destroyer:
                    CommitRiftStrike(enemy, atHunter, cx, cz, 3600, 14, 28, 165);
                    break;
                case RiftFoe.Warlord:
                    if (fireWave)
                    {
                        enemy.BossPulseCooldownTicks = 48;
                        CommitRiftStrike(enemy, atHunter, cx, cz, 4200, 12, 16, 170);
                    }
                    else if (enemy.RiftPhase == 3) BeginRiftCombo(enemy, atHunter, 3, 2650, 11, 95);
                    else if (enemy.RiftPhase == 2) CommitRiftStrike(enemy, atHunter, cx, cz, 2800, 10, 16, 150);
                    else CommitRiftStrike(enemy, atHunter, cx, cz, 2650, 11, 18, 140);
                    break;
            }
        }

        // Every follow-up must win a fresh attack place, announce itself and recheck sight.
        private static void BeginRiftCombo(MonsterState enemy, bool atHunter, int length, long radius, int recovery, int damage)
        {
            if (enemy.RiftComboLeft == 0) enemy.RiftComboLeft = length;
            enemy.RiftComboLeft--;
            CommitRiftStrike(enemy, atHunter, enemy.Xmm, enemy.Zmm, radius, 7,
                enemy.RiftComboLeft == 0 ? recovery : 3, damage);
        }

        private static void CommitRiftStrike(MonsterState enemy, bool atHunter, long x, long z, long radius,
            int warning, int recovery, int damage, bool casting = false)
        {
            enemy.WindupAtCompanion = atHunter;
            enemy.BossWindupTicks = enemy.RiftWarningTotalTicks = warning;
            enemy.AttackCooldownTicks = warning + 1 + recovery;
            enemy.RiftTargetXmm = x;
            enemy.RiftTargetZmm = z;
            enemy.RiftRadiusMm = radius;
            enemy.RiftDamage = damage;
            enemy.RiftCasting = casting;
        }

        private void ResolveRiftStrike(MonsterState enemy)
        {
            // Entering another phase while winding up cannot change a signalled hit.
            bool atHunter = enemy.WindupAtCompanion;
            var hunter = Progression.Companion;
            long x = atHunter ? hunter.Xmm : PlayerXmm;
            long z = atHunter ? hunter.Zmm : PlayerZmm;
            int damage = enemy.RiftDamage;
            bool hit = (!atHunter || (CompanionPresent && hunter.Health > 0 && !Progression.CompanionRecovery.Wounded)) &&
                DistanceSquared(x, z, enemy.RiftTargetXmm, enemy.RiftTargetZmm) <= FixedMath.Square(enemy.RiftRadiusMm) &&
                CombatSight(enemy.Xmm, enemy.Zmm, x, z);
            ClearRiftWarning(enemy);
            if (enemy.Rift == RiftFoe.LittleDemon) MarkBrute(enemy);
            if (!hit) return;
            if (atHunter) DamageCompanion(enemy, damage, committed: true);
            else ReceiveCreatureHit(enemy, damage, committed: true);
        }

        private static void ClearRiftWarning(MonsterState enemy)
        {
            enemy.BossWindupTicks = enemy.RiftWarningTotalTicks = enemy.RiftDamage = 0;
            enemy.WindupAtCompanion = enemy.RiftCasting = false;
            enemy.RiftTargetXmm = enemy.RiftTargetZmm = enemy.RiftRadiusMm = 0;
        }

        // Called after actual player or companion damage. A stance break keeps its full pause.
        private void InterruptRiftCast(MonsterState enemy)
        {
            if (enemy.Rift == RiftFoe.None ||
                (!enemy.IsDead && !enemy.RiftCasting && !enemy.Staggered && !enemy.KnockedDown)) return;
            if (enemy.RiftCasting && !enemy.IsDead && !enemy.Staggered && !enemy.KnockedDown)
                enemy.AttackCooldownTicks = 1 + CombatV2Rules.EnemyRecoveryTicks(enemy.Role, enemy.Kind);
            ClearRiftWarning(enemy);
            enemy.RiftComboLeft = 0;
        }

        private int RiftArmorBp(MonsterState enemy, bool companion = false)
        {
            if (enemy.Rift == RiftFoe.DeathKnight)
            {
                if (enemy.RecoveryTicksLeft > 0) return 1300;
                if (enemy.RiftWarning)
                {
                    long dx = (companion ? Progression.Companion.Xmm : PlayerXmm) - enemy.Xmm;
                    long dz = (companion ? Progression.Companion.Zmm : PlayerZmm) - enemy.Zmm;
                    if (dx * (enemy.RiftTargetXmm - enemy.Xmm) + dz * (enemy.RiftTargetZmm - enemy.Zmm) <= 0)
                        return 1300;
                }
                return 9500;
            }
            if (enemy.Rift == RiftFoe.Warlord)
                return enemy.RiftPhase == 3 ? 1800 : enemy.RiftPhase == 2 ? 5000 : 4500;
            return MonsterRoles.ArmorBp(enemy.Role);
        }
    }
}
