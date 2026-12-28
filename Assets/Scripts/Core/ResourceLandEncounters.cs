using System;
using System.Globalization;

namespace AreArpg.Core
{
    public sealed class WildwoodEncounter
    {
        public readonly string Name, Art;
        public readonly int HomeX, HomeZ, Kind, MaxHealth, Damage, Coins, Rations, Experience, AlertMm;
        public readonly bool Mansion;

        internal WildwoodEncounter(string name, string art, int x, int z, int kind, int hp, int damage,
            int coins, int rations, int xp, bool mansion = false)
        {
            Name = name; Art = art; HomeX = x; HomeZ = z; Kind = kind; MaxHealth = hp; Damage = damage;
            Coins = coins; Rations = rations; Experience = xp; Mansion = mansion; AlertMm = mansion ? 3600 : 6500;
        }
    }

    [Flags]
    public enum WildwoodCombatEvent
    {
        None = 0, Spotted = 1, Swing = 2, Dodge = 4, HurtGuard = 8, HurtHero = 16, Reward = 32, Routed = 64, Retreated = 128
    }

    public sealed partial class ResourceLandExpedition
    {
        // Guard posts sit on walkable branches of the pinned height field. The short leash keeps patrols out of settlements and dialogue.
        // Owner 2026-12-05 (balance C "Reine Wucht"): the four stronger guards strike hard; striking alone loses.
        // Art keys are presentation only. Owner decision 2026-12-09: the owner's own Meshy figures give the Grabenplünderer, the
        // Moorhenker and the Hüter faces of their own; without the private prefabs the presentation falls back to Enemy<Kind>.
        internal static readonly WildwoodEncounter[] Watch = {
            new WildwoodEncounter("Aschstreuner", "EntryEnemy0", 26423, 316620, 0, 320, 95, 4, 1, 110),
            new WildwoodEncounter("Grabenplünderer", "MeshyAshenSentinel", 37583, 431320, 1, 390, 118, 6, 1, 155),
            new WildwoodEncounter("Wurzelwächter", "EntryEnemy2", 115083, 478440, 2, 440, 650, 8, 1, 210),
            new WildwoodEncounter("Köhlerwache", "EntryEnemy1", 235983, 521840, 1, 530, 675, 8, 2, 230),
            new WildwoodEncounter("Moorhenker", "MeshyAbyssalWarden", 328363, 552840, 2, 615, 700, 10, 2, 290),
            new WildwoodEncounter("Hüter der Seitenkammer", "MeshyRustboundSentinel", 504123, 564199, 1, 630, 725, 12, 1, 330, true)
        };
        // Save slots 0–5 are the historical watch, 6 is always the mansion boss, and 7 is the optional ford.
        internal const int NightScribeIndex = 6;
        internal const int SkullBearerIndex = 7;
        internal const int EncounterSlots = 8;
        public static readonly WildwoodEncounter NightScribe =
            new WildwoodEncounter("Nachtschreiber", "MeshyGeist", 442334, 596638, 2, 980, 710, 0, 0, 390, true);
        public static readonly WildwoodEncounter SkullBearer =
            new WildwoodEncounter("Schädelträger", "SkullBearer", 205603, 509440, 2, 750, 540, 16, 0, 290);
        internal static WildwoodEncounter EncounterDefinition(int i) =>
            i == NightScribeIndex ? NightScribe : i == SkullBearerIndex ? SkullBearer : Watch[i];
        private bool NightScribePresent => MansionGuestCount > 0 && _village.Progression.HouseCurse.Bone == 0;
        // A streamed-out projection can be rebound without paying, healing, resetting its watch or taking the village exit.
        public bool SuspendForSceneReload(ArenaSimulation owner)
        {
            if (owner == null || !ReferenceEquals(_village, owner) || !ReferenceEquals(owner.ActiveResourceLand, this)) return false;
            Remember(); owner.ActiveResourceLand = null; _village = null; return true;
        }

