using System;
using System.Collections.Generic;

namespace AreArpg.Core
{
    public enum CombatActionKind { None = 0, Strike = 1, HeavyStrike = 2, Ruin = 3, Dodge = 4, Guard = 5, Drink = 6, Cast = 7 }
    public enum CombatPhase { Idle = 0, Windup = 1, Active = 2, Recovery = 3 }

    /// <summary>Ephemeral input capture, not a save or replay event. The accepted action still owns the stable ID.</summary>
    public readonly struct CombatInputTarget
    {
        internal readonly ArenaSimulation World;
        internal readonly MonsterState Actor;
        internal readonly int Id, Area, Depth;
        internal readonly ulong Seed, RestEpoch;
        internal CombatInputTarget(ArenaSimulation world, MonsterState actor, int id, int area, ulong seed, int depth, ulong restEpoch)
        { World = world; Actor = actor; Id = id; Area = area; Seed = seed; Depth = depth; RestEpoch = restEpoch; }

        public int TargetId => Id;
        // Presentation stamps the last successfully projected actor, not a second authority or ID lookup.
        public bool MatchesActor(MonsterState actor) => actor != null && Id == actor.Id && object.ReferenceEquals(Actor, actor);

        public bool SameAs(CombatInputTarget other) =>
            object.ReferenceEquals(World, other.World) && object.ReferenceEquals(Actor, other.Actor) &&
            Id == other.Id && Area == other.Area && Seed == other.Seed && Depth == other.Depth && RestEpoch == other.RestEpoch;
    }

    /// <summary>Ticks of one action: windup, active (the impact or the invulnerable dodge) and recovery, plus stamina.</summary>
    public readonly struct ActionTiming
    {
        public readonly int Startup, Active, Recovery, Stamina;
        public ActionTiming(int startup, int active, int recovery, int stamina)
        { Startup = startup; Active = active; Recovery = recovery; Stamina = stamina; }
        public int Total { get { return Startup + Active + Recovery; } }
    }

    /// <summary>
    /// Combat v2 rule table (issue #127, revision 2): the start values of the issue's tables, as integer ticks of
    /// 100 ms. Weapon archetypes come from <see cref="WeaponDefinition.Family"/> and <see cref="WeaponDefinition.TwoHanded"/>;
    /// damage still comes from the existing weapon profiles and skills. Values are calibration candidates, not tested balance.
    /// Revision 8 (owner 2026-12-16: slower, heavier, "Kraft und Wucht"): the weight goes into the windups of hero and
    /// creature, every recovery grew by at least its revision-7 windup, and the dodge is a shorter, heavier roll.
    /// </summary>
    public static class CombatV2Rules
    {
        // Revision 10 changes defense, wound pressure, attribute scaling and stance punishments.
        // The combat section remains readable. Replay hashes must identify the changed rules.
        public const int Revision = 10;
        // Explicit-only extension. Historical free-attack rule identity and hashes stay exact.
        internal const int CommittedTargetRevision = 1;
        public const int StaminaMax = 100, StaminaRegenPerTick = 6, StaminaRegenDelayTicks = 5;
        /// <summary>Revision 8: 2.34 m over 9 ticks (2.6 m/s) instead of 2.8 m over 8; the untouchable ticks 2 to 4 stay.</summary>
        public static readonly ActionTiming Dodge = new ActionTiming(1, 3, 5, 25);
        public const long DodgeSpeedMmPerTick = 260;
        public static readonly ActionTiming Drink = new ActionTiming(5, 1, 3, 0);
        public static readonly ActionTiming Ruin = new ActionTiming(6, 1, 8, 20);
        public const int GuardRaiseTicks = 1, GuardHoldStaminaPerTick = 3, GuardLowerTicks = 1, GuardBreakTicks = 6;
        /// <summary>Exploration keeps 6.2 m/s; while fighting the base is 4.6 m/s, both scaled by the carried weapon.</summary>
        public const long CombatSpeedMmPerTick = 460;
        public const long CombatRadiusMm = 12000;
        /// <summary>Steering during windup, recovery, drinking and a raised guard; none during an attack's impact tick.</summary>
        public const int SlowSteeringBp = 4000;
        /// <summary>Half-angle of the guard: a shield covers 120 degrees in front, a parrying weapon 90 degrees.</summary>
        public const int ShieldGuardCosBp = 5000, WeaponGuardCosBp = 7071;
        /// <summary>Without a shield a deflected hit still lets 30 % through; a broken guard lets 50 % through.</summary>
        public const int DeflectChipBp = 3000, GuardBreakChipBp = 5000;

