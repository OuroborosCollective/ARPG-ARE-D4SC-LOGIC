using System;

namespace AreArpg.Core
{
    /// <summary>
    /// Role tactics under combat v2 (issue #221, owner decision of 4 December 2026). Only creatures with an explicit
    /// role use them; legacy creatures (role None) and combat v1 keep their exact rules. Damage, health and timings
    /// still come from the role table (#74) and the enemy table (#127). The distances and tick counts here are
    /// calibration candidates, not tested balance.
    /// </summary>
    public static class MonsterTactics
    {
        /// <summary>An archer closer than this backs off instead of shooting from point-blank range.</summary>
        public const long RangedRetreatMm = 4000L;
        /// <summary>Distance from the player of the spot a shield bearer or a swarm creature takes, inside melee reach.</summary>
        public const long RingMm = 1300L;
        /// <summary>Shield bearers and swarm creatures charge straight in and take their spot only from this close.</summary>
        public const long EngageMm = 4000L;
        /// <summary>How close to its spot a creature must be before it strikes from there.</summary>
        public const long SpotToleranceMm = 400L;
        /// <summary>The longest an elite in reach waits for an opening before it strikes anyway.</summary>
        public const int ElitePatienceTicks = 20;
        /// <summary>A swarm creature in reach that has not reached its spot still bites on these ticks.</summary>
        public const int SwarmPatienceTicks = 10;
        /// <summary>Out of sight, a role creature in the crypt follows the player over at most this many floor cells.</summary>
        public const int PursuitCells = 3;
        /// <summary>
        /// Group rule (#127, owner decision of 5 December 2026): at most this many creatures announce a blow at the
        /// player at the same time.
        /// </summary>
        public const int MaximumAttackers = 2;
        /// <summary>Melee creatures without a place wait at this distance from the player, outside every melee reach.</summary>
        public const long LurkMm = 2600L;
        /// <summary>
        /// The turn moves on by one creature every this many ticks; a creature is on turn for two such spans, long
        /// enough to step in from the ring and begin its blow.
        /// </summary>
        public const int TurnTicks = 6;
        /// <summary>Creatures farther away than this neither see nor follow the player (the existing aggro radius).</summary>
        public const long AggroMm = 14000L;

        private static readonly long[] DirX = { 10000, 7071, 0, -7071, -10000, -7071, 0, 7071 };
        private static readonly long[] DirZ = { 0, 7071, 10000, 7071, 0, -7071, -10000, -7071 };

        /// <summary>The nearest of eight compass directions to a vector; ties take the lower index.</summary>
        public static int Octant(long dx, long dz)
        {
            int best = 0;
            long bestDot = long.MinValue;
            for (int i = 0; i < 8; i++)
            {
                long dot = checked(dx * DirX[i] + dz * DirZ[i]);
                if (dot > bestDot) { bestDot = dot; best = i; }
            }
            return best;
        }

        /// <summary>Unit vector of a compass direction in basis points.</summary>
        public static void Direction(int octant, out long xBp, out long zBp)
        {
            int k = ((octant % 8) + 8) % 8;
            xBp = DirX[k]; zBp = DirZ[k];
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>
        /// True while the player cannot answer at once: the recovery of an attack or a cast, or a drink. An elite
        /// waits for this opening (combat v2 role tactics).
        /// </summary>
        public bool PlayerOpening
        {
            get
            {
                if (ActionKind == CombatActionKind.Drink) return true;
                return (IsAttack(ActionKind) || ActionKind == CombatActionKind.Cast) && ActionPhase == CombatPhase.Recovery;
            }
        }

        /// <summary>
        /// One tick of a role creature's tactic against the player, after the aggro, sight and mind checks. Returns
        /// true when the tactic used the tick (moved or held); false lets the ordinary chase or windup run.
        /// </summary>
        private bool StepRoleTactic(MonsterState enemy, long distance2)
        {
            bool inReach = distance2 <= FixedMath.Square(MonsterRoles.AttackRangeMm(enemy.Role));
            long speed = CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role, enemy.Family, enemy.Kind);
            switch (enemy.Role)
            {
                case MonsterRole.Ranged:
                    // Back off from a close player, but only as far as the player stays in sight; pinned against a wall
                    // or at a corner that would break the line, the archer shoots after all.
                    return distance2 < FixedMath.Square(MonsterTactics.RangedRetreatMm) && RetreatInSight(enemy, speed);
                case MonsterRole.Elite:
                    // Hold in reach until the player opens up, at most ElitePatienceTicks. Where creatures take turns
                    // (group rule), the turn is the wait: an elite on turn strikes.
                    if (!inReach || _onTurn.Count > 0) return false;
                    return !PlayerOpening && (CurrentTick + (ulong)enemy.Id) % MonsterTactics.ElitePatienceTicks != 0;
                case MonsterRole.Shield:
                case MonsterRole.Swarm:
                    if (distance2 > FixedMath.Square(MonsterTactics.EngageMm) || !TacticSpot(enemy, out long spotX, out long spotZ)) return false;
                    bool atSpot = DistanceSquared(enemy.Xmm, enemy.Zmm, spotX, spotZ) <= FixedMath.Square(MonsterTactics.SpotToleranceMm);
                    bool swarmBites = enemy.Role == MonsterRole.Swarm && (CurrentTick + (ulong)enemy.Id) % MonsterTactics.SwarmPatienceTicks == 0;
                    if (atSpot || (inReach && swarmBites)) return false;
                    return MoveCreatureToward(enemy, spotX, spotZ, speed);
                default:
                    return false;
            }
        }