        // The current expedition step owns these cues, including the killing hit after Release().
        public bool EncounterCritical { get; private set; }
        public int StrikeTicksToContact => Packs?.ActiveSite >= 0
            ? (Packs.Action == 1 ? Packs.Startup + 1 - Packs.Age : int.MaxValue)
            : (Fight?.Action == 1 ? HeroStrike(_village.Progression).Startup + 1 - Fight.ActionAge : int.MaxValue);

        public int EncounterCount => EncounterSlots+PackCount;
        public WildwoodEncounter EncounterAt(int i) => IsPackIndex(i)?PilotPackState.Roster[PackIndex(i)].Definition:EncounterDefinition(i);
        private WildwoodFightState Fight => _village?.Progression.WildwoodFight;
        public int ActiveEncounterIndex => PackActiveIndex>=0?PackActiveIndex:Fight?.Active??-1;
        public int ExpeditionHealth => Fight?.HeroHealth ?? _village?.PlayerHealth ?? 0;
        public int ExpeditionStamina => Packs?.ActiveSite>=0?Packs.Stamina:Fight?.Stamina??CombatV2Rules.StaminaMax;
        public int EncounterWindup => Packs?.ActiveSite>=0?Packs.Windup:Fight?.Windup??0;
        public int EncounterHealth(int i) => IsPackIndex(i)?Packs.HP[PackIndex(i)]:
            (i == NightScribeIndex && !NightScribePresent) ||
            (i == SkullBearerIndex && _village?.Progression.SkullBearerDefeated == true)
                ? 0 : Fight?.Health[i] ?? EncounterDefinition(i).MaxHealth;
        public int EncounterX(int i) => IsPackIndex(i)?Packs.X[PackIndex(i)]:(Fight?.Active==i?Fight.X:EncounterDefinition(i).HomeX);
        public int EncounterZ(int i) => IsPackIndex(i)?Packs.Z[PackIndex(i)]:(Fight?.Active==i?Fight.Z:EncounterDefinition(i).HomeZ);
        public long EncounterHeight(int i) => GroundAt(EncounterX(i), EncounterZ(i));

        private int NearestHistoricalEncounter()
        {
            int best = -1; long bestSquared = long.MaxValue;
            for (int i = 0; i < EncounterSlots; i++)
            {
                var w = EncounterDefinition(i);
                if (w.Mansion != InMansion || EncounterHealth(i) == 0) continue;
                long dx = Xmm - EncounterX(i), dz = Zmm - EncounterZ(i);
                long d = dx * dx + dz * dz;
                if (d < bestSquared) { best = i; bestSquared = d; }
            }
            return best;
        }

        public int NearestEncounter()
        {
            int historic=NearestHistoricalEncounter(),pack=NearestPack();
            if(historic<0)return pack;if(pack<0)return historic;
            long hx=Xmm-EncounterX(historic),hz=Zmm-EncounterZ(historic),px=Xmm-EncounterX(pack),pz=Zmm-EncounterZ(pack);
            return px*px+pz*pz<hx*hx+hz*hz?pack:historic;
        }

        private bool Sheltered(long x, long z) => Within(x, z, _spawnX, _spawnZ, 6000) ||
            Within(x, z, MansionApproachXmm, MansionApproachZmm, 6500) ||
            Within(x, z, LanternKeeperXmm, LanternKeeperZmm, 3300) || Within(x, z, CandleXmm, CandleZmm, 3200) ||
            Within(x, z, TravelerXmm, TravelerZmm, 3000) || Within(x, z, BowlXmm, BowlZmm, 3000);

        private bool GuardSight(long fromX, long fromZ, long toX, long toZ)
        {
            long dx = toX - fromX, dz = toZ - fromZ;
            int steps = (int)(Math.Max(Math.Abs(dx), Math.Abs(dz)) / 250) + 1;
            for (int i = 1; i <= steps; i++)
                if (!CanStand(fromX + dx * i / steps, fromZ + dz * i / steps)) return false;
            return true;
        }

