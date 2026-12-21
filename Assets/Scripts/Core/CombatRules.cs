using System;

namespace AreArpg.Core
{
    /// <summary>Read-only derived combat values; CharacterProgression remains the sole persisted stat owner.</summary>
    public readonly struct CombatStats
    {
        public long WeaponPoints { get; }
        internal readonly bool Balanced;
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

        internal CombatStats(CharacterProgression progression, int skillSlot, int acceptedPrimaryTicks)
        {
            if (progression == null) throw new ArgumentNullException(nameof(progression));
            var weapon = progression.Equipment.Weapon;
            var profile = WeaponProfiles.For(weapon?.Definition);
            Balanced = progression.CombatVersion >= 2;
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
            Balanced = false; ImpactPermille = 0;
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
        /// The highest maximum health the character could have with the whole Nachtvesper on. A save checks health it kept
        /// against this before its equipment is read back (the equipment rides in an envelope around the base checkpoint);
        /// every place that resumes from such health keeps it within the real maximum.
        /// </summary>
        public static int HealthCeiling(CharacterProgression progression)
        {
            if (progression == null) throw new ArgumentNullException(nameof(progression));
            return NachtvesperSet.WithHealthBonus(1200 + progression.VitalityHealthBonus, NachtvesperSet.Pieces.Length);
        }

        /// <summary>Use the existing FixedMath order and caller-owned PRNG, preserving ordinary replay outcomes.</summary>
        public static long Damage(CombatStats stats, int powerBp, int enemyKind, DeterministicRng rng, out bool critical, int maxHealth = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (powerBp < 0 || enemyKind < 0 || enemyKind > 5) throw new ArgumentOutOfRangeException();
            return DamageWithArmor(stats, powerBp, ArmorBp(enemyKind), rng, out critical,
                maxHealth > 0 ? maxHealth : PreviewHealth(enemyKind));
        }

        /// <summary>Same order with an explicit armour value, so a monster role can supply its own reduction.</summary>
        public static long DamageWithArmor(CombatStats stats, int powerBp, int armorBp, DeterministicRng rng, out bool critical, int maxHealth = 320)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (powerBp < 0 || armorBp < 0) throw new ArgumentOutOfRangeException();
            long raw = FixedMath.Damage(stats.WeaponPoints, powerBp, MainStat, stats.AdditiveDamageBp,
                armorBp, stats.CritChanceBp, rng, out critical);
            return Resolve(stats, raw, maxHealth, critical);
        }

        /// <summary>
        /// The exact result of Damage for a known critical outcome, without touching any PRNG. Presentation uses it
        /// to show what a stat or skill changes; it never decides a hit.
        /// </summary>
        public static long PreviewDamage(CombatStats stats, int powerBp, int enemyKind, bool critical, int maxHealth = 0)
        {
            if (powerBp < 0 || enemyKind < 0 || enemyKind > 5) throw new ArgumentOutOfRangeException();
            const long Bp = 10000;
            long damage = checked(stats.WeaponPoints * powerBp) / Bp;
            damage = checked(damage * (Bp + MainStat * 10)) / Bp;
            damage = checked(damage * (Bp + stats.AdditiveDamageBp)) / Bp;
            if (critical) damage = checked(damage * CriticalMultiplierBp) / Bp;
            damage = checked(damage * Bp) / (Bp + Math.Max(0, ArmorBp(enemyKind)));
            return Resolve(stats, Math.Max(1, damage), maxHealth > 0 ? maxHealth : PreviewHealth(enemyKind), critical);
        }

        /// <summary>Keep the existing int UI result contract while preventing per-hit and area-sum wraparound.</summary>
        public static int AddReportedDamage(int previous, long damage)
        {
            if (previous < 0 || damage < 0) throw new ArgumentOutOfRangeException();
            return damage >= int.MaxValue - previous ? int.MaxValue : previous + (int)damage;
        }
    }
}
