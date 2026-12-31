using System;
using System.Collections.Generic;

namespace AreArpg.Core
{
    // This file has zero Unity dependencies so the same implementation is exercised in CI.
    public sealed class DeterministicRng
    {
        public ulong S0 { get; private set; }
        public ulong S1 { get; private set; }

        public DeterministicRng(ulong seed)
        {
            ulong x = seed;
            S0 = SplitMix64(ref x);
            S1 = SplitMix64(ref x);
            if (S0 == 0 && S1 == 0) S0 = 1;
        }

        private static ulong SplitMix64(ref ulong x)
        {
            unchecked
            {
                ulong z = (x += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        internal void Restore(ulong a, ulong b)
        { if ((a | b) == 0) throw new ArgumentException("Empty RNG state"); S0 = a; S1 = b; }

        public ulong Next64()
        {
            unchecked
            {
                ulong a = S0;
                ulong b = S1;
                S0 = b;
                a ^= a << 23;
                S1 = a ^ b ^ (a >> 18) ^ (b >> 5);
                return S1 + b;
            }
        }

        public int NextBasisPoints() { return (int)(Next64() % 10000UL); }
    }

    public static class FixedMath
    {
        public const long BasisPoints = 10000L;
        public static long Clamp(long n, long min, long max) { return n < min ? min : (n > max ? max : n); }
        public static int ClampInt(int n, int min, int max) { return n < min ? min : (n > max ? max : n); }
        public static long Square(long n) { return checked(n * n); }

        // Binary search avoids Newton overflow at long.MaxValue.
        public static long IntegerSqrt(long n)
        {
            if (n <= 0) return 0;
            long lo = 1;
            long hi = Math.Min(n, 3037000499L);
            long answer = 0;
            while (lo <= hi)
            {
                long mid = lo + (hi - lo) / 2;
                if (mid <= n / mid) { answer = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return answer;
        }

        public static long Damage(long weapon, int powerBp, long mainStat, int additiveBp,
            long armor, int critChanceBp, DeterministicRng rng, out bool crit)
        {
            crit = rng.NextBasisPoints() < ClampInt(critChanceBp, 0, 10000);
            long damage = checked(weapon * powerBp) / BasisPoints;
            damage = checked(damage * (BasisPoints + mainStat * 10)) / BasisPoints;
            damage = checked(damage * (BasisPoints + additiveBp)) / BasisPoints;
            if (crit) damage = checked(damage * 15000) / BasisPoints;
            damage = checked(damage * BasisPoints) / (BasisPoints + Math.Max(0, armor));
            return Math.Max(1, damage);
        }
    }

    public sealed class MonsterState
    {
        public AshenCrypt.MemoryForge.NpcMind Mind { get; internal set; }
        public int Id;
        public int Kind; // 0: ghoul, 1: knight, 2: boss
        /// <summary>Named catalog identity, assigned by the spawn definition. Unnamed creatures keep null.
        /// Like role and family this is reconstructed from the saved layout, never supplied by a save.</summary>
        public string DefinitionId { get; internal set; }
        /// <summary>Content family; Legacy for every monster spawned before roles existed.</summary>
        public MonsterFamily Family = MonsterFamily.Legacy;
        /// <summary>Explicit combat role; None keeps the legacy behaviour and world hash.</summary>
        public MonsterRole Role = MonsterRole.None;
        public long Xmm;
        public long Zmm;
        public long PreviousXmm;
        public long PreviousZmm;
        public int Health;
        public int MaxHealth;
        public int AttackCooldownTicks;
        // Read-only projection of the last immediate strike. Combat, replay hashes and saves never consume it.
        public (long Xmm, long Zmm)? LastImmediateStrikeTarget { get; internal set; }
        public bool LootGranted;
        // The ember-warden's countdown is part of the authoritative replay state.
        public int BossWindupTicks;
        public int BossPulseCooldownTicks;
        public RiftFoe Rift { get; internal set; }
        // A windup belongs to the current encounter. A cold load restores the committed form
        // and health, never an old impact. The projection reads the same fixed circle as the hit.
        public int RiftPhase => Rift == RiftFoe.None ? 0 : Rift != RiftFoe.Warlord ? 1 :
            3L * Health > 2L * MaxHealth ? 1 : 3L * Health > MaxHealth ? 2 : 3;
        public bool RiftWarning => Rift != RiftFoe.None && !IsDead && BossWindupTicks > 0;
        public int RiftWarningTicks => RiftWarning ? BossWindupTicks : 0;
        public int RiftWarningTotalTicks { get; internal set; }
        public bool RiftTransforming => RiftWarning && Rift == RiftFoe.LittleDemon;
        public bool RiftCasting { get; internal set; }
        public long RiftTargetXmm { get; internal set; }
        public long RiftTargetZmm { get; internal set; }
        public long RiftRadiusMm { get; internal set; }
        internal int RiftDamage, RiftComboLeft;
        /// <summary>
        /// Combat v2: ticks the creature still stands after its blow (issue #127). Derived from the attack cooldown,
        /// which the worlds save, so the pause comes back with a save instead of living in an unsaved counter.
        /// Legacy creatures keep moving while their cooldown runs; the value says nothing about them. The bear and
        /// the Rattler rest in their own encounters for the whole cooldown, one tick more than an ordinary creature.
        /// </summary>
        public int RecoveryTicksLeft
        {
            get
            {
                if (BossWindupTicks != 0) return 0;
                return Kind == 4 || Kind == 5 ? AttackCooldownTicks : Math.Max(0, AttackCooldownTicks - 1);
            }
        }
        /// <summary>Combat v2: the running windup is the ember warden's pulse, not a melee swing; false in legacy worlds.</summary>
        public bool PulseWindup;
        /// <summary>Combat v2: the running windup is aimed at the companion, not at the player; false in legacy worlds.</summary>
        public bool WindupAtCompanion;
        /// <summary>Combat v2 (owner 2026-12-16, path A): its stance is broken; it stands without a blow. Read-only projection.</summary>
        public bool Staggered { get; internal set; }
        /// <summary>Combat v2: knocked to the ground; it lies until its pause runs out. Read-only projection.</summary>
        public bool KnockedDown { get; internal set; }
        /// <summary>
        /// Combat v2: how much the current flurry wore the stance, and the ticks since its last hit. Not saved: a
        /// loaded world starts with whole stances, and staggering or lying creatures come back as creatures in their
        /// pause, which the saved cooldown already carries.
        /// </summary>
        internal int StanceDamage, StanceQuietTicks;

        /// <summary>Added to the saved cooldown of a creature whose announced blow is aimed at the companion.</summary>
        internal const int SavedCompanionTarget = 32;
        /// <summary>The longest cooldown a legacy creature holds under combat v1: 17 ticks after its blow.</summary>
        internal const int LongestSavedCooldown = 17;
        /// <summary>
        /// The longest cooldown a creature of this role can hold (#223, role creatures in the crypt): its role cooldown
        /// under combat v1 or its whole swing under combat v2. Legacy creatures hold at least the 17 above; since revision
        /// 8 their whole swing is longer (ghouls 24, knights 26, bosses 30), and a save taken during it must load.
        /// </summary>
        internal static int LongestSavedCooldownFor(MonsterRole role, int kind)
        {
            int swing = CombatV2Rules.EnemyWindupTicks(role, kind) + 1 + CombatV2Rules.EnemyRecoveryTicks(role, kind);
            return Math.Max(role == MonsterRole.None ? LongestSavedCooldown : MonsterRoles.AttackCooldownTicks(role), swing);
        }
        /// <summary>The longest cooldown any creature can hold; it stays below the companion mark.</summary>
        internal static int LongestSavedCooldownOfAnyRole
        {
            get
            {
                int longest = LongestSavedCooldown;
                foreach (MonsterRole role in Enum.GetValues(typeof(MonsterRole)))
                    for (int kind = 0; kind <= 3; kind++) longest = Math.Max(longest, LongestSavedCooldownFor(role, kind));
                return longest;
            }
        }
        /// <summary>
        /// The one number the saved worlds keep for a creature's attack: its cooldown, plus the target mark while a
        /// blow at the companion is announced. Legacy worlds never set the mark, so their saves stay as they were.
        /// </summary>
        internal int SavedCooldown { get { return AttackCooldownTicks + (WindupAtCompanion ? SavedCompanionTarget : 0); } }
        /// <summary>
        /// Read that number back from a save, which is untrusted: the cooldown must be within the creature's limit, and
        /// the target mark is only valid on a cooldown that belongs to a blow still being announced. A revision-7 save
        /// may carry the mark on a cooldown of that revision's warning, which revision 8 reads as a pause: it is accepted
        /// as written, so the layered save readers still find their bytes, and the world drops the mark with the blow
        /// when it is built (RestoreAnnouncedBlows, the fallen included). A floor or world that is never built again keeps
        /// such a mark in every later save, so the revision-7 band is a permanent part of this reader. A mark on any other
        /// cooldown without a warning stays refused.
        /// </summary>
        internal bool TryReadSavedCooldown(long saved)
        {
            bool atCompanion = saved >= SavedCompanionTarget;
            long cooldown = atCompanion ? saved - SavedCompanionTarget : saved;
            if (cooldown < 0 || cooldown > LongestSavedCooldownFor(Role, Kind)) return false;
            if (atCompanion && CombatV2Rules.EnemyWindupTicksLeft(Role, Kind, (int)cooldown) == 0 &&
                !CombatV2Rules.InRevision7WindupBand(Role, Kind, (int)cooldown)) return false;
            AttackCooldownTicks = (int)cooldown; WindupAtCompanion = atCompanion;
            return true;
        }
        public bool IsDead { get { return Health <= 0; } }
    }

    public sealed class LootState
    {
        public LootItem Item { get; internal set; }
        public bool HasFieldPauldron { get; internal set; }
        public int Id;
        public long Xmm;
        public long Zmm;
        public int WeaponBonus;
    }

    public sealed class SkillResult
    {
        public bool Activated;
        /// <summary>Skill slot of a combat-v2 impact (-1 for legacy results); presentation only.</summary>
        public int Slot = -1;
        public int TotalDamage;
        public int Hits;
        public int Kills;
        public string Message = "";
        /// <summary>Position of the accepted target when the ability was executed; presentation facing only.</summary>
        public bool HasTarget;
        public long TargetXmm, TargetZmm;
        /// <summary>Stable identity of an explicitly committed strike target, including an invalidated miss. Null for free attacks.</summary>
        public int? CommittedTargetId;
        /// <summary>Monsters that actually took damage, in application order; presentation hit reactions only.</summary>
        public readonly System.Collections.Generic.List<int> HitMonsterIds = new System.Collections.Generic.List<int>();
        // Presentation receipt of the original roll. Never sampled a second time.
        public readonly System.Collections.Generic.List<int> CriticalMonsterIds = new System.Collections.Generic.List<int>();
        /// <summary>Weapon-skill levels gained by this activation and the trained type; presentation feedback only.</summary>
        public int WeaponLevelUps;
        public WeaponFamily? TrainedFamily;
        /// <summary>Shots that missed (only the bow can miss); they deal and train nothing.</summary>
        public int Misses;
    }

    /// <summary>Standalone single-player simulation. Not a network server or a clone of any proprietary engine.</summary>
    public sealed partial class ArenaSimulation
    {
        public const int TickMs = 100;
        public const long ArenaLimitMm = 27000L;
        public const long PlayerSpeedMmPerTick = 620L;
        public const long MonsterSpeedMmPerTick = 260L;
        /// <summary>The ember warden's pulse: eight warning ticks, and 55 ticks until the next one may start.</summary>
        public const int EmberPulseWarningTicks = 8, EmberPulseCooldownTicks = 55;
        /// <summary>The pulse begins when the player is within this distance of the warden.</summary>
        public const long EmberPulseStartRangeMm = 10000L;
        public const long PlayerRadiusMm = 450L;
        public const long PickupRadiusMm = 1600L;
        public const long PassageXmm = 0L;
        public const long PassageZmm = 24000L;
        public const long PassageRadiusMm = 1800L;
        // The first Rift's canonical arrival (also the authored rest anchor).
        internal const long RiftArrivalXmm = 0L, RiftArrivalZmm = -23000L;
        internal const long RiftArrivalFacingXbp = 0L, RiftArrivalFacingZbp = 10000L;
        // The north trigger starts exactly one road arrival offset from the neighbouring origin.
        public const long NorthGateRoadOffsetMm = PassageZmm - PassageRadiusMm + 21000L;
        public const long EmberPulseRadiusMm = 4000L;
        public const long CampXmm = -4500L;
        public const long CampZmm = -6000L;
        public const long NpcInteractionRadiusMm = 2400L;
        public bool AtWorldPassage
        {
            get
            {
                if (InJourney || InWoodlandRegion) return false;
                if (InRavenRefuge) return AtRavenRefugeExit;
                if (AtRavenRefugeDoor) return true;
                if (InKilnYard) return DistanceSquared(PlayerXmm, PlayerZmm, KilnLayout.ExitXmm, KilnLayout.ExitZmm) <= FixedMath.Square(PassageRadiusMm);
                if (InCourt && AtKilnSideGate) return true;
                return DistanceSquared(PlayerXmm, PlayerZmm, InCourt ? CourtLayout.ExitXmm : PassageXmm, InCourt ? CourtLayout.ExitZmm : PassageZmm) <= FixedMath.Square(PassageRadiusMm);
            }
        }
        /// <summary>
        /// Aschenwacht between the old crypt and the village: forecourt and bell court, open air, no fight. Its side yard, the
        /// Brennerhof, belongs to Aschenwacht in the save but is a place of its own (<see cref="InKilnYard"/>).
        /// </summary>
        public bool InCourt { get { return Progression.InCourt && !Progression.InKilnYard && !Progression.InRavenRefuge; } }

        /// <summary>Use the existing passage gate and carry surviving player resources into the next approved world.</summary>
        public ArenaSimulation TryTraversePassage()
        {
            if (Progression.PilgrimWalk.HasValue && !_preparingPilgrim) return null;
            if(InPilotRedCryptTechnical||Progression.PilotHiddenFjordVisit.HasValue||Progression.PilotAlchemistHutVisit.HasValue)return null;
            if((Progression.PilotRoadTransit.HasValue&&!_pilotRoadPreparing)||(Progression.PilotCityTransit.HasValue&&!_pilotCityPreparing))return null;
            if (AtJourneyPassage) return TraverseJourney();
            if (AtWoodlandPassage) return TraverseWoodland();
            if (!AtAnyPassage || GameOver) return null;
            ArenaSimulation next = InRavenRefuge || AtRavenRefugeDoor ? TraverseRavenRefuge()
                : AtNordwechsel ? EnterNordwechsel()
                : InNordwechselRift ? TryAdvanceCrypt()
                : InKilnYard ? TryLeaveKilnYard()
                : InCourt && AtKilnSideGate ? TryEnterKilnYard()
                : AtVillageCourtGate || (InCourt && Progression.EntryAct == 2) ? TraverseCourtVisit()
                : Progression.EntryAct >= 2 ? TraverseHunger(AtReturnPassage)
                : Progression.EntryAct == 1 && !InCourt ? TryEnterCourt() : TryAdvanceCrypt();
            return PreparePassageArrival(next);
        }

        private ArenaSimulation PreparePassageArrival(ArenaSimulation next)
        {
            if (next == null) return null;
            next.PlayerHealth = Math.Min(PlayerHealth, next.MaxPlayerHealth);
            next.Resource = Resource;
            for (int i = 0; i < Cooldowns.Length; i++) next.Cooldowns[i] = Cooldowns[i];
            if (next.InRavenRefuge)
            {
                next.PlayerXmm=next.PrevPlayerXmm=RavenRefuge.SpawnX;
                next.PlayerZmm=next.PrevPlayerZmm=RavenRefuge.SpawnZ;
            }
            else if (InRavenRefuge && next.InCourt)
            {
                next.PlayerXmm=next.PrevPlayerXmm=RavenRefuge.ReturnX;
                next.PlayerZmm=next.PrevPlayerZmm=RavenRefuge.ReturnZ;
            }
            else if (next.InKilnYard)
            {
                next.PlayerXmm = next.PrevPlayerXmm = KilnLayout.SpawnXmm;
                next.PlayerZmm = next.PrevPlayerZmm = KilnLayout.SpawnZmm;
            }
            else if (next.InCourt && InKilnYard)
            {
                next.PlayerXmm = next.PrevPlayerXmm = KilnYard.CourtReturnXmm;
                next.PlayerZmm = next.PrevPlayerZmm = KilnYard.CourtReturnZmm;
            }
            else if (InCourt && next.IsVillage && Progression.EntryAct == 2)
            {
                next.PlayerXmm = next.PrevPlayerXmm = 0;
                next.PlayerZmm = next.PrevPlayerZmm = -22000;
            }
            else if (IsVillage && Progression.EntryAct == 2 && next.Progression.EntryAct == 3 ||
                     Progression.EntryAct == 3 && next.IsVillage && next.Progression.EntryAct == 2 ||
                     CombatV2 && (Progression.EntryAct == 3 && next.Progression.EntryAct == 4 ||
                                  Progression.EntryAct == 4 && next.Progression.EntryAct == 3))
            {
                // Both charts describe the same road. Keep the actual stride, including
                // its previous sample for interpolation. Do not spend a second tick.
                // AC8/AC9 predate movement checkpoints at the mill and retain
                // the legacy spawn. Combat V2 owns the active street samples.
                long shift = Progression.EntryAct < next.Progression.EntryAct ?
                    -NorthGateRoadOffsetMm : NorthGateRoadOffsetMm;
                if (!next.CanStand(PlayerXmm, PlayerZmm + shift) ||
                    !next.CanStand(PrevPlayerXmm, PrevPlayerZmm + shift)) return null;
                next.PlayerXmm = PlayerXmm;
                next.PlayerZmm = PlayerZmm + shift;
                next.PrevPlayerXmm = PrevPlayerXmm;
                next.PrevPlayerZmm = PrevPlayerZmm + shift;
                next.FacingXbp = FacingXbp;
                next.FacingZbp = FacingZbp;
                next._directionXbp = _directionXbp;
                next._directionZbp = _directionZbp;
                // SaveRoadPlayer takes ownership below. A save between arrival and
                // the next tick must already contain the previous movement sample.
                if (next.CombatV2 && !next.Progression.BorderlandUsed &&
                    (next.Progression.OnRoadApproach || next.RegionalMap != null &&
                     (next.Progression.EntryAct == 3 || next.Progression.EntryAct == 4)))
                    next.Progression.CaptureRoadApproach = next.CaptureStreetStep;
            }
            else if (!(IsVillage && next.InCourt))
                next.PlayerZmm = next.PrevPlayerZmm = next.InCourt ? CourtLayout.SpawnZmm :
                    next.InNordwechselRift ? RiftArrivalZmm : next.Progression.HungerStage > 0 ?
                    (next.Progression.EntryFromNorth ? 21000L : -21000L) : -23000L;
            next.BindCompanion(true);
            next.SaveRoadPlayer(); next.SaveInvestigationPlayer(); next.SaveDungeonPlayer();
            return next;
        }

        private readonly DeterministicRng _rng;
        private readonly ulong _runSeed;
        private readonly LootCatalog _lootCatalog;
        public System.Numerics.BigInteger CryptDepth { get; private set; }
        public int ChapterId { get { return CryptDepth.IsOne ? 1 : 2; } }
        public string ChapterName { get { return InImmergruenCastle ? "Immergrün – Die Burg" : InImmergruen ? "Immergrün" : InJourney ? (InJourneyCave ? "Seitenhöhle – Ebene " + Progression.Journey.Depth : "Waldweg jenseits von Aschenzoll") : InWoodlandRegion ? (InForest ? "Der Wald nach Aschenzoll" : Progression.EntryAct == 9 ? "Die Bärenhöhle" : BorderlandMaps.FjordTitle(FjordPlace)) : InDungeon ? "Krypta unter der Muehle - Ebene " + Progression.Dungeon.Depth : Progression.EntryAct == 7 ? "Das Rattlernest" : Progression.EntryAct == 6 ? "Die verborgene Krypta" : Progression.EntryAct == 5 ? "Der alte Speicher" : Progression.EntryAct == 4 ? "Die alte Muehle" : Progression.EntryAct == 3 ? "Die Aschestrasse" : InRavenRefuge ? "Aschenwacht – Zuflucht der Schwarzen Raben" : InKilnYard ? KilnYard.Title : InCourt ? (PlayerZmm >= CourtLayout.BellCourtZmm ? "Aschenwacht – Der Glockenhof" : "Aschenwacht – Der entweihte Vorhof") : Progression.EntryAct == 2 ? (InsidePlace != VillagePlace.None ? VillagePlaceLayout.Name(InsidePlace) + " von Aschengrenze" : "Die Aschengrenze") : (ChapterId == 1 ? "Ashen Crypt" : "Ember Rift"); } }
        /// <summary>Legacy chapter one or the explicit entry's second act hosts the existing social scene.</summary>
        public bool IsVillage { get { return !InPilotRedCryptTechnical && ((Progression.EntryAct == 2 && !Progression.InCourt) || (Progression.EntryAct == 0 && ChapterId == 1)); } }
        public bool CryptCleared { get { return !GameOver && Monsters.TrueForAll(m => m.IsDead || m.Rift == RiftFoe.Warlord); } }
        private long _directionXbp;
        private long _directionZbp;
        private int _nextLootId = 1;
        public ulong CurrentTick { get; private set; }
        public long PlayerXmm { get; private set; }
        public long PlayerZmm { get; private set; }
        public long PrevPlayerXmm { get; private set; }
        public long PrevPlayerZmm { get; private set; }
        public int PlayerHealth { get; private set; }
        public int MaxPlayerHealth { get { return CombatRules.MaximumHealth(Progression); } }
        public int Resource { get; private set; } = 100;
        public CharacterProgression Progression { get; private set; }
        public int WeaponBonus { get { return Progression.WeaponBonus; } }
        public int Kills { get; private set; }
        public System.Numerics.BigInteger LootCollected { get { return Progression.LootCollected; } }
        public bool GameOver { get { return PlayerHealth == 0; } }
        /// <summary>Enemy attacks that reached the player, and how many of them a shield blocked; feedback only.</summary>
        public int IncomingAttacks { get; private set; }
        public int BlockedAttacks { get; private set; }
        public readonly List<MonsterState> Monsters = new List<MonsterState>();
        public readonly List<LootState> GroundLoot = new List<LootState>();
        public readonly List<NpcAgent> Npcs = new List<NpcAgent>();
        public readonly int[] Cooldowns = new int[4];

        public ArenaSimulation(ulong seed, CharacterProgression progression = null)
            : this(seed, progression, progression?.EntryAct == CharacterProgression.NordwechselAct ?
                  progression.UnlockedCryptDepth : System.Numerics.BigInteger.One) { }

        public ArenaSimulation(ulong seed, CharacterProgression progression,
            System.Numerics.BigInteger cryptDepth)
            : this(seed, progression, cryptDepth, null) { }

        /// <summary>Explicit versioned loot opt-in preserves the legacy simulation and hash contract.</summary>
        public ArenaSimulation(ulong seed, CharacterProgression progression,
            System.Numerics.BigInteger cryptDepth, LootCatalog lootCatalog)
            : this(seed, progression, cryptDepth, lootCatalog, progression?.Journey.Maps) { }

        public ArenaSimulation(ulong seed, CharacterProgression progression,
            System.Numerics.BigInteger cryptDepth, LootCatalog lootCatalog, JourneyMapCatalog journeyMaps)
        {
            if (cryptDepth < System.Numerics.BigInteger.One)
                throw new ArgumentOutOfRangeException(nameof(cryptDepth));
            _runSeed = seed;
            _lootCatalog = lootCatalog;
            _journeyMaps = journeyMaps;
            CryptDepth = cryptDepth;
            Progression = progression ?? new CharacterProgression();
            if (Progression.Journey.Active && journeyMaps?.Resolve(Progression.Journey.MapHash) == null)
                throw new InvalidOperationException("Exact authored journey map unavailable");
            if (InNordwechselRift)
            {
                if (cryptDepth != Progression.UnlockedCryptDepth || !Progression.HasNordwechselCheckpoint)
                    throw new ArgumentException("Nordwechsel requires the reported station and its unlocked depth.", nameof(progression));
            }
            else if (Progression.EntryAct > 0 && !cryptDepth.IsOne)
                throw new ArgumentOutOfRangeException(nameof(cryptDepth), "The prologue requires its depth-one checkpoint.");
            if(InPilotRedCryptTechnical)
            {
                PlayerHealth=MaxPlayerHealth;_rng=new DeterministicRng(seed);InitializePilotRedCryptTechnical();
                Progression.JourneyCapture=SavePilotRedCryptTechnicalPlayer;
                RestoreAnnouncedBlows();CaptureRestSpawns();return;
            }
            Progression.Supplies.EnterArea(SupplyArea);
            PlayerHealth = MaxPlayerHealth;
            _rng = new DeterministicRng(InJourney ? JourneySeed : InForest ? Progression.Woodland.Seed : InDungeon ? Progression.Dungeon.Seed : seed);
            if (InJourney) { InitializeJourney(); Progression.JourneyCapture = SaveJourneyPlayer; BindForge(); CaptureRestSpawns(); return; }
            Progression.JourneyCapture = SaveJourneyPlayer;
            if (IsVillage)
            {
                Npcs.Add(new NpcAgent(0, Progression.Social.GetMemory(0), -3600, -3400));
                Npcs.Add(new NpcAgent(1, Progression.Social.GetMemory(1), -5500, -6000));
                Npcs.Add(new NpcAgent(2, Progression.Social.GetMemory(2), -6500, -3500));
            }
            else if (Progression.EntryAct == 0) Npcs.Add(new NpcAgent(0, Progression.Social.GetMemory(0), -2000, -21000));
            if (Progression.EntryAct >= 2 && !InNordwechselRift && !Progression.InCourt)
            {
                PlayerZmm = PrevPlayerZmm = Progression.HungerStage > 0 ? (Progression.EntryFromNorth ? 21000L : -21000L) : -23000L;
                if (InWoodlandRegion) { InitializeWoodland(); BindForge(); CaptureRestSpawns(); return; }
                InitializeRoadEncounter();
                InitializeInvestigation();
                InitializeBorderlandVisit();
                RestorePilgrimSource();
                AddWaysideGroups();
                if (InDungeon)
                {
                    CurrentTick = Progression.Dungeon.Tick;
                    GroundLoot = Progression.Dungeon.Current.Loot;
                    Monsters.AddRange(Progression.Dungeon.Current.Monsters);
                }
                if (Progression.EntryAct == 7) Monsters.Add(Progression.Rattler.Creature);
                BindForge();
                CaptureRestSpawns();
                return;
            }
            if (InRavenRefuge)
            {
                PlayerXmm=PrevPlayerXmm=RavenRefuge.SpawnX;
                PlayerZmm=PrevPlayerZmm=RavenRefuge.SpawnZ;
                BindForge();CaptureRestSpawns();return;
            }
            if (InKilnYard)
            {
                // Nothing fights in the Brennerhof either: the wanderer stands inside its south gate.
                PlayerXmm = PrevPlayerXmm = KilnLayout.SpawnXmm;
                PlayerZmm = PrevPlayerZmm = KilnLayout.SpawnZmm;
                BindForge();
                CaptureRestSpawns();
                return;
            }
            if (InCourt)
            {
                // Nothing fights here: the wanderer steps out of the crypt portal and may look around. Once he has been in the
                // Brennerhof, the side gate he last came out of is where he resumes.
                PlayerXmm = PrevPlayerXmm = Progression.KilnVisited ? KilnYard.CourtReturnXmm : CourtLayout.SpawnXmm;
                PlayerZmm = PrevPlayerZmm = Progression.KilnVisited ? KilnYard.CourtReturnZmm : CourtLayout.SpawnZmm;
                if (Progression.EntryAct == 2 && Progression.IsCheckpointLanternLit(CheckpointLanternAreaId) &&
                    TryGetCheckpointLanternAnchor(out long checkpointX, out long checkpointZ))
                {
                    PlayerXmm = PrevPlayerXmm = checkpointX;
                    PlayerZmm = PrevPlayerZmm = checkpointZ;
                }
                else if (Progression.EntryAct == 2)
                {
                    PlayerXmm = PrevPlayerXmm = CourtRevisitXmm;
                    PlayerZmm = PrevPlayerZmm = CourtRevisitZmm;
                }
                RestorePilgrimSource();
                if (!Progression.PilgrimWalk.HasValue)
                {
                    PlaceAschbeter();
                    PlaceTotenhainWatch();
                } // owner 2026-12-17: the undead of the Totenhain, beside the crypt's creatures
                BindForge();
                CaptureRestSpawns();
                return;
            }
            if (InNordwechselRift)
            {
                PlayerXmm = PrevPlayerXmm = RiftArrivalXmm;
                PlayerZmm = PrevPlayerZmm = RiftArrivalZmm;
                FacingXbp = RiftArrivalFacingXbp; FacingZbp = RiftArrivalFacingZbp;
            }
            AddJourneyRoster(Monsters, cryptDepth, Progression);
            BindForge();
            CaptureRestSpawns();
        }

        internal static void AddCryptRoster(List<MonsterState> roster, System.Numerics.BigInteger cryptDepth)
        {
            // Fixed bounds preserve finite combat arithmetic even for astronomical depth.
            int depthScale = (int)System.Numerics.BigInteger.Min(cryptDepth - 1, 10000);
            if (cryptDepth.IsOne)
            {
                roster.Add(NewMonster(1, 0, 3600, 2400, 320));
                roster.Add(NewMonster(2, 1, -4800, 2400, 650));
                roster.Add(NewMonster(3, 2, 0, 8000, 2400));
            }
            else
            {
                // New chapter: ash hunter, ember knight and a distinct channeling boss.
                roster.Add(NewMonster(1, 0, -5000, 5500, 420 + depthScale * 25));
                roster.Add(NewMonster(2, 1, 6000, 4500, 770 + depthScale * 55));
                roster.Add(NewMonster(3, 3, 0, 12000, 2800 + depthScale * 200));
            }
        }

        // Availability is derived from the installed art, not stored in the character checkpoint.
        // Pass it to the fresh progression when a passage reloads that checkpoint.
        private bool TryCopyProgressionForTravel(out CharacterProgression next)
        {
            if (Progression.PilgrimWalk.HasValue && !_preparingPilgrim) { next = null; return false; }
            if (!CharacterProgression.TryLoad(Progression.SaveString(), _journeyMaps, out next)) return false;
            if (_preparingPilgrim) next.SetPilgrimWalk(null);
            if (Progression.JewelryDropsEnabled) next.EnableJewelryDrops();
            return true;
        }

        /// <summary>
        /// The passage of the cleared entry crypt leads into the bell court, not straight to the village. The same
        /// conditions as for any advance hold: every guardian down, nothing left on the ground.
        /// </summary>
        public ArenaSimulation TryEnterCourt()
        {
            if (Progression.EntryAct != 1 || Progression.InCourt || !CryptCleared || LootOnGround ||
                CryptDepth != Progression.UnlockedCryptDepth) return null;
            CharacterProgression nextProgress;
            if (!TryCopyProgressionForTravel(out nextProgress)) return null;
            if (!nextProgress.EnterCourt()) return null;
            return new ArenaSimulation(_runSeed, nextProgress, CryptDepth, _lootCatalog, _journeyMaps);
        }

        /// <summary>Advance only after victory and all loot pickup; permanent character is reused.</summary>
        public ArenaSimulation TryAdvanceCrypt()
        {
            if (Progression.EntryAct >= 2 && !InNordwechselRift) return null;
            if (!CryptCleared || LootOnGround || (InNordwechselRift && !AtWorldPassage) ||
                CryptDepth != Progression.UnlockedCryptDepth) return null;
            CharacterProgression nextProgress;
            if (!TryCopyProgressionForTravel(out nextProgress)) return null;
            if (Progression.EntryAct == 1)
            {
                if (!nextProgress.EnterVillage()) return null;
                return new ArenaSimulation(_runSeed, nextProgress, CryptDepth, _lootCatalog, _journeyMaps);
            }
            if (!nextProgress.TryUnlockNextCryptDepth(CryptDepth)) return null;
            if (InNordwechselRift)
            {
                nextProgress.Regions.Clear(RegionNetwork.Glutklamm);
                nextProgress.Regions.Enter(RegionNetwork.Glutklamm, nextProgress.EntryAct);
            }
            return new ArenaSimulation(_runSeed, nextProgress,
                nextProgress.UnlockedCryptDepth, _lootCatalog, _journeyMaps);
        }

        private static MonsterState NewMonster(int id, int kind, long x, long z, int health)
        {
            return new MonsterState { Id = id, Kind = kind, Xmm = x, Zmm = z,
                PreviousXmm = x, PreviousZmm = z, Health = health, MaxHealth = health };
        }

        internal static (long X, long Z) NormalizeMoveInput(long xbp, long zbp)
        {
            xbp = FixedMath.Clamp(xbp, -10000, 10000);
            zbp = FixedMath.Clamp(zbp, -10000, 10000);
            long squared = xbp * xbp + zbp * zbp;
            if (squared < 40000) return (0, 0);
            long magnitude = FixedMath.IntegerSqrt(squared);
            return (xbp * 10000 / magnitude, zbp * 10000 / magnitude);
        }

        public void SetMoveInput(long xbp, long zbp)
        {
            var input = NormalizeMoveInput(xbp, zbp);
            if (Progression.PilgrimWalk.HasValue)
            {
                _pilgrimInput = -(Progression.PilgrimWalk.Value.FromCourt ? input.X : input.Z);
                return;
            }
            _directionXbp = input.X;
            _directionZbp = input.Z;
        }

        public NpcAgent NearestNpc()
        {
            NpcAgent found = null;
            long distance = FixedMath.Square(NpcInteractionRadiusMm);
            foreach (NpcAgent npc in Npcs)
            {
                long d = DistanceSquared(PlayerXmm, PlayerZmm, npc.Xmm, npc.Zmm);
                if (d < distance) { found = npc; distance = d; }
            }
            return found;
        }

        /// <summary>
        /// The stolen supplies scene reuses canonical camp stock, direct Mara memory and
        /// the existing NPC cooldown/proximity contract. No independent quest ledger.
        /// </summary>
        public SocialResult DonateCampRation()
        {
            var result = new SocialResult();
            if (!IsVillage)
            {
                result.Text = "Nur in der Aschengrenze gibt es Maras Lager.";
                return result;
            }
            if (GameOver)
            {
                result.Text = "Du bist kampfunfaehig und kannst nichts abgeben.";
                return result;
            }
            if (ArrivalScenePending) { result.Text = ListenFirst; return result; }
            // The story village decides Mara's rations once; the legacy arena village keeps its open camp.
            if (Progression.EntryAct == 2 && !CampDecisionOpen) { result.Text = CampAlreadyDecided; return result; }
            NpcAgent mara = Npcs.Find(n => n.Id == SocialLedger.MaraNpcId);
            if (mara == null)
            {
                result.Text = "Mara ist hier nicht anzutreffen.";
                return result;
            }
            if (mara.Memory.Health == 0)
            {
                result.Text = "Mara ist bewusstlos und kann nichts annehmen.";
                return result;
            }
            if (mara.InteractionCooldownTicks > 0)
            {
                result.Text = "Warte, Mara braucht einen Moment vor der naechsten Uebergabe.";
                return result;
            }
            if (DistanceSquared(PlayerXmm, PlayerZmm, mara.Xmm, mara.Zmm) >
                FixedMath.Square(NpcInteractionRadiusMm))
            {
                result.Text = "Nur direkt bei Mara kannst du eine Lagerration abgeben.";
                return result;
            }
            if (!Progression.Social.DonateCampRation(SocialLedger.MaraNpcId))
            {
                result.Text = Progression.Social.CampProvisions >= SocialLedger.CampCapacity ?
                    "Maras Lager ist voll. Keine Ration verbraucht." :
                    "Du hast keinen Proviant zum Uebergeben.";
                return result;
            }
            mara.InteractionCooldownTicks = 10;
            var donation = RememberNpcAction(mara,NpcAction.Help,true,"camp.donation");
            bool refilled = RecordCampRefill();
            // Filling the camp is the decision for the first way, with or without Mara's thanks.
            if (Progression.Social.CampProvisions >= SocialLedger.CampCapacity) RecordCampDecision("replaced", donation);
            result.Accepted = true;
            result.SpeakerId = SocialLedger.MaraNpcId; result.Speech = SpeechLine.ThankHelp;
            int missing = SocialLedger.CampCapacity - Progression.Social.CampProvisions;
            if (!refilled && missing > 0) result.MissingCampRations = missing;
            result.Text = refilled ? "Mara: Das Lager ist wieder voll. Danke, das vergesse ich dir nicht. Nebenaufgabe erledigt." :
                missing > 0 ? "Mara nimmt eine echte Ration an. Noch " + missing + (missing == 1 ? " Ration fehlt." : " Rationen fehlen.") :
                "Mara nimmt eine echte Ration an. Das Lager ist voll.";
            return result;
        }

        /// <summary>Entry-only direct ration theft with the supplier's existing cooldown and local guard perception.</summary>
        public SocialResult TakeCampRation()
        {
            var result = new SocialResult();
            if (Progression.EntryAct != 2 || GameOver) return result;
            if (!CampDecisionOpen) { result.Text = ArrivalScenePending ? ListenFirst : CampAlreadyDecided; return result; }
            NpcAgent mara = Npcs.Find(n => n.Id == SocialLedger.MaraNpcId);
            if (mara == null || mara.InteractionCooldownTicks > 0 || mara.Memory.Health == 0 ||
                DistanceSquared(PlayerXmm, PlayerZmm, mara.Xmm, mara.Zmm) > FixedMath.Square(NpcInteractionRadiusMm) ||
                !EntryWorldLayout.HasSight(PlayerXmm, PlayerZmm, mara.Xmm, mara.Zmm))
            { result.Text = "Nur unmittelbar bei Mara kannst du nach ihren Vorräten greifen."; return result; }
            if (!Progression.Social.TakeCampRation())
            { result.Text = "Das Lager ist leer. Du nimmst nichts."; return result; }
            mara.InteractionCooldownTicks = 10;
            result.Accepted = true;
            NpcAgent guard = Npcs.Find(n => n.Id == 2);
            bool witnessed = guard != null && guard.Memory.Health > 0 &&
                DistanceSquared(PlayerXmm, PlayerZmm, guard.Xmm, guard.Zmm) <= FixedMath.Square(8000) &&
                EntryWorldLayout.HasSight(PlayerXmm, PlayerZmm, guard.Xmm, guard.Zmm);
            if (witnessed) Progression.Social.WitnessRationTheft(guard.Id);
            var theft = RememberNpcAction(mara,NpcAction.Rob,true,"camp.theft",witnessed?new[]{guard.Id}:Array.Empty<int>());
            RecordCampDecision("stolen", theft);
            result.SpeakerId = SocialLedger.MaraNpcId; result.Speech = SpeechLine.Robbed;
            result.Text = witnessed ? "Du nimmst eine Ration. Mara protestiert; Dorn hat den Diebstahl gesehen und greift ein." :
                "Du nimmst eine Ration. Mara merkt sich den Übergriff; Dorn hat ihn nicht gesehen.";
            return result;
        }

        public SocialResult InteractNpc(int id, NpcAction action)
        {
            var result = new SocialResult();
            if (GameOver || action < NpcAction.Greet || action > NpcAction.Rob) return result;
            // The authored first-arrival scene has sole input authority until its
            // one-time Core receipt exists; presentation gating is not sufficient.
            if (ArrivalScenePending) { result.Text = ListenFirst; return result; }
            NpcAgent npc = Npcs.Find(n => n.Id == id);
            if (npc == null || npc.InteractionCooldownTicks > 0 ||
                DistanceSquared(PlayerXmm, PlayerZmm, npc.Xmm, npc.Zmm) > FixedMath.Square(NpcInteractionRadiusMm)) return result;
            if (npc.Memory.Health == 0 && action != NpcAction.Rob && action != NpcAction.Help)
            { result.Text = "Diese Person ist bewusstlos."; return result; }
            bool wasAware=npc.Memory.Health>0;
            switch (action)
            {
                case NpcAction.Greet:
                    npc.Memory.Record(action, 0); string greeting = npc.Greeting(); result.Text = greeting;
                    string rumor = Progression.Social.RoadRumor(id); if (rumor.Length > 0) result.Text += " " + rumor;
                    string supplyNews = VillageSupplyNews(id); if (supplyNews.Length > 0) result.Text += " " + supplyNews;
                    result.GreetingParts = new[] { greeting, rumor, supplyNews };
                    // This greeting was range/cooldown/health validated by the existing Core owner.
                    // Record only a reference to what this NPC actually knows and just said;
                    // never infer knowledge for the player from the global event archive.
                    var campReceipt = LivingChronicle.HearAtRealGreeting(Progression, npc.Mind);
                    if (campReceipt != null)
                    {
                        result.ChronicleTextKey = "chronicle." + campReceipt.Event.Context;
                        result.ChronicleSpeakerId = npc.Mind.Id;
                        result.ChronicleKnowledgeOrigin = campReceipt.Origin;
                        result.ChronicleEventId = campReceipt.Event.Id;
                    }
                    break;
                case NpcAction.Help:
                    if (!Progression.Social.Help(id)) { result.Text = "Kein Bedarf oder kein Proviant."; return result; }
                    result.HelpedRole = npc.Role;
                    result.Text = "Du teilst Proviant und versorgst " + npc.Role + "."; break;
                case NpcAction.Attack:
                    if (Cooldowns[0] > 0) return result;
                    bool crit;
                    int damage = (int)Math.Min(npc.Memory.Health,
                        FixedMath.Damage(95L + WeaponBonus, 10000, 190, 2000, 1000, 1900, _rng, out crit));
                    npc.Memory.Health -= damage;
                    // A story-NPC is only ever knocked down, never permanently removed, while its quest is open.
                    if (npc.Memory.Health == 0) npc.Memory.RecoveryTicks = 300;
                    npc.Memory.Record(action, npc.Memory.Health == 0 ? 3 : 1);
                    Cooldowns[0] = 2;
                    result.AttackDamage = damage;
                    result.Text = "Uebergriff: " + damage + " Schaden. Diese Tat bleibt in Erinnerung."; break;
                case NpcAction.Rob:
                    if (!Progression.Social.Rob(id)) { result.Text = "Der Beutel ist leer."; return result; }
                    result.Text = "Du raubst den vorhandenen Muenzbeutel. Vertrauen zerbricht."; break;
            }
            if (npc.Memory.Health > 0)
            {
                result.SpeakerId = id;
                result.Speech = action == NpcAction.Greet ? NpcSpeech.Greeting(npc) :
                    action == NpcAction.Help ? SpeechLine.ThankHelp :
                    action == NpcAction.Attack ? SpeechLine.Hurt : SpeechLine.Robbed;
                if (action == NpcAction.Greet)
                {
                    result.FollowupSpeech = NpcSpeech.Rumor(Progression.Social, id);
                    LivingChronicle.HearRoadAtRealGreeting(Progression, npc.Mind, result.FollowupSpeech);
                    if (result.FollowupSpeech == SpeechLine.None && npc.Mind != null)
                    {
                        var forge = Progression.Social.Forge;
                        var memory = npc.Mind.Cognition.SocialRecall("player", forge.ProcessedTicks);
                        if (memory != null)
                        {
                            forge.Archive.Recollect(npc.Mind.Id, memory.EventId, forge.ProcessedTicks);
                            result.FollowupSpeech = NpcSpeech.Personal(memory);
                            string personal = NpcSpeech.Text(result.FollowupSpeech);
                            result.Text += " " + personal;
                            Array.Resize(ref result.GreetingParts, result.GreetingParts.Length + 1);
                            result.GreetingParts[result.GreetingParts.Length - 1] = personal;
                        }
                    }
                }
            }
            npc.InteractionCooldownTicks = 10;
            RememberNpcAction(npc,action,wasAware,action==NpcAction.Help?"provisions":"encounter");
            result.Accepted = true;
            return result;
        }

        private void MoveNpc(NpcAgent npc, long targetX, long targetZ, long speed)
        {
            long dx = targetX - npc.Xmm, dz = targetZ - npc.Zmm;
            long distance = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            if (distance == 0) return;
            long step = Math.Min(speed, distance);
            long nx = npc.Xmm + dx * step / distance, nz = npc.Zmm + dz * step / distance;
            if (CanStand(nx, nz)) { npc.Xmm = nx; npc.Zmm = nz; }
            else if (CanStand(nx, npc.Zmm)) npc.Xmm = nx;
            else if (CanStand(npc.Xmm, nz)) npc.Zmm = nz;
        }

        private void StepNpcs()
        {
            foreach (NpcAgent npc in Npcs)
            {
                npc.PreviousXmm = npc.Xmm; npc.PreviousZmm = npc.Zmm;
                // Combat v2: a cooldown above the pause after a blow is a running warning (see NpcAgent.WindupTicks).
                bool winding = CombatV2 && npc.WindupTicks > 0;
                if (npc.AttackCooldownTicks > 0) npc.AttackCooldownTicks--;
                if (npc.InteractionCooldownTicks > 0) npc.InteractionCooldownTicks--;
                if (npc.Memory.Health == 0)
                {
                    npc.Behavior = NpcBehavior.Downed;
                    // Knocked down while he swings: the announced blow is dropped, and with it its pause.
                    if (winding) npc.AttackCooldownTicks = 0;
                    if (npc.Memory.RecoveryTicks > 0) npc.Memory.RecoveryTicks--;
                    if (npc.Memory.RecoveryTicks == 0)
                    { npc.Memory.Health = NpcMemory.MaxHealth / 4; npc.Memory.Fatigue = 800; }
                    continue;
                }
                if (CurrentTick % 20 == 0) npc.Memory.Hunger = Math.Min(1000, npc.Memory.Hunger + 1);
                long distance = DistanceSquared(npc.Xmm, npc.Zmm, PlayerXmm, PlayerZmm);
                bool hostile = npc.Mood == NpcDisposition.Hostile;
                if (winding)
                {
                    // Combat v2: an announced blow resolves after its warning ticks. The villager stands while he swings;
                    // the blow lands only if the player is still in reach, and a villager who calmed down lets it drop.
                    if (!hostile) npc.AttackCooldownTicks = 0;
                    else
                    {
                        npc.Behavior = NpcBehavior.Attack;
                        // The warning has run out on this tick; what is left of the cooldown is the pause after the blow.
                        // Like a creature's announced blow it needs reach and sight when it lands, so it stops at a wall.
                        if (npc.WindupTicks == 0 && distance <= FixedMath.Square(CombatV2Rules.EnemyImpactReachMm) &&
                            CombatSight(npc.Xmm, npc.Zmm, PlayerXmm, PlayerZmm))
                        {
                            // A remembering villager chose this attack when the warning began; the damage that got
                            // through is credited to that decision, as it is for a creature's announced blow.
                            int prior = PlayerHealth;
                            ReceiveHit(40, true, npc.Xmm, npc.Zmm);
                            LearnHit(npc.Mind, prior - PlayerHealth, committed: true, targetId: "player");
                        }
                        if (GameOver) break;
                        continue;
                    }
                }
                // Combat v2: after his blow a hostile villager stands until his cooldown has run out, the opening to
                // hit back, as a creature stands through its recovery. One who calmed down goes about his day.
                if (CombatV2 && hostile && npc.AttackCooldownTicks > 0) { npc.Behavior = NpcBehavior.Attack; continue; }
                if(StepForgeNpc(npc,distance,hostile)){if(GameOver)break;continue;}
                if (hostile && distance < FixedMath.Square(14000))
                {
                    if (npc.Personality != NpcPersonality.Brave || npc.Memory.Health < NpcMemory.MaxHealth / 4)
                    {
                        npc.Behavior = NpcBehavior.Flee;
                        MoveNpc(npc, npc.Xmm + (npc.Xmm == PlayerXmm ? 1000 : npc.Xmm - PlayerXmm),
                            npc.Zmm + (npc.Zmm - PlayerZmm), 300);
                    }
                    else
                    {
                        npc.Behavior = NpcBehavior.Attack;
                        if (distance > FixedMath.Square(1500)) MoveNpc(npc, PlayerXmm, PlayerZmm, 240);
                        else if (npc.AttackCooldownTicks == 0)
                        {
                            if (CombatV2) npc.AttackCooldownTicks = CombatV2Rules.VillagerWindupTicks + CombatV2Rules.VillagerRecoveryTicks;
                            else { ReceiveHit(40, true, npc.Xmm, npc.Zmm); npc.AttackCooldownTicks = 15; }
                        }
                    }
                }
                else if (npc.Memory.Hunger >= 700)
                {
                    npc.Behavior = NpcBehavior.SeekFood;
                    if (DistanceSquared(npc.Xmm, npc.Zmm, CampXmm, CampZmm) <= FixedMath.Square(500) &&
                        Progression.Social.EatAtCamp(npc.Memory)) npc.Behavior = NpcBehavior.Eat;
                    else MoveNpc(npc, CampXmm, CampZmm, 170);
                }
                else if (npc.Memory.Fatigue >= 700 || (npc.Behavior == NpcBehavior.Rest && npc.Memory.Fatigue > 100))
                { npc.Behavior = NpcBehavior.Rest; npc.Memory.Fatigue = Math.Max(0, npc.Memory.Fatigue - 3);
                    npc.Memory.Health = Math.Min(NpcMemory.MaxHealth, npc.Memory.Health + 1); }
                else if (npc.Id == 0)
                {
                    npc.Behavior = NpcBehavior.Travel;
                    long targetZ = npc.PatrolIndex == 0 ? -3000 : -9000;
                    if (DistanceSquared(npc.Xmm, npc.Zmm, -2500, targetZ) < FixedMath.Square(300)) npc.PatrolIndex = 1 - npc.PatrolIndex;
                    MoveNpc(npc, -2500, targetZ, 170);
                    if (CurrentTick % 10 == 0) npc.Memory.Fatigue = Math.Min(1000, npc.Memory.Fatigue + 1);
                }
                else { npc.Behavior = NpcBehavior.Rest; npc.Memory.Fatigue = Math.Max(0, npc.Memory.Fatigue - 1); }
                if (GameOver) break;
            }
        }

        private static long DistanceSquared(long ax, long az, long bx, long bz)
        {
            return FixedMath.Square(ax - bx) + FixedMath.Square(az - bz);
        }

        // The same obstacle specification is used by player and monster movement.
        /// <summary>Apply arena bounds and the active chapter collision model using integer coordinates.</summary>
        public bool CanStand(long x, long z)
        {
            if(InPilotRedCryptTechnical)return RedCryptGeometry.CanStandWithGate(x,z,PilotRedCryptGateEligible);
            if (InJourney) return JourneyGeometry.CanStand(x,z) && (!InJourneyCave || Progression.Journey.Depth==Progression.Journey.FloorCount || z<=21000 || JourneyForwardOpen);
            if (InWoodlandRegion) return FjordActive ? PilotHubSpokeAllows(x)&&FjordMaps.CanStandAct10(x, z) : CanStandInWoodland(Progression.EntryAct, Progression.Woodland.Layout, x, z);
            if (IsVillage && Progression.EntryAct == 2)
            {
                // The rooms of the village houses lie outside the square; inside one, its walls and furniture decide.
                VillagePlace room = VillagePlaceLayout.RoomAt(x, z);
                if (room != VillagePlace.None) return VillagePlaceLayout.CanStandInRoom(room, x, z);
            }
            if (InRavenRefuge) return RavenRefuge.CanStand(x,z);
            if (InKilnYard) return CanStandInKilnYard(x, z);
            if (InCourt) return CourtLayout.CanStand(x, z) && !ChildChapel.IsBlocked(x, z, Progression.ChildChapelOpen) && !ChildMonument.Blocks(x, z);
            if (RegionalMap != null) return _journeyMaps.Borderland.CanStand(Progression.EntryAct, x, z);
            if (ChapterId == 1 && Progression.EntryAct == 1 && !InDungeon)
            {
                // The ossuary under the start crypt (owner 2026-12-05): south of the nave the stairs lead down to the
                // Sarkophaggalerie and the Reliquienhalle. In the nave the six pillars of the vault arches block.
                if (z < OssuaryEntryZmm) return OssuaryCanStand(x, z);
                if (OnNavePillar(x, z)) return false;
            }
            if (x < -ArenaLimitMm || x > ArenaLimitMm || z < -ArenaLimitMm || z > ArenaLimitMm) return false;
            if (InDungeon) return Progression.Dungeon.Current.Layout.CanStand(x, z) && (z <= 21000 || DungeonForwardOpen);
            if (Progression.EntryAct == 2) return EntryWorldLayout.CanStand(x, z);
            if (!InNordwechselRift && Progression.EntryAct >= 5) return CanStandInInvestigation(Progression.EntryAct, Progression.Investigation.Approach, x, z, Progression.Rattler.Active);
            if (!InNordwechselRift && Progression.EntryAct >= 3) return CanStandInHungerRegion(Progression.EntryAct, x, z);
            return CanStandStaticArena(x, z);
        }

        // The Rift surface uses these same bounds and pillar obstacles on both the
        // live movement path and the cold checkpoint reader.
        internal static bool CanStandStaticArena(long x, long z)
        {
            if (x < -ArenaLimitMm || x > ArenaLimitMm || z < -ArenaLimitMm || z > ArenaLimitMm) return false;
            long[] coordinates = { -7000, 7000 };
            foreach (long px in coordinates)
                foreach (long pz in coordinates)
                    if (DistanceSquared(x, z, px, pz) < FixedMath.Square(1200 + PlayerRadiusMm))
                        return false;
            return true;
        }

        /// <summary>The south wall of the start crypt; beyond it the first stair of the ossuary begins.</summary>
        public const long OssuaryEntryZmm = -27000L;

        /// <summary>
        /// Floor of the ossuary below the nave: an 18 m stair from 0 to -6 m (z -27..-45 m) into the Sarkophaggalerie, a
        /// second one from -6 to -12 m (z -81..-99 m) into the Reliquienhalle. Only the presentation uses heights.
        /// </summary>
        public static long OssuaryHeightMm(long z)
        {
            long descent = Math.Max(0, Math.Min(18000, OssuaryEntryZmm - z));
            long second = Math.Max(0, Math.Min(18000, -81000 - z));
            return -(descent + second) / 3;
        }

        /// <summary>
        /// Centres (z) of the pillar stations along both walls of the two halls, three per hall: 7, 19 and 31 m beyond the
        /// hall's north wall at z -45 m and -99 m, where the art stands its 2.7 m pillars.
        /// </summary>
        private static readonly long[] OssuaryStations = { -52000, -64000, -76000, -106000, -118000, -130000 };

        /// <summary>
        /// The end walls of the halls as pairs (z of the wall, |x| of its outer end): 1 m thick from |x| 4 m to the side
        /// wall, so the 8 m between them stay open where the stairs arrive and leave. The Reliquienhalle's west wall at
        /// z -138 m stays half a metre beyond the hall's end at z -137 m.
        /// </summary>
        private static readonly long[] OssuaryEndWalls = { -45000, 17000, -81000, 17000, -99000, 21000 };

        /// <summary>
        /// Walkable floor of the ossuary: the stairs are 6.8 m wide, the Sarkophaggalerie 33 m (to z -81 m) and the
        /// Reliquienhalle 41 m (to z -137 m); a pillar station at |x| 10.5 m blocks 4.2 m by 3.6 m, and no wanderer comes
        /// within his radius of an end wall.
        /// </summary>
        internal static bool OssuaryCanStand(long x, long z)
        {
            if (z < -137000) return false;
            if (z > -45000 || (z <= -81000 && z > -99000)) return Math.Abs(x) <= 3400;
            long halfWidth = z > -81000 ? 16500 : 20500;
            if (Math.Abs(x) > halfWidth) return false;
            foreach (long station in OssuaryStations)
                if (Math.Abs(z - station) < 1800 && Math.Abs(Math.Abs(x) - 10500) < 2100) return false;
            for (int i = 0; i < OssuaryEndWalls.Length; i += 2)
                if (Math.Abs(z - OssuaryEndWalls[i]) < 500 + PlayerRadiusMm && Math.Abs(x) > 4000 - PlayerRadiusMm &&
                    Math.Abs(x) < OssuaryEndWalls[i + 1] + PlayerRadiusMm) return false;
            return true;
        }

        /// <summary>The six pillars under the nave arches at |x| 15.5 m, z -14, 0 and 14 m (2.5 m square with the wanderer's reach).</summary>
        internal static bool OnNavePillar(long x, long z)
        {
            return Math.Abs(Math.Abs(x) - 15500) < 1250 && (Math.Abs(z + 14000) < 1250 || Math.Abs(z) < 1250 || Math.Abs(z - 14000) < 1250);
        }

        // One full ordinary step on foot or on the connecting deck.
        internal long WalkingStepMm => PlayerSpeedMmPerTick * Progression.MoveSpeedBp / 10000L;

        private void MovePlayer()
        {
            // Sneaking lowers the base speed; the weapon and shield movement profile applies to both.
            long baseSpeed = Progression.EntryAct == 7 && Progression.Rattler.Sneaking ? 240 : PlayerSpeedMmPerTick;
            long speed = baseSpeed * Progression.MoveSpeedBp / 10000L;
            long dx = _directionXbp * speed / 10000L;
            long dz = _directionZbp * speed / 10000L;
            SlidePlayer(dx, dz);
        }

        // Walking is continuous beyond both gate bands, including the return
        // from the mill. Keep interiors and separate expeditions on their rules.
        private bool OnContinuousStreet =>
            ChapterId == 1 && !InNordwechselRift && !InDungeon && !InJourney &&
            !InWoodlandRegion && !InRavenRefuge && !InKilnYard && !InPilotRedCryptTechnical &&
            (Progression.EntryAct == 2 && IsVillage && InsidePlace == VillagePlace.None ||
             Progression.EntryAct == 3 || Progression.EntryAct == 4);

        // Only for a normalized walking step that exceeded the squared budget
        // through integer rounding. Keep the lateral lane correction unchanged.
        internal static void TrimWalkingDiagonal(ref long dx, ref long dz, long limit)
        {
            if (Math.Abs(dx) >= Math.Abs(dz))
                dx = Math.Sign(dx) * FixedMath.IntegerSqrt(limit - dz * dz);
            else
                dz = Math.Sign(dz) * FixedMath.IntegerSqrt(limit - dx * dx);
        }

        /// <summary>
        /// One collision-checked displacement with a slide along walls; legacy and combat v2 movement share it. Immergrün's
        /// ground has half-metre cells, shorter than one stride: there the stride is taken in quarters, each with its own slide,
        /// so the hero enters lanes and stairs instead of stopping before them. Everywhere else it is one part, as before.
        /// </summary>
        private void SlidePlayer(long dx, long dz)
        {
            // The input length is an integer square root. A near-axial walk can
            // otherwise spend the whole equipped stride plus a lateral correction.
            // Trim only the larger component. Combat actions keep their own rules.
            long limit = FixedMath.Square(WalkingStepMm);
            if (dx * dx + dz * dz > limit && ActionKind == CombatActionKind.None &&
                (InCourt || OnContinuousStreet))
            {
                TrimWalkingDiagonal(ref dx, ref dz, limit);
            }
            int parts = InImmergruen ? 4 : 1;
            for (int i = 0; i < parts; i++)
            {
                long sx = dx * (i + 1) / parts - dx * i / parts, sz = dz * (i + 1) / parts - dz * i / parts;
                if (CanStandForPlayer(PlayerXmm + sx, PlayerZmm + sz)) { PlayerXmm += sx; PlayerZmm += sz; }
                else if (CanStandForPlayer(PlayerXmm + sx, PlayerZmm)) PlayerXmm += sx;
                else if (CanStandForPlayer(PlayerXmm, PlayerZmm + sz)) PlayerZmm += sz;
            }
        }

        private bool CanStandForPlayer(long x, long z) => CanStand(x, z) ||
            (InCourt && !Progression.ChildChapelOpen && CourtLayout.CanStand(x, z) && ChildChapel.CanEscape(PlayerZmm, x, z));

        public void Step()
        {
            if (Progression.PilgrimWalk.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilgrimWalk();
                return;
            }
            if(Progression.PilotHiddenFjordVisit.HasValue)
            {
                Impacts.Clear();Heals.Clear();StepPilotHiddenFjordTechnicalVisit(_directionXbp,_directionZbp);return;
            }
            if(Progression.PilotCliffVisit.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilotCliffVisit(_directionXbp,_directionZbp);
                return;
            }
            if(Progression.PilotAlchemistHutVisit.HasValue)
            {
                Impacts.Clear();Heals.Clear();StepPilotAlchemistHutVisit(_directionXbp);return;
            }
            if(Progression.PilotCityTransit.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilotCityTransit(_directionZbp);
                return;
            }
            if(Progression.PilotRoadTransit.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilotRoadTransit(_directionZbp);
                return;
            }
            if(Progression.PilotNorthVisit?.Returning==true)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilotNorthReturn(_directionZbp);
                return;
            }
            if (Progression.PilotNorthTransit.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                StepPilotNorthTransit(_directionZbp);
                return;
            }
            if (Progression.OpenWorldPilotTransit.HasValue)
            {
                Impacts.Clear(); Heals.Clear();
                OpenWorldPilotBridge.Advance(this, _directionXbp);
                return;
            }
            CurrentTick++;
            if (CombatV2 && !Progression.BorderlandUsed && Progression.CaptureRoadApproach == null &&
                (Progression.EntryAct == 3 || Progression.EntryAct == 4) && RegionalMap != null)
                Progression.CaptureRoadApproach = CaptureStreetStep;
            // What one tick decided is read by the presentation after it; a tick after defeat must not repeat it.
            Impacts.Clear();
            Heals.Clear();
            // #277: a save from before the flask may carry more heal potions than it holds; the first step after the load
            // gives the excess back as herbs, once (Restore keeps the save as written for its byte round trip).
            FlaskExcessConverted = Progression.Crafting.SettleFlaskExcess();
            if (Progression.Crafting.ActiveRegenTicks > 0 && PlayerHealth > 0)
                PlayerHealth = Math.Min(MaxPlayerHealth, PlayerHealth + Progression.Crafting.RegenPerTick);
            Progression.Crafting.AdvanceTick();
            Progression.CompanionRecovery.AdvanceTick(Progression.Companion);
            Progression.Village.AdvanceTick();
            Progression.Healing.AdvanceTick();
            var forge = Progression.Social.Forge;
            if (forge != null)
            {
                forge.ProcessedTicks = checked(forge.ProcessedTicks + 1);
                forge.Archive.AdvancePersonalTime(forge.ProcessedTicks);
            }
            PrevPlayerXmm = PlayerXmm;
            PrevPlayerZmm = PlayerZmm;
            foreach (MonsterState monster in Monsters)
            {
                monster.PreviousXmm = monster.Xmm;
                monster.PreviousZmm = monster.Zmm;
            }
            for (int i = 0; i < Cooldowns.Length; i++)
                if (Cooldowns[i] > 0) Cooldowns[i]--;
            if (GameOver) { StepRoadEncounter(); SaveInvestigationPlayer(); SaveDungeonPlayer(); SaveWoodlandPlayer(); return; }
            if (CombatV2) { AdvanceCombatBeforeMove(); MovePlayerV2(); }
            else MovePlayer();
            if (RegionalMap != null && !BorderlandMaps.InCore(PlayerXmm, PlayerZmm)) Progression.BorderlandUsed = true;
            if (InNordwechselRift) EnterRiftSpur();
            StepFreight();
            CalmVillagers();
            StepNpcs();
            // A villager's blow can end the game in this very tick. From then on the village rests like the rest
            // of the world: no work step is finished and no stock moves while the player is down.
            if (!GameOver) StepVillageEconomy();
            StepRoadEncounter();
            StepCompanion();
            StepRattler();
            StepInvestigation();
            StepRoomNetwork();
            StepAschbeter();
            StepTotenhainWatch();
            StepImmergruenCurfew();
            if (GameOver) { SaveDungeonPlayer(); SaveWoodlandPlayer(); return; }

            // A lethal enemy blow can immediately clear an explicit attack before this tick's stamina accounting.
            bool committedAttackRan = CombatV2 && CommittedTargetId.HasValue && IsAttack(ActionKind);
            AssignAttackPlaces();
            foreach (MonsterState enemy in Monsters)
            {
                if (enemy.IsDead || enemy.Kind == 4 || enemy.Kind == 5) continue;
                EnsureCreatureMind(enemy);
                if (enemy.AttackCooldownTicks > 0) enemy.AttackCooldownTicks--;
                if (CombatV2) SettleStance(enemy);
                if (enemy.BossPulseCooldownTicks > 0) enemy.BossPulseCooldownTicks--;
                if (StepRiftEnemy(enemy)) continue;
                if (CombatV2 && enemy.Role == MonsterRole.None && !enemy.PulseWindup && enemy.BossWindupTicks > 0)
                {
                    // Combat v2: a legacy melee swing was announced; it lands only if the player is still in reach.
                    // The ember warden's swing between two pulses is such a swing too; only his pulse resolves below.
                    enemy.BossWindupTicks--;
                    if (enemy.BossWindupTicks == 0)
                    {
                        // Hit or miss, the swing is spent: the creature stands through its recovery, the opening to
                        // punish. The cooldown set with the windup runs out exactly at the end of that pause.
                        if (enemy.WindupAtCompanion)
                        { enemy.WindupAtCompanion = false; StrikeCompanionInReach(enemy, CombatV2Rules.EnemyImpactReachMm); }
                        else if (CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm) &&
                            DistanceSquared(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm) <= FixedMath.Square(CombatV2Rules.EnemyImpactReachMm))
                            ReceiveCreatureHit(enemy, enemy.Kind >= 2 ? 105 : (enemy.Kind == 1 ? 60 : 40), committed: true);
                    }
                    continue;
                }
                // Combat v2: after the blow the creature stands while its cooldown runs. The cooldown is saved with the
                // world, so a save taken during the pause brings the creature back still standing.
                if (CombatV2 && enemy.BossWindupTicks == 0 && enemy.AttackCooldownTicks > 0) continue;
                if (enemy.Role != MonsterRole.None && enemy.BossWindupTicks > 0)
                {
                    // A running announcement always resolves, even if the player breaks line of sight, so a stale
                    // windup can never resume later. The monster stands still; leaving the radius avoids the hit.
                    enemy.BossWindupTicks--;
                    // Combat v2: the role's blow is spent on this tick, hit or miss; its recovery pause runs on the cooldown.
                    if (enemy.BossWindupTicks == 0 && enemy.WindupAtCompanion)
                    { enemy.WindupAtCompanion = false; StrikeCompanionInReach(enemy, MonsterRoles.ImpactRadiusMm(enemy.Role)); }
                    else if (enemy.BossWindupTicks == 0 &&
                        CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm) &&
                        DistanceSquared(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm) <= FixedMath.Square(MonsterRoles.ImpactRadiusMm(enemy.Role)))
                        ReceiveCreatureHit(enemy, MonsterRoles.AttackDamage(enemy.Role), committed: true);
                    continue;
                }
                long distance2 = DistanceSquared(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm);
                // The ember warden of chapter 2, and the one holding the bonus floor of the crypt (#188).
                bool emberWarden = (ChapterId == 2 || InBonusFloor) && enemy.Kind == 3;
                if (emberWarden && enemy.BossWindupTicks > 0)
                {
                    // A committed pulse resolves after eight ticks even if its target has left aggro range.
                    enemy.BossWindupTicks--;
                    if (enemy.BossWindupTicks == 0) enemy.PulseWindup = false;
                    if (enemy.BossWindupTicks == 0 && distance2 <= FixedMath.Square(EmberPulseRadiusMm) &&
                        CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm))
                        ReceiveCreatureHit(enemy, 190, committed: true);
                    continue;
                }
                if (StepMonsterAgainstCompanion(enemy)) continue;
                if (distance2 > FixedMath.Square(14000)) continue;
                bool roleTactics = CombatV2 && enemy.Role != MonsterRole.None;
                if (!CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm))
                {
                    // Combat v2 role tactics (#221): in the crypt a role creature follows a close player round walls.
                    if (roleTactics) PursueOutOfSight(enemy);
                    continue;
                }
                if (!ForgeCreatureMayAttack(enemy)) continue;
                // Combat v2 group rule (#127): a creature without a place waits on the ring instead of stepping in.
                bool lurking = _lurkers.Contains(enemy);
                if (roleTactics && !lurking && StepRoleTactic(enemy, distance2)) continue;
                // Under the group rule the pulse needs a place like every warning; when it is due it gets the next free one.
                if (emberWarden && enemy.BossPulseCooldownTicks == 0 && distance2 <= FixedMath.Square(EmberPulseStartRangeMm) && !lurking &&
                    (!CombatV2 || AttackPlaceFree()))
                {
                    enemy.BossWindupTicks = EmberPulseWarningTicks;
                    enemy.BossPulseCooldownTicks = EmberPulseCooldownTicks;
                    // The bonus floor (#188) saves a running pulse warning under either combat version, so it is marked
                    // there in both; in chapter 2 the mark stays a combat v2 matter and the v1 world is unchanged.
                    enemy.PulseWindup = CombatV2 || InBonusFloor;
                    continue;
                }
                if (lurking) { Lurk(enemy, distance2); continue; }
                if (distance2 > FixedMath.Square(MonsterRoles.AttackRangeMm(enemy.Role)))
                {
                    long distance = Math.Max(1, FixedMath.IntegerSqrt(distance2));
                    long speed = CombatV2 ? CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role, enemy.Family, enemy.Kind) :
                        enemy.Role != MonsterRole.None ? MonsterRoles.SpeedMmPerTick(enemy.Role, enemy.Family) : (enemy.Kind >= 2 ? 190 : MonsterSpeedMmPerTick);
                    long nx = enemy.Xmm + (PlayerXmm - enemy.Xmm) * speed / distance;
                    long nz = enemy.Zmm + (PlayerZmm - enemy.Zmm) * speed / distance;
                    if (CanStandForEnemy(enemy,nx, nz)) { enemy.Xmm = nx; enemy.Zmm = nz; }
                    else if (CanStandForEnemy(enemy,nx, enemy.Zmm)) enemy.Xmm = nx;
                    else if (CanStandForEnemy(enemy,enemy.Xmm, nz)) enemy.Zmm = nz;
                }
                else if (!CombatV2 && enemy.Role != MonsterRole.None && MonsterRoles.TelegraphTicks(enemy.Role) > 0)
                {
                    if (enemy.AttackCooldownTicks == 0)
                    {
                        enemy.BossWindupTicks = MonsterRoles.TelegraphTicks(enemy.Role);
                        enemy.AttackCooldownTicks = MonsterRoles.AttackCooldownTicks(enemy.Role);
                        continue;
                    }
                }
                else if (enemy.AttackCooldownTicks == 0 && CombatV2)
                {
                    // Group rule (#127): whatever brought the creature here, a third warning never begins. This covers a
                    // creature that took no turn because it was after the companion or waiting, and turns to the player
                    // within the tick.
                    if (!AttackPlaceFree()) continue;
                    // Combat v2 (issue #127 phase 4 start values): no unannounced blow; the swing winds up first and the
                    // whole attack keeps the old rhythm (windup + impact + recovery).
                    int windup = CombatV2Rules.EnemyWindupTicks(enemy.Role, enemy.Kind);
                    enemy.BossWindupTicks = windup;
                    enemy.AttackCooldownTicks = windup + 1 + CombatV2Rules.EnemyRecoveryTicks(enemy.Role, enemy.Kind);
                }
                else if (enemy.AttackCooldownTicks == 0)
                {
                    int damage = enemy.Role != MonsterRole.None ? MonsterRoles.AttackDamage(enemy.Role) : (enemy.Kind >= 2 ? 105 : (enemy.Kind == 1 ? 60 : 40));
                    enemy.AttackCooldownTicks = enemy.Role != MonsterRole.None ? MonsterRoles.AttackCooldownTicks(enemy.Role) : (enemy.Kind >= 2 ? 12 : 17);
                    enemy.LastImmediateStrikeTarget = (PlayerXmm, PlayerZmm);
                    ReceiveCreatureHit(enemy, damage);
                    if (GameOver) break;
                }
            }
            if (CombatV2) AdvanceCombatAfterTick(committedAttackRan);
            SaveDungeonPlayer(); SaveWoodlandPlayer();
        }