        /// <summary>
        /// Enemies that used to hit at once (issue #127 phase-4 table), slowed by revision 8: ghouls and plain melee
        /// 7/1/16, knights 8/1/17, the heavy crypt boss and the ember warden's swing 11/1/18. The blow lands only within
        /// reach of the swing, so a step back or a dodge avoids it. Role enemies follow the same table: shield bearers
        /// 8/1/17, shamans and archers 8/1/21, ork warriors and centaur chargers 10/1/19, grunts (and the swarm, which the
        /// table does not name) 7/1/16. Every windup is longer than the five warning ticks of the issue's reaction budget.
        /// Each recovery is the smallest that keeps a stagger follow-up knockdown possible for every weapon against every
        /// creature but the boss, grew by at least its revision-7 windup (so a revision-7 save reads an announced blow
        /// back as a pause) and keeps the whole swing within 30 ticks, below the companion mark of the saves.
        /// </summary>
        public static int EnemyWindupTicks(MonsterRole role, int kind)
        {
            switch (role)
            {
                case MonsterRole.None: return kind == 1 ? 8 : kind >= 2 ? 11 : 7;
                case MonsterRole.Shield: return 8;
                case MonsterRole.Ranged: return 8;
                case MonsterRole.Elite: return 10;
                default: return 7;
            }
        }
        public static int EnemyRecoveryTicks(MonsterRole role, int kind)
        {
            switch (role)
            {
                case MonsterRole.None: return kind == 1 ? 17 : kind >= 2 ? 18 : 16;
                case MonsterRole.Shield: return 17;
                case MonsterRole.Ranged: return 21;
                case MonsterRole.Elite: return 19;
                default: return 16;
            }
        }
        /// <summary>
        /// The cooldowns a revision-7 world saved while a blow was announced: that revision's recovery + 2 up to its
        /// recovery + 1 + windup (ghouls, grunts and the swarm 13 to 17, knights and shield bearers 12 to 17, bosses 8 to
        /// 16, shamans and archers 16 to 22, warriors and chargers 11 to 18). Revision 8 reads every one of them as a pause.
        /// The band stays part of the save contract for good: a floor or world the hero never enters again keeps its
        /// revision-7 marks in every later save, so it cannot be removed and must be kept when the table changes again.
        /// </summary>
        internal static bool InRevision7WindupBand(MonsterRole role, int kind, int cooldownTicks)
        {
            int windup, recovery;
            switch (role)
            {
                case MonsterRole.None: windup = kind == 1 ? 6 : kind >= 2 ? 9 : 5; recovery = kind == 1 ? 10 : kind >= 2 ? 6 : 11; break;
                case MonsterRole.Shield: windup = 6; recovery = 10; break;
                case MonsterRole.Ranged: windup = 7; recovery = 14; break;
                case MonsterRole.Elite: windup = 8; recovery = 9; break;
                default: windup = 5; recovery = 11; break;
            }
            return cooldownTicks >= recovery + 2 && cooldownTicks <= recovery + 1 + windup;
        }
        /// <summary>
        /// Warning ticks still to run for a creature whose attack cooldown reads <paramref name="cooldownTicks"/>.
        /// Announcing a blow sets the cooldown to windup + impact + recovery and both count down together, so a
        /// cooldown above impact + recovery belongs to a blow that is still announced. The worlds save the cooldown
        /// only; a blow that was half announced when the world was saved is read back from it.
        /// </summary>
        public static int EnemyWindupTicksLeft(MonsterRole role, int kind, int cooldownTicks)
        { return Math.Max(0, cooldownTicks - 1 - EnemyRecoveryTicks(role, kind)); }
        public const long EnemyImpactReachMm = 2100;
        /// <summary>Hostile villagers announce their blow for the issue's five warning ticks too (owner, 2026-12-03).</summary>
        public const int VillagerWindupTicks = 5;
        /// <summary>
        /// Ticks from a villager's blow until he acts again, the legacy 15. An announced blow sets his attack cooldown
        /// to warning + this value; the village checkpoint saves that cooldown, so a cooldown above this value is a
        /// running warning. Under combat v2 he stands while the rest of it runs: fourteen ticks, acting on the fifteenth.
        /// </summary>
        public const int VillagerRecoveryTicks = 15;

        /// <summary>
        /// Stance (owner 2026-12-16, path A: "spielt sich wie ein echter Kampf"): what a creature withstands before it
        /// staggers. Ghouls, grunts, the swarm and archers 2, knights and shield bearers 3, elites 5, the crypt bosses 8.
        /// </summary>
        public static int Stance(MonsterRole role, int kind)
        {
            switch (role)
            {
                case MonsterRole.None: return kind == 1 ? 3 : kind >= 2 ? 8 : 2;
                case MonsterRole.Shield: return 3;
                case MonsterRole.Elite: return 5;
                default: return 2;
            }
        }
        /// <summary>
        /// How much a landed hit wears a stance: a primary strike 1, a heavy strike 3, any other hit (Ruin) 1; a
        /// two-handed weapon doubles it, so big weapons break small creatures although their blows come late.
        /// </summary>
        public static int StanceDamage(int slot, WeaponDefinition weapon)
        {
            int basis = slot == 1 ? 3 : 1;
            return weapon != null && weapon.TwoHanded ? basis * 2 : basis;
        }
        /// <summary>Three seconds without a hit and a creature has its stance back.</summary>
        public const int StanceRecoveryTicks = 30;
        /// <summary>Tracking speeds of the two authored beasts under combat v2 (issue #127 section 4): 3.9 and 3.6 m/s.</summary>
        public const long BearTrackSpeedMmPerTick = 390, RattlerTrackSpeedMmPerTick = 360;

        /// <summary>
        /// Chase speed toward the player under combat v2 (issue #127 section 4, target column): ghoul and ork grunt 3.2 m/s,
        /// knight 2.8, shield bearer 2.4, heavy boss and ember warden 2.3, ork shaman 2.6, ork warrior 2.4, centaur archer
        /// 3.4, centaur charger 3.5. Anything the table does not name keeps its role speed.
        /// </summary>
        public static long EnemyChaseSpeedMmPerTick(MonsterRole role, MonsterFamily family, int kind)
        {
            switch (role)
            {
                case MonsterRole.None: return kind >= 2 ? 230 : kind == 1 ? 280 : 320;
                case MonsterRole.Melee:
                    // The table's melee row is the ork grunt; another family's melee profile keeps its role pace.
                    if (family == MonsterFamily.Ork) return 320;
                    break;
                case MonsterRole.Shield: return 240;
                case MonsterRole.Ranged:
                    if (family == MonsterFamily.Ork) return 260;
                    if (family == MonsterFamily.Centaur) return 340;
                    break;
                case MonsterRole.Elite:
                    if (family == MonsterFamily.Ork) return 240;
                    if (family == MonsterFamily.Centaur) return 350;
                    break;
            }
            return MonsterRoles.SpeedMmPerTick(role, family);
        }

