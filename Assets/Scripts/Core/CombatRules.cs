using System;

namespace AreArpg.Core
{
    /// <summary>Read-only derived combat values; CharacterProgression remains the sole persisted stat owner.</summary>
    public readonly struct CombatStats
    {
        public long WeaponPoints { get; }
        internal readonly bool Balanced;
        public int CriticalDamageBp { get; }
        internal readonly bool Punish;
        internal readonly int ImpactPermille;
        public int AdditiveDamageBp { get; }
        public int MaximumHealth { get; }
        public int HealingBonus { get; }
        /// <summary>Critical chance of the carried weapon type (default 19 % unarmed).</summary>
        public int CritChanceBp { get; }
        /// <summary>The unconditional additive damage share every character starts with (+20 %).</summary>
        public const int BaseAdditiveBp = 2000;
        /// <summary>Skill slot of Ruin, the spell that a staff (magic focus) strengthens.</summary>
        public const int RuinSkillSlot = 3;

        /// <summary>Derive finite values from the current progression, widening weapon addition before arithmetic.</summary>
        public CombatStats(CharacterProgression progression, int skillSlot) : this(progression, skillSlot, 0) { }

        internal CombatStats(CharacterProgression progression, int skillSlot, int acceptedPrimaryTicks, bool staggered = false)
        {
            if (progression == null) throw new ArgumentNullException(nameof(progression));
            var weapon = progression.Equipment.Weapon;
            var profile = WeaponProfiles.For(weapon?.Definition);
            Balanced = progression.CombatVersion >= 2;
            var family = weapon?.Definition.Family;
            // A heavy melee follow-up during a broken stance converts the existing roll.
            // Neither area magic nor a projectile inherits the opening.
            Punish = Balanced && skillSlot == 1 && staggered && family.HasValue &&
                family != WeaponFamily.Staff && family != WeaponFamily.Bow && family != WeaponFamily.Shield;
            CriticalDamageBp = !Balanced || skillSlot == RuinSkillSlot ? CombatRules.CriticalMultiplierBp :
                CombatRules.CriticalFor(weapon?.Definition);
            // Tie a primary hit to its unmodified duration, so short daggers cannot hit an axe's limit twice
            // in the same time. Haste shortens the recovery but never increases the per-hit budget.
            int ticks = acceptedPrimaryTicks > 0 ? acceptedPrimaryTicks : CombatV2Rules.Primary(weapon?.Definition).Total;
            ImpactPermille = skillSlot == 0 ? Math.Min(150, 13 * ticks) : 0;
            long basis = weapon == null ? CombatRules.UnarmedPower(progression) : CombatRules.WeaponPower(progression, weapon) * (long)profile.DamageBp / 10000;
            WeaponPoints = basis + CombatRules.UpgradePoints(progression);
            CritChanceBp = weapon != null ? profile.CritChanceBp : CombatRules.CriticalChanceBp;
            AdditiveDamageBp = BaseAdditiveBp + progression.GearBonus(WeaponAffix.Power) + progression.MightDamageBonusBp +
                progression.PracticeDamageBonusBp(skillSlot) + progression.WeaponMasteryDamageBonusBp +
                progression.Crafting.AttackBonusBp + progression.Village.BuffetAttackBp +
                (skillSlot == RuinSkillSlot ? profile.RuinFocusBp : 0);
            MaximumHealth = CombatRules.MaximumHealth(progression);
            HealingBonus = progression.ResolveHealBonus + progression.PracticeHealingBonus;
        }

        /// <summary>Explicit values, for previews and rule tests only.</summary>
        internal CombatStats(long weaponPoints, int additiveDamageBp, int critChanceBp)
        {
            Balanced = false; ImpactPermille = 0; Punish = false; CriticalDamageBp = CombatRules.CriticalMultiplierBp;
            WeaponPoints = weaponPoints; AdditiveDamageBp = additiveDamageBp; CritChanceBp = critChanceBp;
            MaximumHealth = 0; HealingBonus = 0;
        }
    }

    /// <summary>Pure revision-one combat rules over existing integer units, with no health or RNG ownership.</summary>
    public static class CombatRules
    {
        public const int Revision = 1;
        public const int CriticalChanceBp = 1900;
        public const int CriticalMultiplierBp = 15000;
        public const int MainStat = 190;

        /// <summary>Base power before the weapon profile, shared by combat and both comparison views.</summary>
        public static int WeaponPower(CharacterProgression p, WeaponItem weapon) =>
            weapon == null ? UnarmedPower(p) : p.CombatVersion >= 2 ? weapon.Power : weapon.Definition.BasePower;

        public static int UnarmedPower(CharacterProgression p) => p.CombatVersion >= 2 ? 42 : 95;