        /// <summary>
        /// True while the ember warden's running warning is his pulse, the attack that covers
        /// <see cref="EmberPulseRadiusMm"/>. Under combat v2 he also swings between two pulses; that warning is an
        /// ordinary swing with a swing's reach. For the presentation, so that the ring it draws matches the attack.
        /// </summary>
        public bool PulseAnnounced(MonsterState enemy)
        {
            return (ChapterId == 2 || InBonusFloor) && enemy.Kind == 3 && !enemy.IsDead && enemy.BossWindupTicks > 0 &&
                (!CombatV2 || enemy.PulseWindup);
        }
        /// <summary>
        /// Where a creature's running warning is aimed: at the companion when the blow was committed to him, else at
        /// the player. False while nothing is announced. For the presentation, so that the body faces whom it will hit.
        /// </summary>
        public bool AnnouncedBlowTarget(MonsterState enemy, out long xMm, out long zMm)
        {
            xMm = PlayerXmm; zMm = PlayerZmm;
            if (enemy.BossWindupTicks <= 0) return false;
            if (enemy.WindupAtCompanion) { xMm = Progression.Companion.Xmm; zMm = Progression.Companion.Zmm; }
            return true;
        }

        private bool AttackableMonster(MonsterState enemy) => !enemy.IsDead && !SleepingWarlord(enemy) &&
            (enemy.Kind != 4 || Progression.Road.Started);