        /// <summary>
        /// Primary strike of the carried weapon (issue #127 table; one-handed mace like the one-handed axe). Revision 8
        /// moves the weight into the windup, from the dagger's 0.3 s to the two-handed mace's 0.8 s to impact (Dark Souls 3's
        /// great hammer); the recoveries stay close to revision 7, because every hero recovery tick counts against every
        /// creature's stagger pause.
        /// </summary>
        public static ActionTiming Primary(WeaponDefinition weapon)
        {
            if (weapon == null) return new ActionTiming(3, 1, 4, 12);
            switch (weapon.Family)
            {
                case WeaponFamily.Dagger: return new ActionTiming(2, 1, 3, 12);
                // Two-handed strikes cost 24 (owner representative 2026-12-16, option A): with no stamina back while a
                // strike runs, 30 or 32 ended the chain after three strokes; 24 carries all four (attack_04).
                case WeaponFamily.Sword: return weapon.TwoHanded ? new ActionTiming(5, 1, 5, 24) : new ActionTiming(3, 1, 4, 17);
                case WeaponFamily.Axe: return weapon.TwoHanded ? new ActionTiming(6, 1, 6, 24) : new ActionTiming(4, 1, 5, 22);
                case WeaponFamily.Mace: return weapon.TwoHanded ? new ActionTiming(7, 1, 6, 24) : new ActionTiming(4, 1, 5, 22);
                case WeaponFamily.Spear: return new ActionTiming(4, 1, 5, 24);
                case WeaponFamily.Bow: return new ActionTiming(5, 1, 5, 20);
                case WeaponFamily.Staff: return new ActionTiming(4, 1, 5, 24);
                default: return new ActionTiming(3, 1, 4, 12);
            }
        }

        /// <summary>
        /// Heavy strike: the windup grows by two ticks and a third of the primary's (the heavier the weapon, the longer it
        /// winds up: the two-handed mace lands after 1.2 s), two ticks more recovery and half again the stamina.
        /// </summary>
        public static ActionTiming Heavy(WeaponDefinition weapon)
        {
            var p = Primary(weapon);
            return new ActionTiming(p.Startup + 2 + p.Startup / 3, p.Active, p.Recovery + 2, (p.Stamina * 3 + 1) / 2);
        }

        /// <summary>Haste eases only recovery; two ticks retain the observable follow-up and dodge window.</summary>
        public static ActionTiming Primary(WeaponDefinition weapon, int hasteBp) => WithHaste(Primary(weapon), hasteBp);

        /// <summary>
        /// The primary strike of revisions 1 to 7 (#129 up to the stance revision) with the carried Haste, only to read a
        /// Wildwood fight those revisions saved (section wildwood-watch.v1): its age tells whether the strike had landed.
        /// Every revision-8 windup and recovery is at least the one here.
        /// </summary>
        internal static ActionTiming Revision7Primary(WeaponDefinition weapon, int hasteBp)
        {
            ActionTiming basis;
            switch (weapon?.Family)
            {
                case WeaponFamily.Dagger: basis = new ActionTiming(2, 1, 2, 12); break;
                case WeaponFamily.Sword: basis = weapon.TwoHanded ? new ActionTiming(4, 1, 5, 27) : new ActionTiming(2, 1, 3, 17); break;
                case WeaponFamily.Axe: basis = weapon.TwoHanded ? new ActionTiming(5, 1, 6, 34) : new ActionTiming(3, 1, 4, 20); break;
                case WeaponFamily.Mace: basis = weapon.TwoHanded ? new ActionTiming(4, 1, 6, 31) : new ActionTiming(3, 1, 4, 20); break;
                case WeaponFamily.Spear: basis = new ActionTiming(3, 1, 5, 22); break;
                case WeaponFamily.Bow: basis = new ActionTiming(4, 1, 5, 20); break;
                case WeaponFamily.Staff: basis = new ActionTiming(3, 1, 5, 24); break;
                default: basis = new ActionTiming(2, 1, 3, 12); break;
            }
            return WithHaste(basis, hasteBp);
        }

        /// <summary>Build the full heavy timing first, then apply the carried Haste once.</summary>
        public static ActionTiming Heavy(WeaponDefinition weapon, int hasteBp) => WithHaste(Heavy(weapon), hasteBp);

        private static ActionTiming WithHaste(ActionTiming basis, int hasteBp)
        {
            int recovery = (int)Math.Max(2L, ((long)basis.Recovery * (10000 - hasteBp) + 9999) / 10000);
            return new ActionTiming(basis.Startup, basis.Active, recovery, basis.Stamina);
        }

        /// <summary>Stamina a blocked hit costs: a quarter of its damage, eased by the shield level like the old block curve.</summary>
        public static int GuardCost(int damage, bool shield, int shieldLevel)
        {
            int baseCost = Math.Max(1, (damage + 3) / 4);
            if (!shield) return (baseCost * 3 + 1) / 2;
            int ease = Math.Min(2475, WeaponProfiles.BlockChancePerLevelBp * Math.Max(1, shieldLevel));
            return Math.Max(1, (int)(((long)baseCost * (10000 - ease) + 9999) / 10000));
        }
    }