        private void Approach(WildwoodFightState s)
        {
            long dx = Xmm - s.X, dz = Zmm - s.Z;
            long length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            if (length <= 1350) return;
            var w = EncounterDefinition(s.Active);
            int step = w.Mansion ? 240 : 320;
            long tx = s.X + dx * step / length, tz = s.Z + dz * step / length;
            // The rounded step stays on the leash the checkpoint reader enforces, so every written fight reads back.
            if (!CanStand(tx, tz) || Sheltered(tx, tz) || !Within(tx, tz, w.HomeX, w.HomeZ, w.AlertMm + (w.Mansion ? 600 : 1800))) return;
            if (Math.Abs(GroundAt(tx, tz) - GroundAt(s.X, s.Z)) * 100 > step * 40 + 200) return;
            s.X = (int)tx; s.Z = (int)tz;
        }

        // The normal stick still steers during action recovery. The roll owns its burst, so stick and roll never move twice.
        public bool MoveEncounterPlayer(long x, long z, long speedBp, bool requestDodge)
        {
            if(_village?.Progression.PilotCliffVisit.HasValue==true)return false;
            if(!MovePilotPackHero(x,z,ref speedBp,requestDodge))return false;
            var s = Fight;
            if (s != null && s.Active >= 0)
            {
                if (s.Action == 2 || (requestDodge && s.Action == 0 && s.Stamina >= CombatV2Rules.Dodge.Stamina))
                {
                    if (s.ActionAge < CombatV2Rules.Dodge.Startup + CombatV2Rules.Dodge.Active) return false;
                    speedBp = speedBp * CombatV2Rules.SlowSteeringBp / 10000;
                }
                else if (s.Action == 1)
                    speedBp = speedBp * CombatV2Rules.SlowSteeringBp / 10000;
            }
            return TryMove(x, z, speedBp);
        }

        private void AimRoll(WildwoodFightState s, long x, long z)
        {
            x = FixedMath.Clamp(x, -10000, 10000); z = FixedMath.Clamp(z, -10000, 10000);
            if (x * x + z * z < 40000) { x = Xmm - s.X; z = Zmm - s.Z; }
            if (x == 0 && z == 0) z = 10000;
            // Sub-millimetre separation can otherwise round the length of a small diagonal vector to one axis unit.
            x *= 1000; z *= 1000;
            long length = FixedMath.IntegerSqrt(x * x + z * z);
            s.RollX = (int)(x * 10000 / length); s.RollZ = (int)(z * 10000 / length);
        }

        /// <summary>
        /// The Wildwood roll moves only in its three evasive ticks, 1.05 m in all. Revision 8 slowed the village dodge
        /// (260 mm a tick over nine ticks) but was not meant to shorten this one, so it keeps its own speed (review of #433).
        /// </summary>
        internal const long WildwoodRollSpeedMmPerTick = 350;

        private void MoveRoll(WildwoodFightState s)
        {
            if (s.RollX == 0 && s.RollZ == 0) AimRoll(s, 0, 0); // a checkpoint written by the earlier stationary-roll revision
            long dx = s.RollX * WildwoodRollSpeedMmPerTick / 10000L;
            long dz = s.RollZ * WildwoodRollSpeedMmPerTick / 10000L;
            if (!TryStep(dx, dz) && dz != 0 && !TryStep(dx, 0) && dx != 0) TryStep(0, dz);
        }