        private MonsterState NearestMonster(long maxDistanceMm)
        {
            long bestDistance2 = FixedMath.Square(maxDistanceMm);
            MonsterState target = null;
            foreach (MonsterState enemy in Monsters)
            {
                if (!AttackableMonster(enemy)) continue;
                long d2 = DistanceSquared(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm);
                if (d2 <= bestDistance2 && CombatSight(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm)) { bestDistance2 = d2; target = enemy; }
            }
            return target;
        }

        /// <summary>Resolve existing combat rewards; only a transition to dead generates a catalog item.</summary>
        private void DealDamage(MonsterState enemy, int powerBp, int slot, SkillResult result)
        {
            // Weapon strikes (Klinge, Wucht) can miss with a bow until its skill makes it accurate.
            int accuracy = slot <= 1 ? Progression.WeaponAccuracyBp : 10000;
            if (accuracy < 10000 && _rng.NextBasisPoints() >= accuracy) { result.Misses++; return; }
            // The blind Rattler is exposed while recovering from its telegraphed slam.
            // Resolve at impact. Armour, crit and the normal attack budget still apply.
            if (CombatV2 && enemy.Kind == 5 && enemy.BossWindupTicks == 0 && enemy.AttackCooldownTicks > 0)
                powerBp = checked(powerBp * 3);
            bool crit;
            var stats = new CombatStats(Progression, slot, _primaryBaseTicks, enemy.Staggered);
            long damage = enemy.Role != MonsterRole.None
                ? CombatRules.DamageWithArmor(stats, powerBp, RiftArmorBp(enemy), _rng, out crit, enemy.MaxHealth)
                : CombatRules.Damage(stats, powerBp, enemy.Kind, _rng, out crit, enemy.MaxHealth);
            int appliedDamage = (int)Math.Min(enemy.Health, damage);
            enemy.Health = (int)Math.Max(0, enemy.Health - damage);
            RememberCreatureAssault(enemy,"player");
            PlayerHealth = Math.Min(MaxPlayerHealth,PlayerHealth+(int)((long)appliedDamage*Progression.GearBonus(WeaponAffix.Siphon)/10000));
            Progression.RecordPractice(slot, PracticeRules.ExperienceFromEffectiveAmount(appliedDamage));
            int weaponLevels = Progression.RecordWeaponPractice(appliedDamage);
            if (weaponLevels > 0) { result.WeaponLevelUps += weaponLevels; result.TrainedFamily = Progression.TrainingFamily; }
            result.TotalDamage = CombatRules.AddReportedDamage(result.TotalDamage, damage);
            result.Hits++;
            result.HitMonsterIds.Add(enemy.Id);
            if (crit) result.CriticalMonsterIds.Add(enemy.Id);
            if (enemy.Kind == 4)
            {
                var h = Progression.Road; h.Started = true; h.AggroTicks = 80;
                h.PlayerDamage = Math.Min(HunterEncounter.BearMaximumHealth, h.PlayerDamage + appliedDamage);
                // A real hit interrupts a swipe aimed at the hunter and turns the bear toward its attacker.
                if (!h.StrikePlayer) enemy.BossWindupTicks = 0;
                bool firstKill = enemy.IsDead && !enemy.LootGranted;
                FinishBear(); if (firstKill) result.Kills++; SaveRoadPlayer(); return;
            }
            if (enemy.Kind == 5) { FinishRattler(result); return; }
            WearStance(enemy, slot);
            InterruptRiftCast(enemy);
            ResolveMonsterDefeat(enemy,result);
        }