        // Keep earned points in the save. Repeated pickups approach one additional boss upgrade, never infinity.
        public static int UpgradePoints(CharacterProgression p) =>
            p.CombatVersion < 2 ? p.WeaponBonus : (int)(34L * p.WeaponBonus / (68L + p.WeaponBonus));

        internal static int CriticalFor(WeaponDefinition weapon)
        {
            if (weapon == null) return CriticalMultiplierBp;
            switch (weapon.Family)
            {
                case WeaponFamily.Dagger: return 18000;
                case WeaponFamily.Spear: return 16500;
                case WeaponFamily.Sword:
                case WeaponFamily.Axe:
                case WeaponFamily.Mace: return weapon.TwoHanded ? 14500 : CriticalMultiplierBp;
                default: return CriticalMultiplierBp;
            }
        }

        // Defense uses the attack/defense ratio. All segments join exactly at 1/8, 1, 5/2
        // and 8. Only the small polynomial branch squares values (attack < 8 * 10000).
        // Keep the 1-HP floor for the final hit after percentage absorption.
        internal static long AfterDefense(long attack, int defense)
        {
            if (attack < 0 || defense < 0 || defense > 10000) throw new ArgumentOutOfRangeException();
            if (defense == 0) return attack;
            if (attack >= 8L * defense) return attack / 10 * 9 + (attack % 10) * 9 / 10;
            if (8 * attack <= defense) return attack / 10;
            long d2 = (long)defense * defense;
            if (attack <= defense)
            {
                long t = 8 * attack - defense;
                return attack * (49 * d2 + 3 * t * t) / (490 * d2);
            }
            if (2 * attack <= 5L * defense)
            {
                long t = 2 * attack - 5L * defense;
                return attack * (21 * d2 - t * t) / (30 * d2);
            }
            long u = attack - 8L * defense;
            return attack * (1089 * d2 - 8 * u * u) / (1210 * d2);
        }

        // The hero's armour rating also determines flat defense. Guard, dodge, Ward,
        // armour absorption and the actual HP loss still belong to ReceiveHit.
        internal static int CreatureBlow(MonsterRole role, int kind, int original, int wornBp, bool forestRoute = false)
        {
            // Bear, Rattler and the warden's pulse already have authored telegraphs and damage.
            if (kind >= 4 || (kind == 3 && original == 190)) return original;
            int attack;
            switch (role)
            {
                case MonsterRole.Swarm: attack = 120; break;
                case MonsterRole.Ranged: attack = 147; break;
                case MonsterRole.Shield: attack = 200; break;
                case MonsterRole.Elite: attack = 254; break;
                default: attack = kind >= 1 ? 200 : 160; break;
            }
            long adjusted = AfterDefense(attack, 15 + Math.Min(6000, Math.Max(0, wornBp)) / 150);
            // The through route to Aschenzoll brings consecutive packs into reach. Preserve its authored
            // attrition budget (+12.5% at most); defense may still reduce damage below the original blow.
            return (int)(forestRoute ? Math.Min(adjusted, (long)original + original / 8) : adjusted);
        }

        // Match the health of the entry roster for UI previews. Real hits always pass the target's maximum.
        private static int PreviewHealth(int kind) => kind == 0 ? 320 : kind == 1 ? 650 : 2400;

        // Small hits keep their actual value. Above half the limit, diminishing returns preserve the
        // difference between weapons without allowing a one-hit kill. The square fits even at Int32.MaxValue.
        internal static long Taper(long raw, long limit)
        {
            limit = Math.Max(1L, limit);
            long start = limit / 2;
            if (raw <= start) return raw;
            long span = limit - start;
            // Once the quotient is zero, avoid adding one to a potentially saturated input.
            if (raw >= span * span + start) return limit;
            return limit - span * span / (raw - start + span);
        }

        private static long Resolve(CombatStats stats, long raw, int maxHealth, bool critical)
        {
            if (!stats.Balanced) return raw;
            // Heavy strikes and Ruin can reach 1/6 of a bar, 1/4 on a critical.
            long health = (long)maxHealth * (critical ? 3 : 2);
            long limit = stats.ImpactPermille == 0 ? health / 12 : health * stats.ImpactPermille / 2000;
            return Taper(raw, limit);
        }

        /// <summary>Damage reduction of each enemy kind in basis points, as used by every hit.</summary>
        public static int ArmorBp(int enemyKind) { return enemyKind >= 2 ? 4000 : (enemyKind == 1 ? 2200 : 1000); }

        /// <summary>Preserve the existing bounded Vitality scaling without storing a second health value.</summary>
        public static int MaximumHealth(CharacterProgression progression)
        {
            if (progression == null) throw new ArgumentNullException(nameof(progression));
            return NachtvesperSet.WithHealthBonus(1200 + progression.VitalityHealthBonus, progression.NachtvesperPiecesWorn);
        }