    /// <summary>
    /// Combat v2 for the player (issue #127, phase 1): one action at a time, each with windup, active and recovery ticks,
    /// stamina, dodging with invulnerable ticks, a held guard and drinking that only takes effect on its effect tick.
    /// Owner decision 2026-11-23: skill slot 2 no longer heals for free; healing comes from potions (and later Orsel's
    /// Wundschluss). Only a progression switched to combat version 2 uses these rules; every other world keeps the
    /// legacy instant combat and its golden hashes.
    /// </summary>
    public sealed partial class ArenaSimulation
    {
        public bool CombatV2 { get { return Progression.CombatVersion >= 2; } }
        public CombatActionKind ActionKind { get; private set; }
        public int ActionSlot { get; private set; } = -1;
        /// <summary>1-based tick of the running action; 0 while idle.</summary>
        public int ActionTick { get; private set; }
        public ulong ActionSequence { get; private set; }
        public int Stamina { get; private set; } = CombatV2Rules.StaminaMax;
        /// <summary>
        /// Ticks until stamina refills again: five full ticks pass after the last spending (issue #127), and since revision 8
        /// none comes back while a strike, a heavy strike or Ruin still runs.
        /// </summary>
        public int StaminaDelayTicks
        {
            get
            {
                int delay = !_staminaSpent ? 0 : (int)Math.Max(0L, (long)_staminaSpentTick + CombatV2Rules.StaminaRegenDelayTicks - (long)CurrentTick);
                return IsAttack(ActionKind) ? Math.Max(delay, _timing.Total - ActionTick) : delay;
            }
        }
        public bool GuardHeld { get; private set; }
        /// <summary>The way the player faces, as a direction of length 10000.</summary>
        public long FacingXbp { get; private set; }
        public long FacingZbp { get; private set; } = 10000;
        public int DodgedAttacks { get; private set; }
        /// <summary>Blows that broke a raised guard (stamina gone); for the presentation like BlockedAttacks, never hashed or saved.</summary>
        public int GuardBreaks { get; private set; }
        /// <summary>Strike results that landed during the last <see cref="Step"/>; the presentation reads them after the tick.</summary>
        public readonly List<SkillResult> Impacts = new List<SkillResult>();
        public ActionTiming CurrentActionTiming => _timing;
        /// <summary>Nominal primary interval from action and cooldown; stamina exhaustion can add resting ticks.</summary>
        public int PrimaryAttackIntervalTicks => CombatV2
            ? Math.Max(AttackCooldown(0), CombatV2Rules.Primary(Progression.Equipment.Weapon?.Definition,
                Progression.GearBonus(WeaponAffix.Haste)).Total)
            : AttackCooldown(0);
        private ActionTiming _timing;
        // Inventory changes during windup cannot retroactively lengthen the accepted strike.
        private int _primaryBaseTicks;
        private long _dodgeXbp, _dodgeZbp;
        private PotionType _drinkType;
        private bool _guardReleased, _staminaSpent;
        private ulong _staminaSpentTick;

        public CombatPhase ActionPhase
        {
            get
            {
                if (ActionKind == CombatActionKind.None) return CombatPhase.Idle;
                if (ActionKind == CombatActionKind.Guard)
                    return ActionTick <= CombatV2Rules.GuardRaiseTicks && !_guardReleased ? CombatPhase.Windup : _guardReleased ? CombatPhase.Recovery : CombatPhase.Active;
                if (ActionTick <= _timing.Startup) return CombatPhase.Windup;
                return ActionTick <= _timing.Startup + _timing.Active ? CombatPhase.Active : CombatPhase.Recovery;
            }
        }

        /// <summary>The dodge's active ticks make the player untouchable.</summary>
        public bool Invulnerable { get { return ActionKind == CombatActionKind.Dodge && ActionPhase == CombatPhase.Active; } }
        public bool GuardRaised { get { return ActionKind == CombatActionKind.Guard && ActionPhase == CombatPhase.Active; } }

        /// <summary>Is a living enemy close enough to count as a fight (slower combat movement)?</summary>
        public bool InCombat
        {
            get
            {
                if (ActionKind != CombatActionKind.None) return true;
                if (Aschbeter != null && !Aschbeter.IsDead &&
                    DistanceSquared(Aschbeter.Xmm, Aschbeter.Zmm, PlayerXmm, PlayerZmm) <= FixedMath.Square(AschbeterState.DetectMm)) return true;
                if (TotenhainNear(CombatV2Rules.CombatRadiusMm)) return true;
                foreach (var m in Monsters)
                    if (!m.IsDead && !SleepingWarlord(m) && (m.Kind != 4 || Progression.Road.Started) &&
                        DistanceSquared(m.Xmm, m.Zmm, PlayerXmm, PlayerZmm) <= FixedMath.Square(CombatV2Rules.CombatRadiusMm)) return true;
                return false;
            }
        }

        // The accepted target belongs to this live ArenaSimulation, never to a save or a different actor/region.
        // Ordinary active arena/dungeon only: external/parked regional authorities require separate integration.
        private bool InCommittedTargetScope => ActiveResourceLand == null && !Progression.ResourceLandRoute.HasValue &&
            !Progression.OpenWorldPilotTransit.HasValue && !InJourney && !InPilotRedCryptTechnical &&
            !InCourt && !InKilnYard && !InRavenRefuge && (Progression.EntryAct <= 1 || InDungeon);
        private MonsterState _committedTarget;
        // A lit lantern can revive the same actor object. Invalidate pre-rest captures, not free input or saved state.
        private ulong _combatInputRestEpoch;
        private int _committedArea, _committedDepth;
        private ulong _committedSeed;
        public int? CommittedTargetId { get; private set; }

        private MonsterState UniqueTarget(int id)
        {
            MonsterState found = null;
            foreach (var member in Monsters)
                if (member.Id == id)
                {
                    if (found != null) return null;
                    found = member;
                }
            return found;
        }