        /// <summary>
        /// Combat v2 (owner 2026-12-16, path A): a landed hit wears the creature's stance. Worn through, the creature
        /// staggers: its announced blow is lost and it stands one full recovery. Worn to twice its stance while it
        /// staggers, it goes down and lies one full recovery more. Both pauses stay within the saved cooldown and below
        /// a windup, so a save reads them back as pauses. The ember warden's pulse is no blow a strike can break.
        /// </summary>
        private void WearStance(MonsterState enemy, int slot)
        {
            if (!CombatV2 || enemy.IsDead || enemy.KnockedDown) return;
            if (enemy.PulseWindup && enemy.BossWindupTicks > 0) return;
            enemy.StanceDamage += CombatV2Rules.StanceDamage(slot, Progression.Equipment.Weapon?.Definition);
            enemy.StanceQuietTicks = 0;
            int stance = CombatV2Rules.Stance(enemy.Role, enemy.Kind);
            bool down = enemy.Staggered && enemy.StanceDamage >= 2 * stance;
            if (!down && (enemy.Staggered || enemy.StanceDamage < stance)) return;
            enemy.BossWindupTicks = 0; enemy.WindupAtCompanion = false;
            enemy.AttackCooldownTicks = CombatV2Rules.EnemyRecoveryTicks(enemy.Role, enemy.Kind) + 1;
            enemy.Staggered = !down; enemy.KnockedDown = down;
            if (down) enemy.StanceDamage = 0;
        }

