using System;
using System.Globalization;
using System.Numerics;
using System.Linq;

namespace AreArpg.Core
{
    /// <summary>A walk between the two existing thresholds. The departure simulation is
    /// parked at the actual trigger until its original passage supplies the next world.</summary>
    public readonly struct OpenWorldPilotPilgrimWalk
    {
        public const string Id = "openworld-pilgrim.v1";
        public const long CourtOriginXmm = -58100, CourtOriginZmm = -51000;
        public const long VillageEdgeZmm = -26400, CourtEdgeZmm = -43000;
        private const long VillagePavingMm = 178;

        // A cancelled walk returns to the *same* parked encounter. The ordinary
        // checkpoint resets timers and positions on a normal area restart. Carry
        // them only for the lifetime of this walk, never into its destination.
        internal sealed class Encounter
        {
            internal ulong Sequence, Spent;
            internal int Stamina, Dodged, Kills, NextLoot;
            internal long DodgeX, DodgeZ;
            internal PotionType Drink;
            internal AschbeterState Penitent;
            internal ForgeVillageCheckpoint LegacyVillage;
            internal TotenhainWatchMember[] Watch;

            internal static Encounter Read(string[] fields, CharacterProgression p, ulong tick)
            {
                var a = JourneyNumbers.Read(fields[1], 9);
                int pool = CombatV2Rules.StaminaMax;
                if (p.NachtvesperComplete) pool += pool * NachtvesperSet.FullSetStaminaBp / 10000;
                if (a == null || a[0] < 0 || a[0] > ulong.MaxValue || a[1] < 0 || a[1] > pool ||
                    a[2] < 0 || a[2] > ulong.MaxValue || a[2] > (BigInteger)tick + 1 ||
                    BigInteger.Abs(a[3]) > 10000 || BigInteger.Abs(a[4]) > 10000 || a[5] < 0 || a[5] > (int)PotionType.Regen ||
                    a[6] < 0 || a[6] > int.MaxValue || a[7] < 0 || a[7] > int.MaxValue || a[7] > p.LifetimeKills ||
                    a[8] < 1 || a[8] > 1 + (p.AschbeterFallen ? 1 : 0) + (p.TotenhainEliteFallen ? 1 : 0)) return null;
                var e = new Encounter
                {
                    Sequence = (ulong)a[0], Stamina = (int)a[1], Spent = (ulong)a[2],
                    DodgeX = (long)a[3], DodgeZ = (long)a[4], Drink = (PotionType)(int)a[5],
                    Dodged = (int)a[6], Kills = (int)a[7], NextLoot = (int)a[8]
                };
                if (!p.InCourt)
                {
                    if (fields[2] != "-") return null;
                    if (p.Social.Forge != null) return fields[3] == "-" ? e : null;
                    // Villagers used to have no checkpoint owner before Forge.
                    // Park them only in this legacy case and only during the walk.
                    return ForgeVillageCheckpoint.TryRead(fields[3], out e.LegacyVillage) &&
                        e.LegacyVillage != null ? e : null;
                }
                if (fields[2] == "-")
                {
                    if (!p.AschbeterFallen) return null;
                }
                else
                {
                    e.Penitent = AschbeterState.ReadParked(fields[2], tick, p.AschbeterFallen);
                    if (e.Penitent == null) return null;
                }
                e.Watch = ArenaSimulation.NewTotenhainWatch();
                var v = JourneyNumbers.Read(fields[3], e.Watch.Length * 5);
                if (v == null) return null;
                int i = 0;
                foreach (var w in e.Watch)
                {
                    bool InLeash(BigInteger x, BigInteger z)
                    {
                        var dx = x - w.HomeXmm;
                        var dz = z - w.HomeZmm;
                        return dx * dx + dz * dz <= FixedMath.Square(ArenaSimulation.TotenhainLeashMm) &&
                            CourtLayout.CanStand((long)x, (long)z);
                    }
                    var x = v[i++]; var z = v[i++]; var hp = v[i++]; var ax = v[i++]; var az = v[i++];
                    if (!InLeash(x, z) || hp < 0 || hp > w.MaxHealth || (w.Elite && (hp == 0) != p.TotenhainEliteFallen) ||
                        ((ax != 0 || az != 0) && !InLeash(ax, az))) return null;
                    w.Xmm = (long)x; w.Zmm = (long)z; w.Health = (int)hp;
                    w.AimXmm = (long)ax; w.AimZmm = (long)az;
                }
                return e;
            }
        }

        // A single immutable departure snapshot and its axis-aligned route are shared
        // across steps. Derived positions and lengths are never read from a save.
        internal sealed class Origin
        {
            internal readonly string Prefix;
            internal readonly int Kills, NextLoot, Life;
            internal readonly bool FromCourt, Lit;
            internal readonly int Act, Health, Resource, C0, C1, C2, C3;
            internal readonly long X, Z, PreviousX, PreviousZ, FacingX, FacingZ;
            internal readonly ulong Seed, Tick, Rng0, Rng1;
            internal readonly long TargetX, TargetZ;
            private readonly (long X, long Z, long End)[] _corners;
            private int _count;
            internal long Length => _corners[_count - 1].End;
            internal bool Matches(ForgeVillageCheckpoint v) =>
                v != null && v.Seed == Seed && v.Tick == Tick && v.X == X && v.Z == Z &&
                v.PreviousX == PreviousX && v.PreviousZ == PreviousZ && v.Health == Health &&
                v.Resource == Resource && v.DirectionX == 0 && v.DirectionZ == 0 &&
                v.Rng0 == Rng0 && v.Rng1 == Rng1 &&
                v.Cooldowns[0] == C0 && v.Cooldowns[1] == C1 && v.Cooldowns[2] == C2 && v.Cooldowns[3] == C3;

            internal Origin(BigInteger[] n, string[] fields, Encounter encounter)
            {
                Act = (int)n[1]; FromCourt = n[2] == 1;
                Seed = (ulong)n[3]; Tick = (ulong)n[4];
                X = (long)n[5]; Z = (long)n[6]; PreviousX = (long)n[7]; PreviousZ = (long)n[8];
                Health = (int)n[9]; Resource = (int)n[10];
                C0 = (int)n[11]; C1 = (int)n[12]; C2 = (int)n[13]; C3 = (int)n[14];
                FacingX = (long)n[15]; FacingZ = (long)n[16];
                Rng0 = (ulong)n[17]; Rng1 = (ulong)n[18]; Lit = n[19] == 1;
                Kills = encounter.Kills; NextLoot = encounter.NextLoot;
                Life = encounter.Penitent == null || encounter.Penitent.IsDead ? -1 : encounter.Penitent.Stamina;
                // JourneyNumbers.Read accepts only invariant canonical decimals.
                Prefix = string.Join(";", fields, 0, 4) + ";";
                _corners = new (long X, long Z, long End)[FromCourt ? 5 : 9];
                if (FromCourt)
                {
                    TargetX = 0;
                    TargetZ = Act == 1 ? OpenWorldPilotProjection.FirstVillageZmm : OpenWorldPilotProjection.ReturnVillageZmm;
                    Court(X, Z);
                    Court(X, -CourtOriginXmm);
                    Add(0, CourtEdgeZmm);
                    Add(0, VillageEdgeZmm);
                    Add(0, TargetZ);
                }
                else
                {
                    TargetX = Lit ? CourtLore.BellCourtRestXmm : ArenaSimulation.CourtRevisitXmm;
                    TargetZ = Lit ? CourtLore.BellCourtRestZmm : ArenaSimulation.CourtRevisitZmm;
                    Add(X, Z);
                    Add(0, Z);
                    Add(0, VillageEdgeZmm);
                    Add(0, CourtEdgeZmm);
                    Court(-1850, 58100);
                    Court(-1850, 57290);
                    Court(-590, 57290);
                    Court(-590, TargetZ);
                    Court(TargetX, TargetZ);
                }
            }

            private void Court(long x, long z) => Add(CourtOriginXmm + z, CourtOriginZmm - x);
            private void Add(long x, long z)
            {
                long end = 0;
                if (_count != 0)
                {
                    var p = _corners[_count - 1];
                    if (p.X == x && p.Z == z) return;
                    if (p.X != x && p.Z != z) throw new InvalidOperationException("Diagonal pilgrim segment.");
                    end = p.End + Math.Abs(x - p.X) + Math.Abs(z - p.Z);
                }
                _corners[_count++] = (x, z, end);
            }

            internal (long X, long Z) Point(long distance)
            {
                for (int i = 1; i < _count; ++i)
                {
                    var b = _corners[i];
                    if (distance > b.End) continue;
                    var a = _corners[i - 1];
                    long step = distance - a.End;
                    return (a.X + Math.Sign(b.X - a.X) * step, a.Z + Math.Sign(b.Z - a.Z) * step);
                }
                throw new InvalidOperationException("Invalid pilgrim distance.");
            }

            internal long Advance(long distance, long step)
            {
                // Reach an elbow before turning. A remainder must never cut a solid
                // corner or move the player after release.
                if (step > 0)
                    for (int i = 1; i < _count; i++)
                        if (_corners[i].End > distance) return Math.Min(distance + step, _corners[i].End);
                if (step < 0)
                    for (int i = _count - 2; i >= 0; i--)
                        if (_corners[i].End < distance) return Math.Max(distance + step, _corners[i].End);
                return distance;
            }
        }

        internal readonly Origin Source;
        public readonly long DistanceMm;
        public bool FromCourt => Source.FromCourt;
        public ulong Seed => Source.Seed;
        public ulong ParkedTick => Source.Tick;
        public long SourceXmm => Source.X;
        public long SourceZmm => Source.Z;
        public long LengthMm => Source.Length;
        public long WorldXmm => Source.Point(DistanceMm).X;
        public long WorldZmm => Source.Point(DistanceMm).Z;
        public long WorldYmm => FloorYmm(WorldXmm, WorldZmm);

        public static long FloorYmm(long worldX, long worldZ)
        {
            long offset = OpenWorldPilotProjection.CourtOffsetYmm;
            if (worldZ <= CourtEdgeZmm)
                return offset + CourtLayout.HeightMm(CourtOriginZmm - worldZ, worldX - CourtOriginXmm);
            if (worldZ >= VillageEdgeZmm) return VillagePavingMm;
            long lip = offset + CourtLayout.HeightMm(CourtOriginZmm - CourtEdgeZmm, -CourtOriginXmm);
            return lip + (VillagePavingMm - lip) * (worldZ - CourtEdgeZmm) / (VillageEdgeZmm - CourtEdgeZmm);
        }

        private OpenWorldPilotPilgrimWalk(Origin source, long distance)
        {
            Source = source;
            DistanceMm = distance;
        }

        internal OpenWorldPilotPilgrimWalk Advance(long step) =>
            new OpenWorldPilotPilgrimWalk(Source, Source.Advance(DistanceMm, step));
        internal string Token() => Source.Prefix + DistanceMm.ToString(CultureInfo.InvariantCulture);

        private static bool ValidApproach(bool court, long x, long z)
        {
            if (!court) return EntryWorldLayout.CanStand(x, z) &&
                FixedMath.Square(x) + FixedMath.Square(z - ArenaSimulation.ReturnPassageZmm) <=
                FixedMath.Square(ArenaSimulation.VillageCourtGateRadiusMm);
            // Swept radius 450 mm against the actual tower, slate ridge and chapel.
            // Keep normal movement outside the clear approach to the 58.10 m bend.
            return CourtLayout.CanStand(x, z) &&
                FixedMath.Square(x - CourtLayout.ExitXmm) + FixedMath.Square(z - CourtLayout.ExitZmm) <=
                FixedMath.Square(ArenaSimulation.PassageRadiusMm) &&
                ((x >= -5500 && z >= 57500 && z <= 59240) || (z >= 58000 && z <= 58230));
        }

        internal static bool TryRead(string raw, CharacterProgression p, out OpenWorldPilotPilgrimWalk state)
        {
            state = default;
            if (string.IsNullOrEmpty(raw) || raw.Length > 1024 || p.EntryAct < 1 || p.EntryAct > 2 ||
                p.InKilnYard || p.InRavenRefuge || p.ResourceLandRoute.HasValue || p.RequiresOpenWorldRuntime ||
                p.Journey.Location != 0 || (!p.InCourt && (p.EntryAct != 2 || p.VillageArrivalDue))) return false;
            var fields = raw.Split(';');
            if (fields.Length != 5 || !long.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var distance)) return false;
            var n = JourneyNumbers.Read(fields[0], 20);
            if (n == null) return false;
            bool In(int i, BigInteger lo, BigInteger hi) => n[i] >= lo && n[i] <= hi;
            if (n[0] != 1 || n[1] != p.EntryAct || n[2] != (p.InCourt ? 1 : 0) ||
                !In(3, 0, ulong.MaxValue) || !In(4, 0, ulong.MaxValue) ||
                !In(9, 1, CombatRules.MaximumHealth(p)) || !In(10, 0, 100) ||
                !In(15, -10000, 10000) || !In(16, -10000, 10000) || (n[15] == 0 && n[16] == 0) ||
                !In(17, 0, ulong.MaxValue) || !In(18, 0, ulong.MaxValue) || (n[17] | n[18]) == 0 ||
                n[19] != (!p.InCourt && p.IsCheckpointLanternLit(14) ? 1 : 0) || distance < 0) return false;
            for (int i = 5; i <= 8; ++i) if (!In(i, -70000, 70000)) return false;
            for (int i = 11; i <= 14; ++i) if (!In(i, 0, 1000)) return false;
            if (!ValidApproach(p.InCourt, (long)n[5], (long)n[6])) return false;
            if (p.InCourt ? !CourtLayout.CanStand((long)n[7], (long)n[8]) :
                !EntryWorldLayout.CanStand((long)n[7], (long)n[8])) return false;
            if (BigInteger.Abs(n[5] - n[7]) > ArenaSimulation.PlayerSpeedMmPerTick ||
                BigInteger.Abs(n[6] - n[8]) > ArenaSimulation.PlayerSpeedMmPerTick) return false;
            var encounter = Encounter.Read(fields, p, (ulong)n[4]);
            if (encounter == null) return false;
            var a = new Origin(n, fields, encounter);
            if (distance > a.Length || (encounter.LegacyVillage != null && !a.Matches(encounter.LegacyVillage))) return false;
            var walk = new OpenWorldPilotPilgrimWalk(a, distance);
            if (walk.Token() != raw) return false;
            state = walk;
            return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotPilgrimWalk? PilgrimWalk { get; private set; }

        internal bool SupersededPilgrimWalk { get; private set; }

        internal void SetPilgrimWalk(OpenWorldPilotPilgrimWalk? walk)
        {
            SupersededPilgrimWalk = false;
            PilgrimWalk = walk;
            if (walk.HasValue) SetSection(OpenWorldPilotPilgrimWalk.Id, walk.Value.Token());
            else _sections.Remove(OpenWorldPilotPilgrimWalk.Id);
        }

        private bool RestorePilgrimWalk()
        {
            foreach (var key in _sections.Keys)
                if (key != OpenWorldPilotPilgrimWalk.Id && key.StartsWith("openworld-pilgrim.", StringComparison.OrdinalIgnoreCase)) return false;
            if (!TryGetSection(OpenWorldPilotPilgrimWalk.Id, out var raw)) return true;
            if (!OpenWorldPilotPilgrimWalk.TryRead(raw, this, out var walk)) return false;
            var a = walk.Source;
            if (LoadedHealth != null && (LoadedHealth.Seed != a.Seed || LoadedHealth.Player != a.Health ||
                LoadedHealth.Format != 2 || LoadedHealth.Kills != a.Kills || LoadedHealth.NextLoot != a.NextLoot ||
                LoadedHealth.PenitentLife != a.Life || LoadedHealth.Drops.Count != 0)) return false;
            if (!walk.FromCourt && Social.Forge != null)
            {
                if (!ForgeVillageCheckpoint.TryRead(Social.Forge.Checkpoint, out var v) || v == null) return false;
                // Older clients keep unknown AC22 sections while advancing the
                // parked village. The active walk never advances its source tick.
                // Keep the original bytes until the simulation consumes the save.
                // A full-health village omits the optional combat section.
                // Its own checkpoint still carries health and the run seed.
                if (v.Seed == a.Seed && v.Tick > a.Tick && Social.Forge.ProcessedTicks >= v.Tick &&
                    v.Health == a.Health)
                {
                    SupersededPilgrimWalk = true;
                    return true;
                }
                if (!a.Matches(v)) return false;
            }
            PilgrimWalk = walk;
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool _preparingPilgrim;
        private long _pilgrimInput;

        private void RestorePilgrimSource()
        {
            if (Progression.SupersededPilgrimWalk) Progression.SetPilgrimWalk(null);
            if (!Progression.PilgrimWalk.HasValue) return;
            var a = Progression.PilgrimWalk.Value.Source;
            if (a.Seed != _runSeed || a.Act != Progression.EntryAct || a.FromCourt != InCourt ||
                !CanStand(a.X, a.Z)) throw new InvalidOperationException("Pilgrim checkpoint does not match the departure.");
            CurrentTick = a.Tick;
            PlayerXmm = a.X; PlayerZmm = a.Z;
            PrevPlayerXmm = a.PreviousX; PrevPlayerZmm = a.PreviousZ;
            PlayerHealth = a.Health; Resource = a.Resource;
            Cooldowns[0] = a.C0; Cooldowns[1] = a.C1; Cooldowns[2] = a.C2; Cooldowns[3] = a.C3;
            FacingXbp = a.FacingX; FacingZbp = a.FacingZ;
            _rng.Restore(a.Rng0, a.Rng1);
            // Rehydrate fresh mutable actors. No simulation can mutate another
            // simulation's snapshot, even after turning back from the threshold.
            var e = OpenWorldPilotPilgrimWalk.Encounter.Read(a.Prefix.Split(';'), Progression, a.Tick);
            if (e == null) throw new InvalidOperationException("Invalid parked encounter.");
            ActionSequence = e.Sequence; Stamina = e.Stamina;
            _staminaSpent = e.Spent != 0; _staminaSpentTick = _staminaSpent ? e.Spent - 1 : 0;
            _dodgeXbp = e.DodgeX; _dodgeZbp = e.DodgeZ; _drinkType = e.Drink;
            DodgedAttacks = e.Dodged; Kills = e.Kills; _nextLootId = e.NextLoot;
            Aschbeter = e.Penitent; _totenhainWatch = e.Watch;
            if (e.LegacyVillage != null) RestoreVillageActors(e.LegacyVillage);
        }

        internal bool PilgrimAnchor(OpenWorldPilotPilgrimWalk walk) =>
            !GameOver && !LootOnGround && ActiveResourceLand == null && !Progression.ResourceLandRoute.HasValue &&
            _runSeed == walk.Seed && CurrentTick == walk.ParkedTick && PlayerXmm == walk.SourceXmm &&
            PlayerZmm == walk.SourceZmm && Progression.EntryAct == walk.Source.Act &&
            PlayerHealth == walk.Source.Health && Resource == walk.Source.Resource &&
            (walk.FromCourt ? InCourt && AtWorldPassage : AtVillageCourtGate) && CanStand(PlayerXmm, PlayerZmm);

        private static bool PilgrimDestination(ArenaSimulation next, OpenWorldPilotPilgrimWalk walk) =>
            next != null && next.Progression.EntryAct == 2 && !next.Progression.PilgrimWalk.HasValue &&
            (walk.FromCourt ? next.IsVillage : next.InCourt) && next.PlayerXmm == walk.Source.TargetX &&
            next.PlayerZmm == walk.Source.TargetZ && next.CanStand(next.PlayerXmm, next.PlayerZmm);

        public bool TryBeginPilgrimWalk()
        {
            if (Progression.PilgrimWalk.HasValue || ActionKind != CombatActionKind.None || GuardHeld || GameOver || LootOnGround ||
                !(InCourt && AtWorldPassage || AtVillageCourtGate)) return false;
            string token = JourneyNumbers.Join(1, Progression.EntryAct, InCourt ? 1 : 0, _runSeed, CurrentTick,
                PlayerXmm, PlayerZmm, PrevPlayerXmm, PrevPlayerZmm, PlayerHealth, Resource,
                Cooldowns[0], Cooldowns[1], Cooldowns[2], Cooldowns[3], FacingXbp, FacingZbp,
                _rng.S0, _rng.S1, !InCourt && Progression.IsCheckpointLanternLit(14) ? 1 : 0);
            token += ";" + JourneyNumbers.Join(ActionSequence, Stamina, _staminaSpent ? _staminaSpentTick + 1 : 0,
                _dodgeXbp, _dodgeZbp, (int)_drinkType, DodgedAttacks, Kills, _nextLootId);
            token += ";" + (Aschbeter == null ? "-" : JourneyNumbers.Join(Aschbeter.HashFields().Cast<object>().ToArray()));
            // The gate is many leash lengths from the watch. Never drop a live
            // attack or cooldown if that invariant changes with a later layout.
            if (InCourt && _totenhainWatch.Any(w => w.Engaged || w.Windup != 0 || w.Cooldown != 0)) return false;
            string company = "-";
            if (InCourt)
                company = string.Join(",", _totenhainWatch.Select(w =>
                    JourneyNumbers.Join(w.Xmm, w.Zmm, w.Health, w.AimXmm, w.AimZmm)));
            else if (Progression.Social.Forge == null)
            {
                if (!ForgeVillageCheckpoint.TryRead(CaptureForgeVillage(), out var old) || old == null) return false;
                old.DirectionX = old.DirectionZ = 0;
                company = old.Token();
            }
            token += ";" + company + ";0";
            if (!OpenWorldPilotPilgrimWalk.TryRead(token, Progression, out var walk) || !PilgrimAnchor(walk) ||
                !PilgrimDestination(TryTraversePassage(), walk)) return false;
            // Keep a held command for the next tick but never save it as a new
            // direction in the parked village. A cold read always waits for input.
            _pilgrimInput = -(walk.FromCourt ? _directionXbp : _directionZbp);
            _directionXbp = _directionZbp = 0;
            Progression.SetPilgrimWalk(walk);
            return true;
        }

        private const long PilgrimAxisThresholdBp = 200;

        // The controller has already applied its radial dead zone and normalized
        // the vector. Gate ownership, travel readiness and motion are separate checks.
        public bool HasPilgrimApproachInput =>
            (InCourt ? _directionXbp : _directionZbp) <= -PilgrimAxisThresholdBp;

        private void StepPilgrimWalk()
        {
            var walk = Progression.PilgrimWalk.Value;
            if (Math.Abs(_pilgrimInput) < PilgrimAxisThresholdBp || !PilgrimAnchor(walk)) return;
            long speed = PlayerSpeedMmPerTick * Progression.MoveSpeedBp / 10000;
            long step = speed * FixedMath.Clamp(_pilgrimInput, -10000, 10000) / 10000;
            var moved = walk.Advance(step);
            if (moved.DistanceMm != walk.DistanceMm) Progression.SetPilgrimWalk(moved);
        }

        // Use the same normalized axis as the step that returned to the origin.
        // A neutral stick on a restored path must not cancel it.
        public bool TryFinishPilgrimRetreat() =>
            _pilgrimInput <= -PilgrimAxisThresholdBp && TryCancelPilgrimWalk();

        public bool TryCancelPilgrimWalk()
        {
            var walk = Progression.PilgrimWalk;
            if (!walk.HasValue || walk.Value.DistanceMm != 0 || !PilgrimAnchor(walk.Value)) return false;
            Progression.SetPilgrimWalk(null);
            _pilgrimInput = 0;
            return true;
        }

        public ArenaSimulation TryPreparePilgrimArrival()
        {
            if (!Progression.PilgrimWalk.HasValue) return null;
            var walk = Progression.PilgrimWalk.Value;
            if (walk.DistanceMm != walk.LengthMm || !PilgrimAnchor(walk)) return null;
            ArenaSimulation next;
            _preparingPilgrim = true;
            try { next = TryTraversePassage(); }
            finally { _preparingPilgrim = false; }
            return PilgrimDestination(next, walk) ? next : null;
        }
    }
}