        /// <summary>Capture one explicit live incarnation at input time; acceptance still checks range, LOS and cost.</summary>
        public bool TryCaptureCombatTarget(int targetId, out CombatInputTarget target)
        {
            target = default;
            if (!CombatV2 || GameOver || !InCommittedTargetScope) return false;
            var actor = UniqueTarget(targetId);
            if (actor == null || !AttackableMonster(actor)) return false;
            target = new CombatInputTarget(this, actor, targetId, PresentationLocation, CompanionAreaSeed,
                CompanionAreaDepth, _combatInputRestEpoch);
            return true;
        }

        public bool IsCapturedCombatTargetCurrent(CombatInputTarget target) =>
            CombatV2 && !GameOver && InCommittedTargetScope && ReferenceEquals(target.World, this) &&
            target.Actor != null && target.RestEpoch == _combatInputRestEpoch &&
            target.Area == PresentationLocation && target.Seed == CompanionAreaSeed && target.Depth == CompanionAreaDepth &&
            ReferenceEquals(UniqueTarget(target.Id), target.Actor) && AttackableMonster(target.Actor);

        // A presentation may test a bounded selection radius; this never changes accepted attack reach or cost.
        public bool IsCapturedCombatTargetSelectable(CombatInputTarget target, long radiusMm) =>
            radiusMm > 0 && radiusMm <= int.MaxValue && IsCapturedCombatTargetCurrent(target) && TargetInReach(target.Actor, radiusMm);

        /// <summary>An invalid explicit capture is rejected, never converted into the historical free command.</summary>
        public SkillResult ActivateCapturedSkill(int slot, CombatInputTarget target) =>
            IsCapturedCombatTargetCurrent(target) ? ActivateSkill(slot, target.Id) :
                new SkillResult { Message = "No enemy within reach" };

        private bool IsCommittedActorCurrent => CommittedTargetId.HasValue && _committedTarget != null &&
            InCommittedTargetScope && PresentationLocation == _committedArea && CompanionAreaSeed == _committedSeed &&
            CompanionAreaDepth == _committedDepth && ReferenceEquals(UniqueTarget(CommittedTargetId.Value), _committedTarget);

        private bool TargetInReach(MonsterState target, long range) => target != null && AttackableMonster(target) &&
            DistanceSquared(PlayerXmm, PlayerZmm, target.Xmm, target.Zmm) <= FixedMath.Square(range) &&
            CombatSight(PlayerXmm, PlayerZmm, target.Xmm, target.Zmm);

        private void ClearCommittedTarget()
        {
            CommittedTargetId = null; _committedTarget = null;
            _committedArea = _committedDepth = 0; _committedSeed = 0;
        }

        private SkillResult StartSkillAction(int slot, int? requestedTargetId)
        {
            var result = new SkillResult();
            var skill = SkillCatalog.Get(slot);
            if (slot == 2) { result.Message = "Kein freies Heilen mehr: Halte den Schutz-Knopf, um zu blocken."; return result; }
            if (ActionKind != CombatActionKind.None) { result.Message = "Noch mitten in einer Bewegung"; return result; }
            if (Cooldowns[slot] > 0) { result.Message = "Ability cooling down"; return result; }
            if (Resource < skill.FocusCost) { result.Message = "Insufficient focus"; return result; }
            var weapon = Progression.Equipment.Weapon?.Definition;
            int haste = Progression.GearBonus(WeaponAffix.Haste);
            var timing = slot == 0 ? CombatV2Rules.Primary(weapon, haste) : slot == 1 ? CombatV2Rules.Heavy(weapon, haste) : CombatV2Rules.Ruin;
            if (Stamina < timing.Stamina) { result.Message = "Nicht genug Ausdauer"; return result; }
            MonsterState target = requestedTargetId.HasValue ? UniqueTarget(requestedTargetId.Value) : null;
            if (requestedTargetId.HasValue && !TargetInReach(target, AttackRange(slot)))
            { result.Message = "No enemy within reach"; return result; }
            Resource -= skill.FocusCost;
            Cooldowns[slot] = AttackCooldown(slot);
            SpendStamina(timing.Stamina);
            if (!requestedTargetId.HasValue) target = NearestMonster(AttackRange(slot));
            if (target != null)
            {
                Face(target.Xmm - PlayerXmm, target.Zmm - PlayerZmm);
                result.HasTarget = true; result.TargetXmm = target.Xmm; result.TargetZmm = target.Zmm; // presentation facing only
            }
            else if (AschbeterInReach(AttackRange(slot)))
            {
                Face(Aschbeter.Xmm - PlayerXmm, Aschbeter.Zmm - PlayerZmm);
                result.HasTarget = true; result.TargetXmm = Aschbeter.Xmm; result.TargetZmm = Aschbeter.Zmm;
            }
            else if (TotenhainInReach(AttackRange(slot)) is TotenhainWatchMember undead)
            {
                Face(undead.Xmm - PlayerXmm, undead.Zmm - PlayerZmm);
                result.HasTarget = true; result.TargetXmm = undead.Xmm; result.TargetZmm = undead.Zmm;
            }
            BeginAction(slot == 0 ? CombatActionKind.Strike : slot == 1 ? CombatActionKind.HeavyStrike : CombatActionKind.Ruin, timing, slot);
            if (requestedTargetId.HasValue)
            {
                _committedTarget = target; CommittedTargetId = requestedTargetId;
                _committedArea = PresentationLocation; _committedSeed = CompanionAreaSeed; _committedDepth = CompanionAreaDepth;
                result.CommittedTargetId = requestedTargetId;
            }
            result.Activated = true;
            result.Message = skill.DisplayName + ": holt aus";
            return result;
        }

        public int DodgeStaminaCost => CombatV2Rules.Dodge.Stamina - (CombatV2 && Progression.Equipment.SteadyHandTier == 2 ? 2 : 0)
            - (CombatV2 ? ThreeOrderSet.Moorvogt.Tier(Progression.Equipment) : 0);