        /// <summary>Combat v2: a stance comes back after a quiet spell; a creature whose pause ran out is on its feet again.</summary>
        private static void SettleStance(MonsterState enemy)
        {
            if (enemy.StanceDamage > 0 && ++enemy.StanceQuietTicks >= CombatV2Rules.StanceRecoveryTicks) enemy.StanceDamage = 0;
            if (enemy.AttackCooldownTicks == 0 && (enemy.Staggered || enemy.KnockedDown))
            { enemy.Staggered = enemy.KnockedDown = false; enemy.StanceDamage = 0; }
        }

        private void ResolveMonsterDefeat(MonsterState enemy,SkillResult result,bool playerCredit=true)
        {
            if (enemy.IsDead && !enemy.LootGranted)
            {
                enemy.LootGranted = true;
                CreditRiftOre(enemy);
                if(playerCredit)
                {
                    result.Kills++;Kills++;Progression.RecordKill();
                    Progression.EarnExperience(new System.Numerics.BigInteger(enemy.Kind >= 2 ? 1200 : (enemy.Kind == 1 ? 410 : 160)));
                }
                else Progression.RecordCompanionKill();
                // Generated places roll with their own seed. They used revision 1 whatever catalog the world was given;
                // a revision-2 world now rolls everything with its catalog, and the crypt floors count as depth.
                bool place = InPilotRedCryptTechnical || InJourney || InDungeon || InForest, second = LootRevisionTwo;
                LootCatalog catalog = second ? _lootCatalog : place ? LootCatalog.Version1 : _lootCatalog;
                ulong lootSeed = InJourney ? JourneySeed : InForest ? Progression.Woodland.Seed : InDungeon ? Progression.Dungeon.Seed : _runSeed;
                Progression.AwardJewelry(lootSeed);
                System.Numerics.BigInteger lootDepth = InJourney ? (InJourneyCave ? Progression.Journey.Depth : 1) :
                    InDungeon && second ? Progression.Dungeon.Depth : CryptDepth;
                // The woodland lets a returning character find the same unique piece after leaving the entry crypt.
                bool knightSource = !InJourney && enemy.Kind == 1 && enemy.Family == MonsterFamily.Legacy &&
                    (InForest || (Progression.EntryAct == 1 && enemy.Id == 2));
                bool pauldron = knightSource && Progression.Equipment.Active &&
                    !Progression.Equipment.FieldPauldronOwned && !GroundLoot.Exists(l => l.HasFieldPauldron);
                // The knight who carries the field pauldron always drops under revision 2: the piece rides on his drop.
                int flags = second && pauldron ? LootCatalog.GuaranteedFlag : 0;
                if (LootRevision >= 4 && InDungeon && Progression.Dungeon.Depth == LootCatalog.FinalCryptDepth)
                    flags |= LootCatalog.FinalCryptFlag;
                bool proceduralCrypt = LootRevision == 5 && InDungeon && flags == 0 &&
                    Progression.Dungeon.LayoutRevision >= CryptDungeonLayout.RoomNetworkRevision &&
                    Progression.Dungeon.Depth <= 2;
                LootItem item = proceduralCrypt
                    ? catalog.GenerateCrypt(lootSeed, lootDepth, CurrentTick, enemy.Id, enemy.Kind, Progression.LootOrdinal)
                    : catalog?.GenerateFlagged(lootSeed, lootDepth, CurrentTick, enemy.Id, enemy.Kind, Progression.LootOrdinal, flags);
                if (CombatV2 && !LootCatalog.KeepCombatDrop(item)) item = null;
                if (!second || item != null)
                {
                    var drop = new LootState { Id = place ? enemy.Id : _nextLootId++, Xmm = enemy.Xmm, Zmm = enemy.Zmm,
                        WeaponBonus = enemy.Kind >= 2 ? 34 : (enemy.Kind == 1 ? 17 : 8), Item = item };
                    drop.HasFieldPauldron = pauldron && drop.Item != null;
                    GroundLoot.Add(drop);
                }
                if (second) DropSupply(lootSeed, lootDepth, enemy.Id, enemy.Kind, flags, enemy.Xmm, enemy.Zmm);
            }
        }