        /// <summary>
        /// The spot a shield bearer or a swarm creature takes: shield bearers step into the player's front, the
        /// creatures of a swarm spread over the eight compass directions around the player. False if the spot is not
        /// standable; the creature then approaches directly.
        /// </summary>
        private bool TacticSpot(MonsterState enemy, out long spotX, out long spotZ) { return TacticSpot(enemy, MonsterTactics.RingMm, out spotX, out spotZ); }

        /// <summary>The same spot at another distance from the player.</summary>
        private bool TacticSpot(MonsterState enemy, long ringMm, out long spotX, out long spotZ)
        {
            long dirX, dirZ;
            if (enemy.Role == MonsterRole.Shield)
            {
                dirX = FacingXbp; dirZ = FacingZbp;
                if (dirX == 0 && dirZ == 0) MonsterTactics.Direction(MonsterTactics.Octant(enemy.Xmm - PlayerXmm, enemy.Zmm - PlayerZmm), out dirX, out dirZ);
            }
            else
            {
                // Living swarm creatures near the player, in id order; the first one keeps its own side.
                int count = 0, index = 0;
                MonsterState first = null;
                foreach (MonsterState other in Monsters)
                {
                    if (other.IsDead || other.Role != MonsterRole.Swarm ||
                        DistanceSquared(other.Xmm, other.Zmm, PlayerXmm, PlayerZmm) > FixedMath.Square(MonsterTactics.AggroMm)) continue;
                    count++;
                    if (other.Id < enemy.Id) index++;
                    if (first == null || other.Id < first.Id) first = other;
                }
                if (count == 0 || first == null) { spotX = spotZ = 0; return false; }
                int baseOctant = MonsterTactics.Octant(first.Xmm - PlayerXmm, first.Zmm - PlayerZmm);
                MonsterTactics.Direction(baseOctant + index * 8 / count, out dirX, out dirZ);
            }
            spotX = PlayerXmm + dirX * ringMm / 10000;
            spotZ = PlayerZmm + dirZ * ringMm / 10000;
            return CanStand(spotX, spotZ);
        }

        /// <summary>Back off one step from the player, but never out of sight. False if no such step exists.</summary>
        private bool RetreatInSight(MonsterState enemy, long speed)
        {
            long fromX = enemy.Xmm, fromZ = enemy.Zmm;
            if (!StepCreatureAway(enemy, PlayerXmm, PlayerZmm, speed)) return false;
            if (CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm)) return true;
            enemy.Xmm = fromX; enemy.Zmm = fromZ;
            return false;
        }

        private readonly System.Collections.Generic.HashSet<MonsterState> _lurkers = new System.Collections.Generic.HashSet<MonsterState>();
        private readonly System.Collections.Generic.HashSet<MonsterState> _onTurn = new System.Collections.Generic.HashSet<MonsterState>();
        private readonly System.Collections.Generic.List<MonsterState> _fighters = new System.Collections.Generic.List<MonsterState>();