        /// <summary>Dodge toward a direction (or step back without one): 2.34 m over 9 ticks, ticks 2–4 untouchable.</summary>
        public bool StartDodge(long directionXbp, long directionZbp)
        {
            int cost = DodgeStaminaCost;
            if (Progression.PilgrimWalk.HasValue || !CombatV2 || GameOver || Stamina < cost) return false;
            // A dodge may cut an attack's or a spell's recovery short, never its windup or impact.
            if (ActionKind != CombatActionKind.None &&
                !((IsAttack(ActionKind) || ActionKind == CombatActionKind.Cast) && ActionPhase == CombatPhase.Recovery)) return false;
            if (directionXbp == 0 && directionZbp == 0) { directionXbp = -FacingXbp; directionZbp = -FacingZbp; }
            long length = Math.Max(1, FixedMath.IntegerSqrt(FixedMath.Square(directionXbp) + FixedMath.Square(directionZbp)));
            _dodgeXbp = directionXbp * 10000 / length; _dodgeZbp = directionZbp * 10000 / length;
            SpendStamina(cost);
            BeginAction(CombatActionKind.Dodge, CombatV2Rules.Dodge, -1);
            return true;
        }

        /// <summary>The guard follows the held button: raised after one tick, drains stamina while held.</summary>
        public void SetGuard(bool held)
        {
            if (Progression.PilgrimWalk.HasValue || !CombatV2) return;
            GuardHeld = held && !GameOver;
        }

        private bool StartDrink(PotionType type)
        {
            if (ActionKind != CombatActionKind.None || Progression.Crafting.PotionCount(type) == 0) return false;
            _drinkType = type;
            BeginAction(CombatActionKind.Drink, CombatV2Rules.Drink, -1);
            return true;
        }

        private static bool IsAttack(CombatActionKind kind)
        { return kind == CombatActionKind.Strike || kind == CombatActionKind.HeavyStrike || kind == CombatActionKind.Ruin; }

        private void BeginAction(CombatActionKind kind, ActionTiming timing, int slot)
        {
            ClearCommittedTarget();
            _primaryBaseTicks = kind == CombatActionKind.Strike
                ? CombatV2Rules.Primary(Progression.Equipment.Weapon?.Definition).Total : 0;
            ActionKind = kind; _timing = timing; ActionSlot = slot; ActionTick = 0; _guardReleased = false;
            ActionSequence++;
        }

        private void EndAction()
        {
            ClearCommittedTarget();
            _primaryBaseTicks = 0;
            ActionKind = CombatActionKind.None; ActionSlot = -1; ActionTick = 0; _guardReleased = false;
            HealTarget = HealTargetKind.None; HealTargetIndex = -1;
        }

        private void SpendStamina(int amount)
        {
            Stamina = Math.Max(0, Stamina - amount);
            _staminaSpent = true; _staminaSpentTick = CurrentTick;
        }

        private void Face(long x, long z)
        {
            if (x == 0 && z == 0) return;
            long length = Math.Max(1, FixedMath.IntegerSqrt(FixedMath.Square(x) + FixedMath.Square(z)));
            FacingXbp = x * 10000 / length; FacingZbp = z * 10000 / length;
            // Very short diagonal target offsets lose precision in the first
            // integer square root. Retain all already canonical headings and
            // normalize only the overshoot, before it can enter combat or a save.
            if (!CharacterProgression.IsVillageFacingVector(FacingXbp, FacingZbp))
            {
                long scaledLength = Math.Max(1, FixedMath.IntegerSqrt(
                    FixedMath.Square(FacingXbp) + FixedMath.Square(FacingZbp)));
                FacingXbp = FacingXbp * 10000 / scaledLength;
                FacingZbp = FacingZbp * 10000 / scaledLength;
            }
        }

        /// <summary>First part of a v2 tick, before the player moves: advance the action and resolve its effect tick.</summary>
        private void AdvanceCombatBeforeMove()
        {
            Impacts.Clear();
            Heals.Clear();
            if (GameOver) { EndAction(); return; }
            if (ActionKind == CombatActionKind.None && GuardHeld && Stamina > 0)
                BeginAction(CombatActionKind.Guard, new ActionTiming(CombatV2Rules.GuardRaiseTicks, 0, CombatV2Rules.GuardLowerTicks, 0), -1);
            if (ActionKind == CombatActionKind.None) return;
            ActionTick++;
            if (ActionKind == CombatActionKind.Guard)
            {
                if (!_guardReleased && (!GuardHeld || Stamina <= 0) && ActionTick > CombatV2Rules.GuardRaiseTicks)
                { _guardReleased = true; ActionTick = 1; _timing = new ActionTiming(0, 0, CombatV2Rules.GuardLowerTicks, 0); }
                if (GuardRaised) SpendStamina(CombatV2Rules.GuardHoldStaminaPerTick);
                return;
            }
            if (ActionTick == _timing.Startup + 1)
            {
                if (IsAttack(ActionKind)) ResolveSkillImpact(ActionSlot);
                else if (ActionKind == CombatActionKind.Drink) DrinkNow(_drinkType);
                else if (ActionKind == CombatActionKind.Cast) ResolveWundschluss();
            }
        }