        /// <summary>Execute a shipped skill contract using the existing cooldown, resource and target owners.</summary>
        public SkillResult ActivateSkill(int slot) => ActivateSkill(slot, null);

        /// <summary>Optional explicit target for the bounded combat-v2 duel slice. No input means the historical free attack.</summary>
        public SkillResult ActivateSkill(int slot, int? requestedTargetId)
        {
            var result = new SkillResult();
            if (Progression.PilgrimWalk.HasValue) { result.Message = "Noch mitten in einer Bewegung"; return result; }
            if (GameOver) { result.Message = "Defeated - restart (R)"; return result; }
            if (slot < 0 || slot >= SkillCatalog.Count) { result.Message = "Unknown ability"; return result; }
            // Combat v2 starts a windup here; the hit lands on the action's impact tick inside Step.
            if (requestedTargetId.HasValue && (!CombatV2 || (slot != 0 && slot != 1) || !InCommittedTargetScope))
            { result.Message = "No enemy within reach"; return result; }
            if (CombatV2) return StartSkillAction(slot, requestedTargetId);
            var skill = SkillCatalog.Get(slot);
            if (Cooldowns[slot] > 0) { result.Message = "Ability cooling down"; return result; }
            if (Resource < skill.FocusCost) { result.Message = "Insufficient focus"; return result; }
            if (skill.Target == SkillTarget.Self)
            {
                int previousHealth = PlayerHealth;
                PlayerHealth = Math.Min(MaxPlayerHealth, PlayerHealth + skill.BaseHealing + Progression.ResolveHealBonus + Progression.PracticeHealingBonus);
                int restored = PlayerHealth - previousHealth;
                if (restored > 0) Progression.RecordPractice(slot, PracticeRules.ExperienceFromEffectiveAmount(restored));
                Cooldowns[slot] = AttackCooldown(slot);
                result.Activated = true;
                result.Message = skill.DisplayName + ": restored " + restored + " HP";
                SaveRoadPlayer(); SaveInvestigationPlayer(); SaveWoodlandPlayer();
                return result;
            }
            long range = AttackRange(slot);
            MonsterState nearest = NearestMonster(range);
            if (nearest == null && AschbeterInReach(range))
            {
                // The Aschbeter is no creature of the crypt: his own rules decide the swing on his next tick.
                Resource = Math.Min(100, Resource - skill.FocusCost + skill.FocusGain);
                Cooldowns[slot] = AttackCooldown(slot);
                SwingAtAschbeter(range);
                result.Activated = true; result.HasTarget = true; result.TargetXmm = Aschbeter.Xmm; result.TargetZmm = Aschbeter.Zmm;
                result.Message = skill.DisplayName + ": gegen den Aschbeter";
                return result;
            }
            if (nearest == null && TotenhainInReach(range) is TotenhainWatchMember undead)
            {
                Resource = Math.Min(100, Resource - skill.FocusCost + skill.FocusGain);
                Cooldowns[slot] = AttackCooldown(slot);
                HitTotenhainSkill(skill, slot, undead, range, result);
                result.Activated = true;
                result.Message = skill.DisplayName + ": gegen " + undead.Name;
                return result;
            }
            if (nearest == null) { result.Message = "No enemy within reach"; return result; }
            Resource = Math.Min(100, Resource - skill.FocusCost + skill.FocusGain);
            Cooldowns[slot] = AttackCooldown(slot);
            result.Activated = true;
            ApplySkillHits(skill, slot, nearest, range, result);
            return result;
        }