        /// <summary>One expedition tick. Its player, terrain, targets and character rewards all belong to the bound route.</summary>
        public WildwoodCombatEvent StepEncounters(bool strike, bool dodge, long steerX = 0, long steerZ = 0)
        {
            if (_village == null) return WildwoodCombatEvent.None;
            if(StepPilotPacks(strike,dodge,steerX,steerZ,out var packEvents))return packEvents;
            var s = Fight;
            var events = WildwoodCombatEvent.None;
            if (s == null || s.Active < 0)
            {
                if (Sheltered(Xmm, Zmm)) return events;
                int next = NearestHistoricalEncounter();
                if (next < 0) return events;
                var w = EncounterDefinition(next);
                if (!Within(Xmm, Zmm, w.HomeX, w.HomeZ, w.AlertMm) || !GuardSight(w.HomeX, w.HomeZ, Xmm, Zmm)) return events;
                if (s == null)
                {
                    s = new WildwoodFightState(_village.PlayerHealth, _village.ResourceLandWorldSeed ^ _village.CurrentTick ^ 0x57494C44574F4F44UL);
                    _village.Progression.WildwoodFight = s;
                }
                s.Active = next; s.X = w.HomeX; s.Z = w.HomeZ;
                events |= WildwoodCombatEvent.Spotted;
            }
            var guard = EncounterDefinition(s.Active);
            // Breaking sight or reaching the edge cancels a committed blow. Wounds and earned supplies survive retreat.
            if (guard.Mansion != InMansion || Sheltered(Xmm, Zmm) ||
                !Within(Xmm, Zmm, guard.HomeX, guard.HomeZ, guard.AlertMm + (guard.Mansion ? 600 : 1800)) ||
                !GuardSight(s.X, s.Z, Xmm, Zmm))
            {
                s.Release(); return events | WildwoodCombatEvent.Retreated;
            }
            // The carried Haste eases the recovery exactly as in the village strike (combat v2 revision with haste).
            var timing = HeroStrike(_village.Progression);
            if (s.Action == 0)
            {
                if (dodge && s.Stamina >= CombatV2Rules.Dodge.Stamina)
                {
                    s.Begin(2, CombatV2Rules.Dodge.Stamina); AimRoll(s, steerX, steerZ); events |= WildwoodCombatEvent.Dodge;
                }
                else if (strike && s.Stamina >= timing.Stamina) { s.Begin(1, timing.Stamina); events |= WildwoodCombatEvent.Swing; }
            }
            // Revision 8, as in the village: the delay counts from the spend, but no stamina comes back on a tick on which a
            // strike runs (its last tick included), so a slow strike does not pay for itself (review of #433).
            if (s.RegenDelay > 0) s.RegenDelay--;
            else if (s.Action != 1) s.Stamina = Math.Min(CombatV2Rules.StaminaMax, s.Stamina + CombatV2Rules.StaminaRegenPerTick);
            bool evading = false;
            if (s.Action != 0)
            {
                s.ActionAge++;
                var t = s.Action == 1 ? timing : CombatV2Rules.Dodge;
                if (s.Action == 1 && s.ActionAge == t.Startup + 1 && Within(Xmm, Zmm, s.X, s.Z, _village.AttackRange(0)))
                {
                    events |= HitWatch(s, guard);
                    if (s.Health[s.Active] == 0) { s.Release(); return events; }
                }
                evading = s.Action == 2 && s.ActionAge > t.Startup && s.ActionAge <= t.Startup + t.Active;
                if (evading) MoveRoll(s);
                if (s.ActionAge >= t.Total) { s.Action = s.ActionAge = s.RollX = s.RollZ = 0; }
            }
            if (s.Windup > 0)
            {
                if (--s.Windup == 0)
                {
                    s.Cooldown = CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, guard.Kind);
                    if (!evading && Within(Xmm, Zmm, s.X, s.Z, CombatV2Rules.EnemyImpactReachMm) &&
                        Within(Xmm, Zmm, s.AimX, s.AimZ, 1400))
                    {
                        s.HeroHealth = Math.Max(0, s.HeroHealth - _village.DamageAfterProtection(guard.Damage));
                        events |= WildwoodCombatEvent.HurtHero;
                        if (s.HeroHealth == 0)
                        {
                            s.Release(); s.HeroHealth = Math.Max(1, _village.MaxPlayerHealth / 2);
                            Xmm = _spawnX; Zmm = _spawnZ; InMansion = false; Remember();
                            return events | WildwoodCombatEvent.Routed;
                        }
                    }
                    s.AimX = s.AimZ = 0;
                }
            }
            else
            {
                if (s.Cooldown > 0) s.Cooldown--;
                Approach(s);
                if (s.Cooldown == 0 && Within(Xmm, Zmm, s.X, s.Z, CombatV2Rules.EnemyImpactReachMm))
                {
                    s.Windup = CombatV2Rules.EnemyWindupTicks(MonsterRole.None, guard.Kind);
                    s.AimX = (int)Xmm; s.AimZ = (int)Zmm;
                }
            }
            return events;
        }