        /// <summary>
        /// Last part of a v2 tick: finish a completed action and refill stamina after its delay. Revision 8: no stamina
        /// comes back on a tick on which a strike, a heavy strike or Ruin runs (its last tick included), so a slow attack
        /// no longer pays for itself; the delay still counts from the spend, and the guard and the dodge keep their rule.
        /// </summary>
        private void AdvanceCombatAfterTick(bool committedAttackRan)
        {
            bool attacking = committedAttackRan || IsAttack(ActionKind);
            if (ActionKind == CombatActionKind.Guard && _guardReleased && ActionTick >= _timing.Recovery) EndAction();
            else if (ActionKind != CombatActionKind.None && ActionKind != CombatActionKind.Guard && ActionTick >= _timing.Total) EndAction();
            bool rested = !_staminaSpent || CurrentTick > _staminaSpentTick + CombatV2Rules.StaminaRegenDelayTicks;
            if (rested && !attacking && Stamina < MaxStamina && !GuardRaised) Stamina = Math.Min(MaxStamina, Stamina + CombatV2Rules.StaminaRegenPerTick);
        }

        /// <summary>The player's movement this tick under v2: slower in a fight, guided by the action phase.</summary>
        private bool MovePlayerV2()
        {
            if (ActionKind == CombatActionKind.Dodge)
            {
                long sx = _dodgeXbp * CombatV2Rules.DodgeSpeedMmPerTick / 10000, sz = _dodgeZbp * CombatV2Rules.DodgeSpeedMmPerTick / 10000;
                SlidePlayer(sx, sz);
                return true;
            }
            var phase = ActionPhase;
            if (IsAttack(ActionKind) && phase == CombatPhase.Active) return true; // the impact tick holds its ground
            // Sneaking in the Rattler nest keeps its own slow pace, as in the legacy movement.
            long baseSpeed = Progression.EntryAct == 7 && Progression.Rattler.Sneaking ? 240 :
                InCombat ? CombatV2Rules.CombatSpeedMmPerTick : PlayerSpeedMmPerTick;
            long speed = baseSpeed * Progression.MoveSpeedBp / 10000L;
            if (ActionKind != CombatActionKind.None) speed = speed * CombatV2Rules.SlowSteeringBp / 10000L;
            long dx = _directionXbp * speed / 10000L, dz = _directionZbp * speed / 10000L;
            if (dx != 0 || dz != 0) { if (!IsAttack(ActionKind)) Face(_directionXbp, _directionZbp); }
            SlidePlayer(dx, dz);
            return true;
        }

        /// <summary>
        /// A hit on the player under v2: the dodge's untouchable ticks avoid it, a raised guard facing the attacker blocks it
        /// for stamina (a shield fully, a weapon with chip damage), a broken guard lets half through. Returns the damage that
        /// still reaches the armor, or -1 when the legacy rules decide.
        /// </summary>
        private int GuardOrDodge(int amount, bool hasSource, long fromX, long fromZ)
        {
            if (!CombatV2) return -1;
            if (Invulnerable) { DodgedAttacks++; return 0; }
            int damage = amount;
            if (GuardRaised && hasSource)
            {
                bool shield = Progression.Equipment.Shield != null;
                long dx = fromX - PlayerXmm, dz = fromZ - PlayerZmm;
                long distance = Math.Max(1, FixedMath.IntegerSqrt(FixedMath.Square(dx) + FixedMath.Square(dz)));
                // Facing has length 10000, so dot = 10000 · distance · cos(angle); compare against the guard's half-angle.
                long dot = FacingXbp * dx + FacingZbp * dz;
                int cosBp = shield ? CombatV2Rules.ShieldGuardCosBp : CombatV2Rules.WeaponGuardCosBp;
                if (dot >= distance * cosBp)
                {
                    int cost = CombatV2Rules.GuardCost(amount, shield, Progression.WeaponMastery.Level(WeaponFamily.Shield));
                    if (Stamina >= cost)
                    {
                        SpendStamina(cost); BlockedAttacks++;
                        if (shield) { Progression.RecordShieldPractice(amount); return 0; }
                        return Math.Max(1, amount * CombatV2Rules.DeflectChipBp / 10000);
                    }
                    // Guard break: stamina is gone, the guard drops and half the blow gets through.
                    SpendStamina(Stamina); GuardBreaks++;
                    _guardReleased = true; ActionTick = 0; _timing = new ActionTiming(0, 0, CombatV2Rules.GuardBreakTicks, 0);
                    damage = Math.Max(1, amount * CombatV2Rules.GuardBreakChipBp / 10000);
                }
            }
            // A blow before the potion's effect tick spills it: nothing is drunk, nothing is used up.
            if (ActionKind == CombatActionKind.Drink && ActionTick <= _timing.Startup) EndAction();
            // A blow before Wundschluss lands cuts it short: no heal, no cooldown, the focus is gone.
            else if (ActionKind == CombatActionKind.Cast && ActionTick <= _timing.Startup && damage > 0) InterruptWundschluss();
            return damage;
        }

        /// <summary>Test and event hook: a blow from a point, decided by dodge, guard and armor like a creature's hit.</summary>
        internal void ReceiveBlowFrom(int amount, long fromX, long fromZ) { ReceiveHit(amount, true, fromX, fromZ); }

