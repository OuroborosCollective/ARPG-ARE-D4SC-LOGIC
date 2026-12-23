namespace AreArpg.Core
{
    /// <summary>One line of the memorial's inscription. Emphasis marks the two lines the owner set in italics.</summary>
    public readonly struct MemorialLine
    {
        public readonly string Text;
        public readonly bool Emphasis;
        public MemorialLine(string text, bool emphasis = false) { Text = text; Emphasis = emphasis; }
    }

    /// <summary>
    /// The memorial grave in the Totenhain of Aschenwacht (owner order 2026-12-07, #266): a broken stone whose name stayed
    /// legible, and one white flower that never wilts. It stands for itself. It is no station of Serach's lantern quest and
    /// neither the broken north grave nor the open grave; it holds no loot, opens no fight and can be neither damaged nor
    /// extinguished. Reading it and asking Serach about it write nothing: no quest, ember, ending, trust or save value
    /// changes. Name and texts are the owner's approved wording and are kept word for word.
    /// </summary>
    public static class TotenhainMemorial
    {
        public const string Contract = "AshenCrypt.Lore.Totenhain.Gedenkgrab.v1";

        /// <summary>
        /// The broken stone at the southern foot of the old ash north of the garden gate (tree footprint x -50..-46 m,
        /// z 18..22 m). That ground was never walkable, so no stored position can lie inside the stone.
        /// </summary>
        public const long StoneXmm = -48000, StoneZmm = 18400;
        /// <summary>The white flower west of the stone, between the roots, on the same never-walkable ground.</summary>
        public const long FlowerXmm = -48750, FlowerZmm = 18350;
        public const long ReachMm = 2200;

        public const string Name = "Petra Markgraf";

        public static readonly MemorialLine[] Inscription =
        {
            new MemorialLine("Petra Markgraf"),
            new MemorialLine("Ein Herz, das niemals aufhörte zu lieben", true),
            new MemorialLine("Sie gab, ohne je zu fordern."),
            new MemorialLine("Sie trug den Schmerz der Ihren, damit ihre Herzen leichter wurden."),
            new MemorialLine("In ihrer Güte lebte das Herz einer liebenden Mutter, in ihrer Nähe fand die Seele ein Zuhause."),
            new MemorialLine("Als sie von uns ging, weinte selbst die Welt."),
            new MemorialLine("Doch selbst der Tod vermochte nicht zu nehmen, was ihre Liebe hinterließ."),
            new MemorialLine("Auf ewig geliebt. Auf ewig unvergessen.", true)
        };

        public const string StoryTitle = "Ihre Geschichte – Das Herz von Immergrün";

        public static readonly string[] Story =
        {
            "Lange bevor die Asche das Land bedeckte, lebte in Immergrün eine Frau namens Petra Markgraf.",
            "Sie besaß weder eine Krone noch ein Schwert. Dennoch war ihr Herz reicher als die Schatzkammern eines jeden Königs. " +
                "Sie schenkte Trost, wo Hoffnung verloren ging, und Wärme, wo die Welt kalt geworden war. Für jene, die sie liebte, " +
                "hätte sie selbst die schwersten Bürden getragen, ohne jemals etwas dafür zu verlangen.",
            "Als ihre Lebensflamme erlosch, schien selbst der Wind für einen Augenblick zu verstummen. Die Menschen trauerten, " +
                "die Glocken klagten, und es heißt, dass selbst die Blumen Immergrüns ihre Häupter neigten.",
            "Viele Jahre später zerbrach ihr Grabstein im Totenhain. Doch ihr Name blieb lesbar. Nicht einmal die Asche " +
                "vermochte ihn auszulöschen."
        };

        /// <summary>Serach's remembrance, one paragraph each; he speaks all of it as one speech.</summary>
        public static readonly string[] SerachRemembrance =
        {
            "Petra Markgraf … Ja, ich erinnere mich.",
            "Es gibt Menschen, die hinterlassen der Welt ein Königreich. Andere hinterlassen ihr nichts als Schmerz.",
            "Doch sie hinterließ Liebe.",
            "Und glaube mir, Wanderer: Es gibt keine Flamme auf dieser Welt, die heller brennt als die Liebe einer Mutter.",
            "Bewahre ihren Namen. Manche Menschen verdienen es, die Ewigkeit zu überdauern."
        };
    }

    public sealed partial class ArenaSimulation
    {
        // Whether the name was read during this stay. It belongs to this simulation only: it is neither saved nor part of
        // the world hash, and a reload, a restart or leaving the court starts without it.
        private bool _memorialRead;

        /// <summary>Within reading reach of the memorial, in the court, alive. No quest or story state takes part.</summary>
        public bool CanReadMemorial => InCourt && !GameOver &&
            Near(TotenhainMemorial.StoneXmm, TotenhainMemorial.StoneZmm, TotenhainMemorial.ReachMm);

        /// <summary>The wanderer has read the name during this stay.</summary>
        public bool MemorialReadThisStay => _memorialRead;

        /// <summary>Reads the inscription. Changes nothing that is saved; only this stay remembers the name.</summary>
        public bool TryReadMemorial()
        {
            if (!CanReadMemorial) return false;
            _memorialRead = true;
            return true;
        }

        /// <summary>
        /// Serach speaks of her only to someone he has met who read her name during this stay. His answer leaves no memory,
        /// trust change or record.
        /// </summary>
        public bool CanAskSerachAboutMemorial => CanSpeakToSerach && Progression.SerachFirstMeeting && _memorialRead;
    }
    /// <summary>
    /// One of the owner's undead in the Totenhain (owner decision 2026-12-17, package 2, "Neu im Totenhain"): three
    /// Rusted Revenants among the graves and the Skeleton Warrior, an elite, in front of the mausoleum door. They live
    /// beside the crypt's creatures, not among them (the court keeps "nothing fights here" for <see cref="ArenaSimulation.Monsters"/>,
    /// its exit rule, its health checkpoint roster and the NPC forge), like the Aschbeter. Kept in this file because the
    /// Core test project already links it.
    /// </summary>
    public sealed class TotenhainWatchMember
    {
        public readonly int Index, Kind, HomeXmm, HomeZmm, MaxHealth, Damage, Experience, Coins, AlertMm, SpeedMm;
        public readonly string Name, Art;
        public readonly bool Elite;
        public readonly MonsterRole Role;
        public long Xmm, Zmm;
        public int Health, Windup, Cooldown;
        public long AimXmm, AimZmm;
        /// <summary>It has seen the wanderer and follows him within its leash.</summary>
        public bool Engaged;
        public bool IsDead => Health == 0;

        internal TotenhainWatchMember(int index, string name, string art, int kind, bool elite, int x, int z, int hp, int damage,
            int xp, int coins, int alert, int speed)
        {
            Index = index; Name = name; Art = art; Kind = kind; Elite = elite; Role = elite ? MonsterRole.Elite : MonsterRole.None;
            HomeXmm = x; HomeZmm = z; Xmm = x; Zmm = z; MaxHealth = hp; Health = hp; Damage = damage; Experience = xp; Coins = coins;
            AlertMm = alert; SpeedMm = speed;
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>Written once, when the Skeleton Warrior falls; a save without it is byte for byte the save it was.</summary>
        internal const string TotenhainWatchSection = "totenhain-watch.v1";
        /// <summary>The Skeleton Warrior lies dead for good (his drop came once).</summary>
        public bool TotenhainEliteFallen => _sections.TryGetValue(TotenhainWatchSection, out var value) && value == "s";
        internal bool FellTotenhainElite()
        {
            if (TotenhainEliteFallen) return false;
            SetSection(TotenhainWatchSection, "s");
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>
        /// Balance (Wolfram, 2026-12-17; hero of the entry profile: 1200 health, 133 damage a hit against ghoul armour, 120
        /// against knight armour, 0.8 s a strike): a Revenant falls in 3 hits and costs about 90 health alone, three at once
        /// about 530; the Skeleton Warrior falls in 13 hits, survives 8 of his blows and costs about 570 health undodged.
        /// Their homes keep 19 m or more from the ways to the memorial, the north grave and the open grave.
        /// </summary>
        internal static TotenhainWatchMember[] NewTotenhainWatch() => new[]
        {
            new TotenhainWatchMember(0, "Rostiger Wiedergänger", "MeshyRustedRevenant", 0, false, -75000, -10000, 380, 85, 180, 3, 8000, 280),
            new TotenhainWatchMember(1, "Rostiger Wiedergänger", "MeshyRustedRevenant", 0, false, -84000, -20000, 380, 85, 180, 3, 8000, 280),
            new TotenhainWatchMember(2, "Rostiger Wiedergänger", "MeshyRustedRevenant", 0, false, -100000, -20000, 380, 85, 180, 3, 8000, 280),
            new TotenhainWatchMember(3, "Skelettkrieger", "MeshySkeletonWarrior", 1, true, -113000, 3000, 1500, 160, 900, 15, 5000, 260),
        };

        /// <summary>How far a member follows the wanderer from its home before it walks back.</summary>
        public const long TotenhainLeashMm = 14000;
        /// <summary>The monster id the Skeleton Warrior's drop is rolled with; no creature of the crypt uses it.</summary>
        internal const int TotenhainEliteLootId = 91;

        private TotenhainWatchMember[] _totenhainWatch;
        /// <summary>The undead of the Totenhain while the wanderer is in Aschenwacht's court; null elsewhere.</summary>
        public System.Collections.Generic.IReadOnlyList<TotenhainWatchMember> TotenhainWatch => _totenhainWatch;

        /// <summary>Every court world starts with its Revenants at home; the Skeleton Warrior only until he has fallen once.</summary>
        private void PlaceTotenhainWatch()
        {
            if (!InCourt) { _totenhainWatch = null; return; }
            var watch = NewTotenhainWatch();
            if (Progression.TotenhainEliteFallen) watch[3].Health = 0;
            _totenhainWatch = watch;
        }

        /// <summary>The lantern's rest brings back the Revenants (as it does the crypt's ordinary creatures), never the elite.</summary>
        private void RestoreTotenhainRevenants()
        {
            if (_totenhainWatch == null) return;
            var fresh = NewTotenhainWatch();
            for (int i = 0; i < _totenhainWatch.Length; i++)
                if (!_totenhainWatch[i].Elite) _totenhainWatch[i] = fresh[i];
        }

        /// <summary>The nearest standing member within <paramref name="reach"/> of the wanderer, or null.</summary>
        private TotenhainWatchMember TotenhainInReach(long reach)
        {
            if (_totenhainWatch == null || !InCourt) return null;
            TotenhainWatchMember best = null; long bestSquared = reach * reach + 1;
            foreach (var w in _totenhainWatch)
            {
                if (w.IsDead) continue;
                long d = DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm);
                if (d < bestSquared) { best = w; bestSquared = d; }
            }
            return best;
        }

        private bool TotenhainNear(long radius)
        {
            if (_totenhainWatch == null) return false;
            foreach (var w in _totenhainWatch)
                if (!w.IsDead && (w.Engaged || DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm) <= radius * radius)) return true;
            return false;
        }

        /// <summary>A weapon strike lands on a member: the crypt's damage rule against its armour, no stance, no forge memory.</summary>
        private void HitTotenhain(TotenhainWatchMember w, int powerBp, int slot, SkillResult result)
        {
            result.HasTarget = true; result.TargetXmm = w.Xmm; result.TargetZmm = w.Zmm;
            int accuracy = slot <= 1 ? Progression.WeaponAccuracyBp : 10000;
            if (accuracy < 10000 && _rng.NextBasisPoints() >= accuracy) { result.Misses++; return; }
            long damage = CombatRules.Damage(new CombatStats(Progression, slot, _primaryBaseTicks), powerBp, w.Kind, _rng, out _, w.MaxHealth);
            int applied = (int)System.Math.Min(w.Health, damage);
            w.Health -= applied;
            w.Engaged = true;
            PlayerHealth = System.Math.Min(MaxPlayerHealth, PlayerHealth + (int)((long)applied * Progression.GearBonus(WeaponAffix.Siphon) / 10000));
            Progression.RecordPractice(slot, PracticeRules.ExperienceFromEffectiveAmount(applied));
            int levels = Progression.RecordWeaponPractice(applied);
            if (levels > 0) { result.WeaponLevelUps += levels; result.TrainedFamily = Progression.TrainingFamily; }
            result.TotalDamage = CombatRules.AddReportedDamage(result.TotalDamage, damage);
            result.Hits++;
            if (w.Health == 0) { FellTotenhainMember(w); result.Kills++; }
        }

        /// <summary>A skill lands on the watch: a single target strikes the nearest member, an area skill (the Ruin) every member
        /// within its radius, as it does the crypt's creatures (review of #492).</summary>
        private void HitTotenhainSkill(SkillDefinition skill, int slot, TotenhainWatchMember nearest, long range, SkillResult result)
        {
            if (skill.Target != SkillTarget.Area) { HitTotenhain(nearest, skill.PowerBp, slot, result); return; }
            foreach (var w in _totenhainWatch)
                if (!w.IsDead && DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm) <= range * range) HitTotenhain(w, skill.PowerBp, slot, result);
            result.HasTarget = true; result.TargetXmm = nearest.Xmm; result.TargetZmm = nearest.Zmm;
        }

        /// <summary>Experience, coins and a kill for each; the Skeleton Warrior also leaves a guaranteed weapon, once.</summary>
        private void FellTotenhainMember(TotenhainWatchMember w)
        {
            w.Windup = w.Cooldown = 0; w.Engaged = false;
            Kills++; Progression.RecordKill();
            Progression.AwardJewelry(_runSeed);
            Progression.EarnExperience(new System.Numerics.BigInteger(w.Experience));
            Progression.Social.TakeSupplies(w.Coins, 0);
            if (!w.Elite || !Progression.FellTotenhainElite()) return;
            bool second = LootRevisionTwo;
            LootItem item = _lootCatalog == null ? null :
                _lootCatalog.GenerateFlagged(_runSeed, CryptDepth, CurrentTick, TotenhainEliteLootId, 1, Progression.LootOrdinal, second ? LootCatalog.GuaranteedFlag : 0);
            if (second && item == null) return;
            GroundLoot.Add(new LootState { Id = _nextLootId++, Xmm = w.Xmm, Zmm = w.Zmm, WeaponBonus = 17, Item = item });
        }

        /// <summary>One tick of the Totenhain: spot, follow within the leash, wind up, strike (a dodge escapes, guard and armour soften).</summary>
        private void StepTotenhainWatch()
        {
            var watch = _totenhainWatch;
            if (watch == null || !InCourt || GameOver) return;
            foreach (var w in watch)
            {
                if (w.IsDead) continue;
                bool leashed = DistanceSquared(PlayerXmm, PlayerZmm, w.HomeXmm, w.HomeZmm) <= TotenhainLeashMm * TotenhainLeashMm;
                if (!w.Engaged && leashed && DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm) <= (long)w.AlertMm * w.AlertMm) w.Engaged = true;
                if (w.Engaged && !leashed) { w.Engaged = false; w.Windup = 0; }
                if (w.Windup > 0)
                {
                    if (--w.Windup > 0) continue;
                    w.Cooldown = CombatV2Rules.EnemyRecoveryTicks(w.Role, w.Kind);
                    if (DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm) <= CombatV2Rules.EnemyImpactReachMm * CombatV2Rules.EnemyImpactReachMm &&
                        DistanceSquared(PlayerXmm, PlayerZmm, w.AimXmm, w.AimZmm) <= 1400L * 1400L)
                        ReceiveBlowFrom(w.Damage, w.Xmm, w.Zmm);
                    w.AimXmm = w.AimZmm = 0;
                    if (GameOver) return;
                    continue;
                }
                if (w.Cooldown > 0) w.Cooldown--;
                if (w.Engaged)
                {
                    StepTotenhainToward(w, PlayerXmm, PlayerZmm, 1350);
                    if (w.Cooldown == 0 &&
                        DistanceSquared(PlayerXmm, PlayerZmm, w.Xmm, w.Zmm) <= CombatV2Rules.EnemyImpactReachMm * CombatV2Rules.EnemyImpactReachMm)
                    {
                        w.Windup = CombatV2Rules.EnemyWindupTicks(w.Role, w.Kind);
                        w.AimXmm = PlayerXmm; w.AimZmm = PlayerZmm;
                    }
                }
                else StepTotenhainToward(w, w.HomeXmm, w.HomeZmm, 0);
            }
        }

        private void StepTotenhainToward(TotenhainWatchMember w, long tx, long tz, long stopMm)
        {
            long dx = tx - w.Xmm, dz = tz - w.Zmm;
            long length = FixedMath.IntegerSqrt(dx * dx + dz * dz);
            if (length <= stopMm || length == 0) return;
            long step = System.Math.Min(w.SpeedMm, length - stopMm);
            if (TryTotenhainStep(w, w.Xmm + dx * step / length, w.Zmm + dz * step / length)) return;
            // Slide along a grave or the wall, as the crypt's creatures do.
            if (dx != 0 && TryTotenhainStep(w, w.Xmm + System.Math.Sign(dx) * System.Math.Min(step, System.Math.Abs(dx)), w.Zmm)) return;
            if (dz != 0) TryTotenhainStep(w, w.Xmm, w.Zmm + System.Math.Sign(dz) * System.Math.Min(step, System.Math.Abs(dz)));
        }

        private bool TryTotenhainStep(TotenhainWatchMember w, long x, long z)
        {
            if (!CanStand(x, z)) return false;
            long leash = TotenhainLeashMm + 2000;
            if (DistanceSquared(x, z, w.HomeXmm, w.HomeZmm) > leash * leash) return false;
            foreach (var other in _totenhainWatch)
                if (!ReferenceEquals(other, w) && !other.IsDead && DistanceSquared(x, z, other.Xmm, other.Zmm) < 900L * 900L) return false;
            w.Xmm = x; w.Zmm = z;
            return true;
        }

        /// <summary>The watch in the world hash once it has moved, fought or fallen: every other world, and a court whose
        /// undead still wait untouched at home, keeps its hash (the legacy court saves pin theirs).</summary>
        private void MixTotenhainWatch(ref ulong h)
        {
            if (_totenhainWatch == null) return;
            bool untouched = true;
            foreach (var w in _totenhainWatch)
                untouched &= w.Health == w.MaxHealth && w.Xmm == w.HomeXmm && w.Zmm == w.HomeZmm && w.Windup == 0 && w.Cooldown == 0 && !w.Engaged;
            if (untouched) return;
            Mix(ref h, 0x544F54454E484149UL); // "TOTENHAI"
            foreach (var w in _totenhainWatch)
            {
                Mix(ref h, unchecked((ulong)w.Xmm)); Mix(ref h, unchecked((ulong)w.Zmm)); Mix(ref h, (ulong)w.Health);
                Mix(ref h, (ulong)w.Windup); Mix(ref h, (ulong)w.Cooldown); Mix(ref h, w.Engaged ? 1UL : 0UL);
                // The aim decides whether a wind-up's blow lands (review of #492).
                Mix(ref h, unchecked((ulong)w.AimXmm)); Mix(ref h, unchecked((ulong)w.AimZmm));
            }
        }
    }
}