        /// <summary>Deal one skill's damage to its nearest target, or to everything in range for an area skill.</summary>
        private void ApplySkillHits(SkillDefinition skill, int slot, MonsterState nearest, long range, SkillResult result)
        {
            result.HasTarget = true; result.TargetXmm = nearest.Xmm; result.TargetZmm = nearest.Zmm;
            if (skill.Target == SkillTarget.Area)
            {
                foreach (MonsterState enemy in Monsters)
                    if (!enemy.IsDead && !SleepingWarlord(enemy) && DistanceSquared(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm) <= FixedMath.Square(range) &&
                        CombatSight(PlayerXmm, PlayerZmm, enemy.Xmm, enemy.Zmm))
                        DealDamage(enemy, skill.PowerBp, slot, result);
            }
            else DealDamage(nearest, skill.PowerBp, slot, result);
            HearRattlerNoise(); SaveInvestigationPlayer(); SaveWoodlandPlayer();
            result.Message = skill.DisplayName +
                ": " + result.TotalDamage + " damage / " + result.Kills + " kills";
            if (result.Misses > 0 && result.Hits == 0) result.Message = skill.DisplayName + ": verfehlt";
            if (result.WeaponLevelUps > 0 && result.TrainedFamily.HasValue)
                result.Message += " · " + WeaponMasteryRules.SkillName(result.TrainedFamily.Value) + " Stufe " +
                    Progression.WeaponMastery.Level(result.TrainedFamily.Value);
        }