        private void ResolveSkillImpact(int slot)
        {
            var skill = SkillCatalog.Get(slot);
            var result = new SkillResult { Activated = true, Slot = slot };
            long range = AttackRange(slot);
            if (CommittedTargetId.HasValue)
            {
                result.CommittedTargetId = CommittedTargetId;
                // The exact accepted incarnation must still be unique and in its original active region.
                // A failed lock never falls through to the free-target or special-opponent branches.
                if (!IsCommittedActorCurrent || !TargetInReach(_committedTarget, range))
                    result.Message = skill.DisplayName + ": ins Leere";
                else
                {
                    Resource = Math.Min(100, Resource + skill.FocusGain);
                    ApplySkillHits(skill, slot, _committedTarget, range, result);
                }
                Impacts.Add(result);
                return;
            }
            MonsterState nearest = NearestMonster(range);
            if (nearest == null && AschbeterInReach(range))
            {
                // His own rules decide the swing on his tick, later in this one (Spielprobe order: decide, then receive).
                SwingAtAschbeter(range);
                Resource = Math.Min(100, Resource + skill.FocusGain);
                result.HasTarget = true; result.TargetXmm = Aschbeter.Xmm; result.TargetZmm = Aschbeter.Zmm;
                result.Message = skill.DisplayName + ": gegen den Aschbeter";
                Impacts.Add(result);
                return;
            }
            if (nearest == null && TotenhainInReach(range) is TotenhainWatchMember undead)
            {
                Resource = Math.Min(100, Resource + skill.FocusGain);
                HitTotenhainSkill(skill, slot, undead, range, result);
                result.Message = skill.DisplayName + ": gegen " + undead.Name;
                Impacts.Add(result);
                return;
            }
            if (nearest == null) { result.Message = skill.DisplayName + ": ins Leere"; Impacts.Add(result); return; }
            Resource = Math.Min(100, Resource + skill.FocusGain);
            ApplySkillHits(skill, slot, nearest, range, result);
            Impacts.Add(result);
        }

        private void MixCombatV2(ref ulong h)
        {
            if (Progression.Armor.HasAny) { Mix(ref h, 0x41524D4F52UL); Mix(ref h, Progression.Armor.StableHash); }
            if (!CombatV2) return;
            Mix(ref h, 0x434F4D42415432UL); // "COMBAT2"
            Mix(ref h, CombatV2Rules.Revision); // Rule identity changes v2 replay hashes; the save token remains "2".
            Mix(ref h, (ulong)ActionKind); Mix(ref h, (ulong)(ActionSlot + 1)); Mix(ref h, (ulong)ActionTick); Mix(ref h, ActionSequence);
            if (ActionKind != CombatActionKind.None)
            {
                if (ActionKind == CombatActionKind.Strike) Mix(ref h, (ulong)_primaryBaseTicks);
                Mix(ref h, (ulong)_timing.Startup); Mix(ref h, (ulong)_timing.Active);
                Mix(ref h, (ulong)_timing.Recovery); Mix(ref h, (ulong)_timing.Stamina);
            }
            // Conditional digest only while an explicitly committed action exists. Hash stable provenance
            // and whether the same incarnation remains, not a process-local object reference/hash code.
            if (CommittedTargetId.HasValue)
            {
                Mix(ref h, 0x4C4F434B383830UL); Mix(ref h, CombatV2Rules.CommittedTargetRevision);
                Mix(ref h, unchecked((ulong)CommittedTargetId.Value)); Mix(ref h, (ulong)_committedArea);
                Mix(ref h, _committedSeed); Mix(ref h, (ulong)_committedDepth);
                Mix(ref h, IsCommittedActorCurrent ? 1UL : 0UL);
            }
            Mix(ref h, (ulong)Stamina); Mix(ref h, _staminaSpent ? _staminaSpentTick + 1 : 0UL); Mix(ref h, GuardHeld ? 1UL : 0UL); Mix(ref h, _guardReleased ? 1UL : 0UL);
            Mix(ref h, (ulong)FacingXbp); Mix(ref h, (ulong)FacingZbp); Mix(ref h, (ulong)_dodgeXbp); Mix(ref h, (ulong)_dodgeZbp);
            Mix(ref h, (ulong)_drinkType); Mix(ref h, (ulong)DodgedAttacks);
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>1 = legacy instant combat; 2 = combat v2 (issue #127). Own save section "combat" once switched.</summary>
        public int CombatVersion { get; private set; } = 1;
        private const string CombatSectionName = "combat";

        /// <summary>Switch this character to combat v2, once and for good: new games and the explicit save migration.</summary>
        public bool UseCombatV2()
        {
            if (CombatVersion >= 2) return false;
            CombatVersion = 2;
            // A legacy creature strikes at once and then waits out a cooldown of up to 17 ticks. Under combat v2 a
            // cooldown above impact + recovery belongs to a blow that is still announced, so what a legacy world
            // left behind is cut to the pause after a blow: the creature has struck, it does not strike again out
            // of an old number.
            foreach (MonsterState creature in SavedWorldCreatures())
                creature.AttackCooldownTicks = Math.Min(creature.AttackCooldownTicks,
                    1 + CombatV2Rules.EnemyRecoveryTicks(creature.Role, creature.Kind));
            return true;
        }

        /// <summary>Every creature a saved world keeps: the crypt floors (the bonus floor included), the forest, the journey's route and caves.</summary>
        private IEnumerable<MonsterState> SavedWorldCreatures()
        {
            for (int depth = 1; depth <= Dungeon.FloorCount; depth++)
                foreach (MonsterState creature in Dungeon.Floor(depth).Monsters) yield return creature;
            foreach (MonsterState creature in Woodland.Monsters) yield return creature;
            if (!Journey.Active) yield break;
            foreach (MonsterState creature in Journey.Route.Monsters) yield return creature;
            for (int depth = 1; depth <= Journey.FloorCount; depth++)
                foreach (MonsterState creature in Journey.CaveFloor(depth).Monsters) yield return creature;
        }

        private void SyncCombatSection()
        {
            if (CombatVersion >= 2) SetSection(CombatSectionName, "2");
            else _sections.Remove(CombatSectionName);
        }

        /// <summary>Only the known version is accepted; anything else rejects the save.</summary>
        private bool RestoreCombatSection()
        {
            if (!_sections.TryGetValue(CombatSectionName, out string token)) return true;
            if (token != "2") return false;
            CombatVersion = 2;
            return true;
        }
    }
}