        /// <summary>The hero's primary strike in the Wildwood: the carried weapon with its Haste, as in the village.</summary>
        public static ActionTiming HeroStrike(CharacterProgression p) =>
            CombatV2Rules.Primary(p.Equipment.Weapon?.Definition, p.GearBonus(WeaponAffix.Haste));

        private WildwoodCombatEvent HitWatch(WildwoodFightState s, WildwoodEncounter guard)
        {
            var p = _village.Progression;
            if (p.WeaponAccuracyBp < 10000 && s.Rng.NextBasisPoints() >= p.WeaponAccuracyBp) return WildwoodCombatEvent.None;
            long damage = CombatRules.Damage(new CombatStats(p, 0), SkillCatalog.Get(0).PowerBp, guard.Kind, s.Rng, out bool critical, guard.MaxHealth);
            EncounterCritical = critical;
            int effective = (int)Math.Min(s.Health[s.Active], damage);
            s.Health[s.Active] -= effective;
            s.HeroHealth = Math.Min(_village.MaxPlayerHealth, s.HeroHealth + (int)((long)effective * p.GearBonus(WeaponAffix.Siphon) / 10000));
            p.RecordPractice(0, PracticeRules.ExperienceFromEffectiveAmount(effective));
            p.RecordWeaponPractice(effective);
            if (s.Health[s.Active] > 0) return WildwoodCombatEvent.HurtGuard;
            if (s.Active == NightScribeIndex) DropMansionBone();
            if (s.Active == SkullBearerIndex) p.MarkSkullBearerDefeated();
            p.RecordKill(); p.AwardJewelry(_village.ResourceLandWorldSeed); p.EarnExperience(guard.Experience); p.Social.TakeSupplies(guard.Coins, guard.Rations);
            return WildwoodCombatEvent.HurtGuard | WildwoodCombatEvent.Reward;
        }
    }

    internal sealed class WildwoodFightState
    {
        internal int Active = -1, HeroHealth, X, Z, Windup, Cooldown, AimX, AimZ, Action, ActionAge, RegenDelay, RollX, RollZ;
        internal int Stamina = CombatV2Rules.StaminaMax;
        /// <summary>Read from a fight saved in the old house (before #280); <see cref="SettleAtPost"/> runs once the save passed
        /// its byte-identity checks as written.</summary>
        internal bool FromOldHouse { get; private set; }

        /// <summary>The Hüter is back at his post in the new house: no fight is active, every guard keeps its health.</summary>
        internal void SettleAtPost()
        {
            if (!FromOldHouse) return;
            Active = -1; X = Z = Windup = Cooldown = AimX = AimZ = Action = ActionAge = RegenDelay = RollX = RollZ = 0;
            Stamina = CombatV2Rules.StaminaMax; FromOldHouse = false;
        }

        /// <summary>Read from a fight saved under the hero windups of revisions 1 to 7 (section v1); it is written back there
        /// until <see cref="MoveToCurrentTiming"/> runs once the save passed its byte-identity checks as written.</summary>
        internal bool Revision7Timing { get; private set; }

        /// <summary>
        /// Revision 8 strikes later. A strike that had already landed under the old windup moves past the new impact tick
        /// by as many ticks as the windup grew, so it never lands twice (review 2026-12-16); a strike still winding up keeps
        /// its age and lands on the new impact tick. The roll and the guard keep their state. The next save writes v2.
        /// </summary>
        internal void MoveToCurrentTiming(CharacterProgression p)
        {
            // The watch token has no health version. Preserve all wounds below the live cap, and
            // cap only the excess so a healthier old save cannot resume with less health.
            HeroHealth = Math.Min(HeroHealth, CombatRules.MaximumHealth(p));
            if (!Revision7Timing) return;
            Revision7Timing = false;
            if (Action != 1) return;
            var before = CombatV2Rules.Revision7Primary(p.Equipment.Weapon?.Definition, p.GearBonus(WeaponAffix.Haste));
            var now = ResourceLandExpedition.HeroStrike(p);
            // The cap is never reached: every revision-8 recovery is at least its revision-7 one; it keeps the save readable.
            if (ActionAge > before.Startup) ActionAge = Math.Min(ActionAge + now.Startup - before.Startup, now.Total - 1);
        }
        internal readonly int[] Health = new int[ResourceLandExpedition.EncounterSlots];
        internal readonly DeterministicRng Rng;
        internal WildwoodFightState(int heroHealth, ulong seed)
        {
            HeroHealth = heroHealth; Rng = new DeterministicRng(seed);
            for (int i = 0; i < Health.Length; i++) Health[i] = ResourceLandExpedition.EncounterDefinition(i).MaxHealth;
        }
        internal void Begin(int action, int cost)
        {
            Action = action; ActionAge = 0; Stamina -= cost; RegenDelay = CombatV2Rules.StaminaRegenDelayTicks + 1;
        }
        internal void Release()
        {
            Active = -1; X = Z = Windup = Cooldown = AimX = AimZ = Action = ActionAge = RegenDelay = RollX = RollZ = 0;
            Stamina = CombatV2Rules.StaminaMax;
        }
        private int[] SavedHealth()
        {
            // Legacy checkpoints keep byte identity. Only a seen/changed fight needs its extra slot.
            const int skull = ResourceLandExpedition.SkullBearerIndex;
            if (Active == skull || Health[skull] != ResourceLandExpedition.SkullBearer.MaxHealth) return Health;
            const int boss = ResourceLandExpedition.NightScribeIndex;
            int length = Active == boss || Health[boss] != ResourceLandExpedition.NightScribe.MaxHealth ? boss + 1 : boss;
            var legacy = new int[length];
            Array.Copy(Health, legacy, length);
            return legacy;
        }
        internal string Token()
        {
            var c = CultureInfo.InvariantCulture;
            var values = new[] { HeroHealth, Active, X, Z, Windup, Cooldown, AimX, AimZ, Action, ActionAge, Stamina, RegenDelay };
            string direction = RollX == 0 && RollZ == 0 ? "" : "," + RollX.ToString(c) + "," + RollZ.ToString(c);
            return string.Join(",", Array.ConvertAll(values, v => v.ToString(c))) + direction + "|" +
                string.Join(",", Array.ConvertAll(SavedHealth(), v => v.ToString(c))) + "|" + Rng.S0.ToString("X16", c) + "|" + Rng.S1.ToString("X16", c);
        }
        /// <summary>
        /// The longest windup and recovery any guard of the watch holds (revision 8: the kind-2 guards' 11 and 18 ticks).
        /// Taken from the rule table, so a slower tempo never turns the fights saved during it into refused ones.
        /// </summary>
        private static int LongestWatchWindup
        { get { int t = 0; foreach (var g in ResourceLandExpedition.Watch) t = Math.Max(t, CombatV2Rules.EnemyWindupTicks(MonsterRole.None, g.Kind)); return t; } }
        private static int LongestWatchRecovery
        { get { int t = 0; foreach (var g in ResourceLandExpedition.Watch) t = Math.Max(t, CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, g.Kind)); return t; } }
        // The Hüter's post in the old house (before #280), only to read fights saved there.
        private const long LegacyMansionGuardXmm = 467829, LegacyMansionGuardZmm = 576717;

        private static bool Near(long x, long z, long cx, long cz, long radius)
        {
            long dx = x - cx, dz = z - cz;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <param name="revision7">The token comes from section v1: a strike is checked against the revision-7 timing.</param>
        internal static bool TryRead(string token, ResourceLandRouteState route, CharacterProgression p, out WildwoodFightState state,
            bool revision7 = false)
        {
            state = null;
            if (string.IsNullOrEmpty(token) || token.Length > 240) return false;
            string[] parts = token.Split('|');
            if (parts.Length != 4) return false;
            var c = CultureInfo.InvariantCulture; var v = new int[12]; var fields = parts[0].Split(','); var hp = parts[1].Split(',');
            const int boss = ResourceLandExpedition.NightScribeIndex, skull = ResourceLandExpedition.SkullBearerIndex;
            if ((fields.Length != v.Length && fields.Length != v.Length + 2) || hp.Length < boss || hp.Length > ResourceLandExpedition.EncounterSlots ||
                (hp.Length > boss && revision7) || (hp.Length == skull && p.HouseCurse.Guests < 3) ||
                !ulong.TryParse(parts[2], NumberStyles.AllowHexSpecifier, c, out ulong a) ||
                !ulong.TryParse(parts[3], NumberStyles.AllowHexSpecifier, c, out ulong b) || (a | b) == 0) return false;
            for (int i = 0; i < v.Length; i++) if (!int.TryParse(fields[i], NumberStyles.AllowLeadingSign, c, out v[i])) return false;
            if (v[0] < 1 || v[0] > CombatRules.PreviousHealth(p, p.NachtvesperPiecesWorn) || v[1] < -1 || v[1] >= hp.Length ||
                v[4] < 0 || v[4] > LongestWatchWindup || v[5] < 0 || v[5] > LongestWatchRecovery || v[8] < 0 || v[8] > 2 || v[9] < 0 ||
                (v[8] == 0) != (v[9] == 0) || v[10] < 0 || v[10] > CombatV2Rules.StaminaMax ||
                v[11] < 0 || v[11] > CombatV2Rules.StaminaRegenDelayTicks) return false;
            var strike = revision7 ? CombatV2Rules.Revision7Primary(p.Equipment.Weapon?.Definition, p.GearBonus(WeaponAffix.Haste))
                : ResourceLandExpedition.HeroStrike(p);
            if (v[8] != 0 && v[9] >= (v[8] == 1 ? strike : CombatV2Rules.Dodge).Total) return false;
            var s = new WildwoodFightState(v[0], 0) { Active = v[1], X = v[2], Z = v[3], Windup = v[4], Cooldown = v[5],
                AimX = v[6], AimZ = v[7], Action = v[8], ActionAge = v[9], Stamina = v[10], RegenDelay = v[11] };
            if (fields.Length > v.Length)
            {
                if (s.Action != 2 || !int.TryParse(fields[12], NumberStyles.AllowLeadingSign, c, out s.RollX) ||
                    !int.TryParse(fields[13], NumberStyles.AllowLeadingSign, c, out s.RollZ) ||
                    Math.Abs((long)s.RollX) > 10000 || Math.Abs((long)s.RollZ) > 10000) return false;
                long direction = (long)s.RollX * s.RollX + (long)s.RollZ * s.RollZ;
                if (direction < 9997L * 9997 || direction > 10002L * 10002) return false;
            }
            s.Rng.Restore(a, b);
            for (int i = 0; i < hp.Length; i++) if (!int.TryParse(hp[i], NumberStyles.None, c, out s.Health[i]) ||
                s.Health[i] < 0 || s.Health[i] > ResourceLandExpedition.EncounterDefinition(i).MaxHealth) return false;
            if (s.Active < 0)
            {
                if (s.X != 0 || s.Z != 0 || s.Windup != 0 || s.Cooldown != 0 || s.Action != 0 || s.Stamina != CombatV2Rules.StaminaMax || s.RegenDelay != 0) return false;
            }
            bool settle = false;
            if (s.Active >= 0)
            {
                if (s.Active == boss && (p.HouseCurse.Guests < 3 || p.HouseCurse.Bone != 0)) return false;
                if (s.Active == skull && p.SkullBearerDefeated) return false;
                var guard = ResourceLandExpedition.EncounterDefinition(s.Active);
                if (guard.Mansion != route.InMansion || s.Health[s.Active] == 0) return false;
                long limit = guard.AlertMm + (guard.Mansion ? 600 : 1800);
                if (s.Windup > CombatV2Rules.EnemyWindupTicks(MonsterRole.None, guard.Kind) ||
                    s.Cooldown > CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, guard.Kind)) return false;
                bool current = ResourceLandExpedition.ValidPosition(s.X, s.Z, guard.Mansion) && Near(s.X, s.Z, guard.HomeX, guard.HomeZ, limit) &&
                    (s.Windup == 0 || ResourceLandExpedition.ValidPosition(s.AimX, s.AimZ, route.InMansion));
                // A fight saved in the old house (before #280) at the side chamber's old post: it reads as written, and the
                // Hüter is back at his post in the new house after the load (SettleAtPost), so nothing of the old rooms survives.
                settle = !current && s.Active == 5 && ResourceLandExpedition.LegacyPosition(s.X, s.Z, true) &&
                    Near(s.X, s.Z, LegacyMansionGuardXmm, LegacyMansionGuardZmm, limit) &&
                    (s.Windup == 0 || ResourceLandExpedition.LegacyPosition(s.AimX, s.AimZ, true));
                if (!current && !settle) return false;
            }
            if (s.Windup > 0)
            {
                if (s.Cooldown != 0) return false;
                long dx = (long)s.AimX - s.X, dz = (long)s.AimZ - s.Z;
                if (dx * dx + dz * dz > CombatV2Rules.EnemyImpactReachMm * CombatV2Rules.EnemyImpactReachMm) return false;
            }
            else if (s.AimX != 0 || s.AimZ != 0) return false;
            // An eight-slot Skull fight after a return to the village can carry the untouched default
            // mansion placeholder. The quest ledger still hides the defeated scribe. Seven-slot legacy
            // saves and any actually used slot retain their previous boss/ledger consistency checks.
            bool bossSlotUsed = hp.Length == skull || s.Active == boss || s.Health[boss] != ResourceLandExpedition.NightScribe.MaxHealth;
            if (hp.Length > boss && bossSlotUsed &&
                (p.HouseCurse.Guests < 3 || (s.Health[boss] == 0) != (p.HouseCurse.Bone != 0))) return false;
            if (hp.Length > skull && (s.Health[skull] == 0) != p.SkullBearerDefeated) return false;
            if (s.Token() != token) return false;
            s.FromOldHouse = settle;
            s.Revision7Timing = revision7;
            state = s; return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>Revision 8 (the slow tempo) writes v2. v1 holds a fight saved under the hero windups of revisions 1 to 7:
        /// its strike age cannot say on its own whether the strike already landed under the longer windup.</summary>
        private const string WildwoodFightSection = "wildwood-watch.v2";
        private const string Revision7WildwoodFightSection = "wildwood-watch.v1";
        internal WildwoodFightState WildwoodFight { get; set; }
        // Kept after TryReturn erases the outing. Re-entry and reloading cannot award a second kill.
        internal const string SkullBearerReceipt = "wildwood-ford.v1";
        public bool SkullBearerDefeated => _sections.TryGetValue(SkullBearerReceipt, out var value) && value == "defeated";
        internal bool ValidSkullBearerReceipt =>
            !_sections.TryGetValue(SkullBearerReceipt, out var value) || value == "defeated";
        internal void MarkSkullBearerDefeated() => SetSection(SkullBearerReceipt, "defeated");

        private void SyncWildwoodFight()
        {
            // A fight belongs to an outing. Without a route the loader refuses it, so the writer never emits one. A fight
            // read from v1 is written back there until the save passed its byte-identity checks (MoveToCurrentTiming).
            _sections.Remove(WildwoodFightSection);
            _sections.Remove(Revision7WildwoodFightSection);
            if (WildwoodFight != null && ResourceLandRoute.HasValue)
                SetSection(WildwoodFight.Revision7Timing ? Revision7WildwoodFightSection : WildwoodFightSection, WildwoodFight.Token());
        }
        private bool RestoreWildwoodFight(ResourceLandRouteState? route)
        {
            bool current = _sections.TryGetValue(WildwoodFightSection, out var raw);
            bool revision7 = _sections.TryGetValue(Revision7WildwoodFightSection, out var old);
            if (!current && !revision7) return true;
            if (current && revision7) return false;
            if (!route.HasValue || !WildwoodFightState.TryRead(current ? raw : old, route.Value, this, out var s, revision7)) return false;
            WildwoodFight = s; return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        internal void ReturnFromWildwood(int remainingHealth) => PlayerHealth = Math.Max(1, Math.Min(MaxPlayerHealth, remainingHealth));
    }
}