        /// <summary>
        /// Group rule of combat v2 (#127): at most MaximumAttackers creatures announce a blow at the player at the same
        /// time; the others wait on the ring and move up when it is their turn. Nothing is stored: the turns follow from
        /// the tick and from who is in the fight, the places from the warnings that are running.
        /// The creatures in the fight (alive, within sight and reach of the fight, after the player) stand in id order.
        /// Two neighbours in that order are on turn; every TurnTicks the turn moves on by one, so each creature is on
        /// turn for two spans and then waits until the round comes back to it. A creature on turn steps in and strikes
        /// when a place is free. A running warning always keeps its place (the ember warden's pulse too), and a pulse
        /// that is due takes the next free place before anyone else.
        /// With MaximumAttackers or fewer creatures in the fight there are no turns and nothing changes.
        /// </summary>
        private void AssignAttackPlaces()
        {
            _lurkers.Clear(); _onTurn.Clear();
            if (!CombatV2) return;
            _fighters.Clear();
            int announced = 0;
            foreach (MonsterState enemy in Monsters)
            {
                if (enemy.IsDead || enemy.Kind == 4 || enemy.Kind == 5 || SleepingWarlord(enemy)) continue;
                if (enemy.BossWindupTicks > 0) { if (!enemy.WindupAtCompanion) { announced++; _fighters.Add(enemy); } continue; }
                if (DistanceSquared(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm) > FixedMath.Square(MonsterTactics.AggroMm) ||
                    !CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm)) continue;
                // A creature that is not after the player takes no turn: its mind waits or the companion is nearer.
                if (enemy.Mind != null && enemy.Mind.DecisionState.Action != AshenCrypt.MemoryForge.ForgeAction.Attack &&
                    enemy.Mind.DecisionState.Action != AshenCrypt.MemoryForge.ForgeAction.None) continue;
                if (CompanionIsNearerTarget(enemy, out _)) continue;
                _fighters.Add(enemy);
            }
            if (_fighters.Count <= MonsterTactics.MaximumAttackers) return;
            _fighters.Sort((a, b) => a.Id.CompareTo(b.Id));
            int first = (int)((CurrentTick / MonsterTactics.TurnTicks) % (ulong)_fighters.Count);
            for (int k = 0; k < MonsterTactics.MaximumAttackers; k++) _onTurn.Add(_fighters[(first + k) % _fighters.Count]);
            int places = Math.Max(0, MonsterTactics.MaximumAttackers - announced);
            // The pulse first, then the creatures on turn in their order; everyone else who is ready waits.
            foreach (MonsterState enemy in _fighters)
                if (enemy.BossWindupTicks == 0 && enemy.AttackCooldownTicks <= 1 && EmberPulseDue(enemy))
                { if (places > 0) places--; else _lurkers.Add(enemy); }
            for (int k = 0; k < _fighters.Count; k++)
            {
                MonsterState enemy = _fighters[(first + k) % _fighters.Count];
                if (enemy.BossWindupTicks > 0 || enemy.AttackCooldownTicks > 1 || EmberPulseDue(enemy)) continue; // announced, recovering, or handled above
                if (_onTurn.Contains(enemy) && places > 0) places--; else _lurkers.Add(enemy);
            }
        }

        /// <summary>True while fewer than MaximumAttackers warnings at the player are running; asked when a blow would begin.</summary>
        private bool AttackPlaceFree()
        {
            int announced = 0;
            foreach (MonsterState enemy in Monsters)
                if (!enemy.IsDead && enemy.Kind != 4 && enemy.Kind != 5 && enemy.BossWindupTicks > 0 && !enemy.WindupAtCompanion) announced++;
            return announced < MonsterTactics.MaximumAttackers;
        }

        /// <summary>True for the ember warden when his pulse may begin this tick: off cooldown and the player within its range.</summary>
        private bool EmberPulseDue(MonsterState enemy)
        {
            return (ChapterId == 2 || InBonusFloor) && enemy.Kind == 3 && enemy.Rift == RiftFoe.None && !enemy.IsDead && enemy.BossWindupTicks == 0 &&
                enemy.BossPulseCooldownTicks <= 1 &&
                DistanceSquared(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm) <= FixedMath.Square(EmberPulseStartRangeMm);
        }

        /// <summary>
        /// A creature without a place waits. An archer holds its band, comes up to its range from farther away and still
        /// backs off from a close player. A
        /// creature that is on turn but finds both places taken stands where it is. Everyone else goes to the ring at
        /// LurkMm, a shield bearer in the player's front and a swarm creature on its own side, and stays there until its
        /// turn. Nobody steps out of sight to wait.
        /// </summary>
        private void Lurk(MonsterState enemy, long distance2)
        {
            long speed = CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role, enemy.Family, enemy.Kind);
            if (enemy.Role == MonsterRole.Ranged)
            {
                if (distance2 < FixedMath.Square(MonsterTactics.RangedRetreatMm)) RetreatInSight(enemy, speed);
                else if (distance2 > FixedMath.Square(MonsterRoles.AttackRangeMm(MonsterRole.Ranged)))
                {
                    // Too far to shoot: come up to its range while it waits, so the arrow is ready on its turn.
                    long far = FixedMath.IntegerSqrt(distance2), reach = MonsterRoles.AttackRangeMm(MonsterRole.Ranged);
                    long atX = PlayerXmm + (enemy.Xmm - PlayerXmm) * reach / far, atZ = PlayerZmm + (enemy.Zmm - PlayerZmm) * reach / far;
                    long oldX = enemy.Xmm, oldZ = enemy.Zmm;
                    if (MoveCreatureToward(enemy, atX, atZ, speed) && !CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm))
                    { enemy.Xmm = oldX; enemy.Zmm = oldZ; }
                }
                return;
            }
            if (_onTurn.Contains(enemy)) return;
            long spotX, spotZ;
            if (!((enemy.Role == MonsterRole.Shield || enemy.Role == MonsterRole.Swarm) && TacticSpot(enemy, MonsterTactics.LurkMm, out spotX, out spotZ)))
            {
                long distance = FixedMath.IntegerSqrt(distance2);
                long dx = enemy.Xmm - PlayerXmm, dz = enemy.Zmm - PlayerZmm;
                if (distance == 0) { MonsterTactics.Direction(enemy.Id, out dx, out dz); distance = 10000; }
                spotX = PlayerXmm + dx * MonsterTactics.LurkMm / distance;
                spotZ = PlayerZmm + dz * MonsterTactics.LurkMm / distance;
                if (!CanStand(spotX, spotZ)) return;
            }
            if (DistanceSquared(enemy.Xmm, enemy.Zmm, spotX, spotZ) <= FixedMath.Square(MonsterTactics.SpotToleranceMm)) return;
            long fromX = enemy.Xmm, fromZ = enemy.Zmm;
            if (MoveCreatureToward(enemy, spotX, spotZ, speed) && !CombatSight(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm))
            { enemy.Xmm = fromX; enemy.Zmm = fromZ; }
        }

        /// <summary>
        /// Out of sight in the crypt, a role creature that last chose to attack follows the player round walls when the
        /// floor path is at most PursuitCells long; a creature that never engaged the player does not track it through
        /// walls. An archer cannot pace here: its retreat never gives up the line of sight. Returns true if it moved.
        /// </summary>
        private bool PursueOutOfSight(MonsterState enemy)
        {
            if (!InDungeon) return false;
            // A creature whose mind last chose to wait is not dragged after the player (review of PR #222).
            // Without the forge there is no mind and the creature follows.
            if (enemy.Mind != null && enemy.Mind.DecisionState.Action != AshenCrypt.MemoryForge.ForgeAction.Attack) return false;
            var layout = Progression.Dungeon.Current.Layout;
            long speed = CombatV2Rules.EnemyChaseSpeedMmPerTick(enemy.Role, enemy.Family, enemy.Kind);
            // In the player's own cell only a wall corner blocks the line: step straight in instead of idling.
            if (layout.SameCell(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm)) return MoveCreatureToward(enemy, PlayerXmm, PlayerZmm, speed);
            if (!layout.PathStep(enemy.Xmm, enemy.Zmm, PlayerXmm, PlayerZmm, MonsterTactics.PursuitCells, out long stepX, out long stepZ)) return false;
            return MoveCreatureToward(enemy, stepX, stepZ, speed);
        }

        /// <summary>Walk toward a point without overshooting it, sliding along walls like the ordinary chase.</summary>
        private bool MoveCreatureToward(MonsterState enemy, long targetX, long targetZ, long speed)
        {
            long dx = targetX - enemy.Xmm, dz = targetZ - enemy.Zmm;
            long distance = FixedMath.IntegerSqrt(FixedMath.Square(dx) + FixedMath.Square(dz));
            if (distance == 0) return false;
            long step = Math.Min(speed, distance);
            return TryCreatureStep(enemy, enemy.Xmm + dx * step / distance, enemy.Zmm + dz * step / distance);
        }

        /// <summary>Step directly away from a point. Returns false if walls leave no way back.</summary>
        private bool StepCreatureAway(MonsterState enemy, long fromX, long fromZ, long speed)
        {
            long dx = enemy.Xmm - fromX, dz = enemy.Zmm - fromZ;
            if (dx == 0 && dz == 0) dz = -1;
            long distance = Math.Max(1, FixedMath.IntegerSqrt(FixedMath.Square(dx) + FixedMath.Square(dz)));
            return TryCreatureStep(enemy, enemy.Xmm + dx * speed / distance, enemy.Zmm + dz * speed / distance);
        }

        private bool TryCreatureStep(MonsterState enemy, long nx, long nz)
        {
            long x = enemy.Xmm, z = enemy.Zmm;
            if (CanStand(nx, nz)) { enemy.Xmm = nx; enemy.Zmm = nz; }
            else if (CanStand(nx, enemy.Zmm)) enemy.Xmm = nx;
            else if (CanStand(enemy.Xmm, nz)) enemy.Zmm = nz;
            return enemy.Xmm != x || enemy.Zmm != z;
        }
    }
}