        /// <summary>Collect reachable drops through the canonical progression owner, preserving legacy rewards.</summary>
        public bool TryCollectLoot() => CollectLoot(null, null, true);

        private bool CollectLoot(LootState selectedLoot, SupplyDrop selectedSupply, bool firstReachable)
        {
            LastSupply = null; LastLoot = null; LastGearFind = RegionalRelic.None;
            if (GameOver) return false;
            for (int i = 0; i < GroundLoot.Count; i++)
            {
                LootState item = GroundLoot[i];
                if ((!firstReachable && !ReferenceEquals(item, selectedLoot)) || !Near(item.Xmm, item.Zmm, PickupRadiusMm)) continue;
                if (item.Item != null)
                {
                    if (!Progression.CollectItem(item.Item)) return false;
                    LastLoot = item.Item;
                    // One find per loot: the drop that carries the field pauldron carries nothing else.
                    if (item.HasFieldPauldron) Progression.Equipment.CollectFieldPauldron(item.Item);
                    else
                    {
                        FindAschenwachtGear(item.Item);
                        if (LastGearFind == RegionalRelic.None) FindNachtvesper(item.Item);
                        if (LastGearFind == RegionalRelic.None) FindHunterAndCantorSets(item.Item);
                        if (LastGearFind == RegionalRelic.None) FindThreeOrderPiece(item.Item);
                    }
                }
                else Progression.AddWeaponUpgrade(item.WeaponBonus);
                GroundLoot.RemoveAt(i);
                SaveWoodlandPlayer();
                return true;
            }
            if (firstReachable) return TryCollectSupply();
            int supplyIndex = SupplyIndex(selectedSupply);
            return supplyIndex >= 0 && Near(selectedSupply.Xmm, selectedSupply.Zmm, PickupRadiusMm) && CollectSupply(supplyIndex);
        }

        // Stable FNV-1a over the saved simulation state. The unsaved combat v2 stance (StanceDamage, StanceQuietTicks and the
        // Staggered/KnockedDown projections) is left out by design: a loaded world starts with whole stances, and hashes must
        // stay equal across a save and restore. Equal hashes therefore do not prove equal stance progress.
        /// <summary>Hash canonical simulation state; catalog mode additionally binds its revision, seed and ground receipts.</summary>
        public ulong ComputeWorldHash()
        {
            ulong h = 14695981039346656037UL;
            if (Progression.BorderlandUsed) { Mix(ref h, BorderlandMaps.RoadHash); Mix(ref h, BorderlandMaps.MillHash); }
            if (InFjord) Mix(ref h, BorderlandMaps.FjordHash);
            Mix(ref h, CurrentTick); Mix(ref h, _rng.S0); Mix(ref h, _rng.S1);
            byte[] depthBytes = CryptDepth.ToByteArray();
            Mix(ref h, (ulong)depthBytes.Length);
            foreach (byte depthByte in depthBytes) Mix(ref h, depthByte);
            Mix(ref h, (ulong)PlayerXmm); Mix(ref h, (ulong)PlayerZmm);
            Mix(ref h, (ulong)PrevPlayerXmm); Mix(ref h, (ulong)PrevPlayerZmm);
            Mix(ref h, (ulong)_directionXbp); Mix(ref h, (ulong)_directionZbp);
            Mix(ref h, (ulong)PlayerHealth); Mix(ref h, (ulong)Resource);
            Mix(ref h, Progression.StableHash); Mix(ref h, (ulong)Kills);
            // Revision 2: every AC22 section joins in ordinal name order. Worlds without a section keep the
            // historical golden hash, so legacy replay contracts stay intact.
            ulong sectionHash = Progression.WorldHashSections();
            if (Progression.HasSections)
            {
                Mix(ref h, 0x574F524C444832UL); // "WORLDH2"
                Mix(ref h, sectionHash);
            }
            if (Progression.CourtVisitHash is ulong courtVisit) Mix(ref h, courtVisit);
            if (Progression.SerachQuestHash is ulong serachQuest) Mix(ref h, serachQuest);
            // The person and flame sections join only when they exist, so old saves keep their exact hash (#183).
            if (Progression.SerachPersonHash is ulong serachPerson) Mix(ref h, serachPerson);
            if (Progression.SerachFlameHash is ulong serachFlame) Mix(ref h, serachFlame);
            if (Progression.ChildChapelHash is ulong childChapel) Mix(ref h, childChapel);
            if (Progression.SerachWarmthHash is ulong serachWarmth) Mix(ref h, serachWarmth);
            if (Progression.FlaskHash is ulong flask) Mix(ref h, flask); // the healing flask's level, only from level 1 (#277)
            if (Progression.CheckpointLanternHash is ulong lantern) Mix(ref h, lantern); // lit lanterns only (#277 step 2)
            Mix(ref h, (ulong)_nextLootId);
            Mix(ref h, (ulong)Npcs.Count);
            foreach (NpcAgent npc in Npcs)
            {
                Mix(ref h, (ulong)npc.Id); Mix(ref h, (ulong)npc.Xmm); Mix(ref h, (ulong)npc.Zmm);
                Mix(ref h, (ulong)npc.PreviousXmm); Mix(ref h, (ulong)npc.PreviousZmm);
                Mix(ref h, (ulong)npc.Behavior); Mix(ref h, (ulong)npc.PatrolIndex);
                Mix(ref h, (ulong)npc.AttackCooldownTicks); Mix(ref h, (ulong)npc.InteractionCooldownTicks);
            }
            foreach (int cooldown in Cooldowns) Mix(ref h, (ulong)cooldown);
            Mix(ref h, (ulong)Monsters.Count);
            foreach (MonsterState enemy in Monsters)
            {
                Mix(ref h, (ulong)enemy.Id); Mix(ref h, (ulong)enemy.Kind);
                if (enemy.Rift != RiftFoe.None) MixRift(ref h, enemy);
                // Role and family decide behaviour for new monsters; only hash them when set, so legacy monsters
                // keep the exact golden hash.
                if (enemy.Role != MonsterRole.None || enemy.Family != MonsterFamily.Legacy)
                {
                    Mix(ref h, 0x524F4C45UL); Mix(ref h, (ulong)enemy.Role); Mix(ref h, (ulong)enemy.Family);
                }
                Mix(ref h, (ulong)enemy.Xmm); Mix(ref h, (ulong)enemy.Zmm);
                Mix(ref h, (ulong)enemy.PreviousXmm); Mix(ref h, (ulong)enemy.PreviousZmm);
                Mix(ref h, (ulong)enemy.Health); Mix(ref h, (ulong)enemy.MaxHealth);
                Mix(ref h, (ulong)enemy.AttackCooldownTicks); Mix(ref h, enemy.LootGranted ? 1UL : 0UL);
                Mix(ref h, (ulong)enemy.BossWindupTicks); Mix(ref h, (ulong)enemy.BossPulseCooldownTicks);
                // v2 only: legacy worlds keep their golden hashes
                if (CombatV2) Mix(ref h, (enemy.PulseWindup ? 1UL : 0UL) | (enemy.WindupAtCompanion ? 2UL : 0UL));
            }
            Mix(ref h, (ulong)GroundLoot.Count);
            foreach (LootState loot in GroundLoot)
            {
                Mix(ref h, (ulong)loot.Id); Mix(ref h, (ulong)loot.Xmm);
                Mix(ref h, (ulong)loot.Zmm); Mix(ref h, (ulong)loot.WeaponBonus);
                if (loot.HasFieldPauldron) Mix(ref h, 0x46454C4453434831UL); // "FELDSCH1"
            }
            if (_lootCatalog != null)
            {
                Mix(ref h, 1); Mix(ref h, _lootCatalog.StableHash); Mix(ref h, _runSeed);
                foreach (LootState loot in GroundLoot) Mix(ref h, loot.Item == null ? 0 : loot.Item.StableHash);
            }
            MixEconomy(ref h);
            MixHouses(ref h);
            MixCombatV2(ref h); // armor and combat v2 only when present: legacy worlds keep their golden hashes
            MixHealing(ref h); // Orsel's course only when present
            MixSupplies(ref h); // supply bags only while some lie on the ground
            MixAschbeter(ref h); // the Aschbeter only while he stands in Aschenwacht
            MixTotenhainWatch(ref h); // the Totenhain's undead only in the court
            MixJewelry(ref h); // optional generation capability and owned/equipped jewelry
            return h;
        }

        private static void Mix(ref ulong h, ulong n)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (byte)(n >> (i * 8));
                    h *= 1099511628211UL;
                }
            }
        }
    }
}