        /// <summary>
        /// Historical upper bound for checkpoints inside the save envelope, with the whole Nachtvesper on. A save checks health it kept
        /// against this before its equipment is read back (the equipment rides in an envelope around the base checkpoint);
        /// every place that resumes from such health keeps it within the real maximum.
        /// </summary>
        public static int HealthCeiling(CharacterProgression progression)
        {
            if (progression == null) throw new ArgumentNullException(nameof(progression));
            return PreviousHealth(progression, NachtvesperSet.Pieces.Length);
        }

        // Revision-9 saves used +20 per rank to 1000. Validate against that historical
        // maximum only when reading an old checkpoint. New checkpoints use the live cap.
        internal static int PreviousHealth(CharacterProgression p, int worn) =>
            NachtvesperSet.WithHealthBonus(1200 + p.LinearVitalityBonus, worn);

        internal static int ResumeHealth(CharacterProgression p, int stored)
        {
            int cap = MaximumHealth(p);
            int previous = PreviousHealth(p, p.NachtvesperPiecesWorn);
            if (stored == 0) return 0;
            return Math.Max(1, (int)Math.Min(cap, (long)stored * cap / previous));
        }

        /// <summary>Use the existing FixedMath order and caller-owned PRNG, preserving ordinary replay outcomes.</summary>
        public static long Damage(CombatStats stats, int powerBp, int enemyKind, DeterministicRng rng, out bool critical, int maxHealth = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (powerBp < 0 || enemyKind < 0 || enemyKind > 5) throw new ArgumentOutOfRangeException();
            return RollHit(stats, powerBp, ArmorBp(enemyKind), rng, out critical,
                maxHealth > 0 ? maxHealth : PreviewHealth(enemyKind), enemyKind >= 4);
        }

        /// <summary>Same order with an explicit armour value, so a monster role can supply its own reduction.</summary>
        public static long DamageWithArmor(CombatStats stats, int powerBp, int armorBp, DeterministicRng rng, out bool critical, int maxHealth = 320) =>
            RollHit(stats, powerBp, armorBp, rng, out critical, maxHealth, false);

        private static long RollHit(CombatStats stats, int powerBp, int armorBp, DeterministicRng rng,
            out bool critical, int maxHealth, bool timedBoss)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (powerBp < 0 || armorBp < 0) throw new ArgumentOutOfRangeException();
            if (!stats.Balanced)
                return FixedMath.Damage(stats.WeaponPoints, powerBp, MainStat, stats.AdditiveDamageBp,
                    armorBp, stats.CritChanceBp, rng, out critical);
            // Consume exactly one roll, including guaranteed follow-ups, to preserve the loot stream.
            critical = rng.NextBasisPoints() < FixedMath.ClampInt(stats.CritChanceBp, 0, 10000) || stats.Punish;
            return Hit(stats, powerBp, armorBp, critical, maxHealth, timedBoss);
        }

        /// <summary>
        /// The exact result of Damage for a known critical outcome, without touching any PRNG. Presentation uses it
        /// to show what a stat or skill changes; it never decides a hit.
        /// </summary>
        public static long PreviewDamage(CombatStats stats, int powerBp, int enemyKind, bool critical, int maxHealth = 0)
        {
            if (powerBp < 0 || enemyKind < 0 || enemyKind > 5) throw new ArgumentOutOfRangeException();
            return Hit(stats, powerBp, ArmorBp(enemyKind), critical, maxHealth > 0 ? maxHealth : PreviewHealth(enemyKind), enemyKind >= 4);
        }

        private static long Hit(CombatStats stats, int powerBp, int armorBp, bool critical, int maxHealth, bool timedBoss)
        {
            const long Bp = 10000;
            long damage = checked(stats.WeaponPoints * powerBp) / Bp;
            damage = checked(damage * (Bp + MainStat * 10)) / Bp;
            damage = checked(damage * (Bp + stats.AdditiveDamageBp)) / Bp;
            if (critical) damage = checked(damage * stats.CriticalDamageBp) / Bp;
            if (stats.Balanced)
            {
                // Bear and Rattler have short, authored attack windows. Keep starter blows and counters
                // on the same part of the curve. At 90% transfer, 0.9 / 1.26 equals the old 1 / 1.4.
                int defense = timedBoss ? 7 : 8 + Math.Min(10000, armorBp) / 160;
                if (timedBoss) armorBp = 2600;
                damage = AfterDefense(damage, defense);
            }
            damage = checked(damage * Bp) / (Bp + armorBp);
            return Resolve(stats, Math.Max(1, damage), maxHealth, critical);
        }

        /// <summary>Keep the existing int UI result contract while preventing per-hit and area-sum wraparound.</summary>
        public static int AddReportedDamage(int previous, long damage)
        {
            if (previous < 0 || damage < 0) throw new ArgumentOutOfRangeException();
            return damage >= int.MaxValue - previous ? int.MaxValue : previous + (int)damage;
        }
    }
}
