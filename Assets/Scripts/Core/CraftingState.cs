using System;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace AreArpg.Core
{
    /// <summary>
    /// Persisted gathering/crafting state: skill experience, materials, one potion item per type (the tier is the
    /// affix), bandages, the once-only revive cloth, carpentry outputs, affix runes and the running buffs. It owns no
    /// clock: the simulation advances the buff countdown once per existing 100-ms step.
    /// </summary>
    public sealed class CraftingState
    {
        private readonly long[] _experience = new long[CraftingRules.SkillCount];
        private readonly int[] _materials = new int[CraftingRules.MaterialCount];
        private readonly int[] _potions = new int[CraftingRules.PotionTypeCount * CraftingRules.TierCount];
        private readonly int[] _bandages = new int[CraftingRules.TierCount];
        public int ReviveClothCount { get; private set; }
        public int WoodenFrameCount { get; private set; }
        public int BowCount { get; private set; }
        public int AffixRuneCount { get; private set; }
        public int ActiveWardTicks { get; private set; }
        public int ActiveMightTicks { get; private set; }
        public int ActiveRegenTicks { get; private set; }
        public int RegenPerTick { get; private set; }
        public int LastHealAmount { get; private set; }
        private readonly WeaponAffix[] _runes = new WeaponAffix[8];
        public int RuneSlots { get { return _runes.Length; } }
        /// <summary>Owner set by CharacterProgression so a recipe can raise the persisted weapon power.</summary>
        internal CharacterProgression Owner { get; set; }

        public int Level(CraftSkill skill) { return CraftingRules.LevelForExperience(_experience[(int)skill]); }
        public long Experience(CraftSkill skill) { return _experience[(int)skill]; }
        public int MaterialCount(MaterialKind kind) { return _materials[(int)kind]; }

        internal void RecordExperience(CraftSkill skill, BigInteger amount)
        {
            if (amount <= BigInteger.Zero) return;
            int i = (int)skill;
            long add = amount > new BigInteger(WeaponMasteryRules.MaxExperience) ? WeaponMasteryRules.MaxExperience : (long)amount;
            _experience[i] = add > WeaponMasteryRules.MaxExperience - _experience[i] ? WeaponMasteryRules.MaxExperience : _experience[i] + add;
        }

        public void AddMaterial(MaterialKind kind, int count)
        {
            if (count < 0 || (int)kind < 0 || (int)kind >= CraftingRules.MaterialCount) throw new ArgumentOutOfRangeException(nameof(kind));
            _materials[(int)kind] = Math.Min(int.MaxValue - count, _materials[(int)kind]) + count;
        }

        private bool Has(MaterialKind kind, int count) { return _materials[(int)kind] >= count; }
        private void Take(MaterialKind kind, int count) { _materials[(int)kind] -= count; }

        /// <summary>Gather at a real spot: add reproducible yields with the same saturation as AddMaterial, and train
        /// only on the amount actually stored (a full stock earns nothing).</summary>
        public bool GatherAt(CraftSkill skill, ulong seed, out int[] yields)
        {
            yields = CraftingRules.Gather(skill, Level(skill), seed);
            int stored = 0;
            for (int i = 0; i < yields.Length; i++)
            {
                if (yields[i] <= 0) continue;
                int free = int.MaxValue - _materials[i];
                int take = Math.Min(yields[i], free);
                _materials[i] += take;
                stored += take;
            }
            if (stored > 0) RecordExperience(skill, CraftingRules.ExperienceFromEffectiveAmount(stored));
            return stored > 0;
        }

        public int PotionCount(PotionType type, PotionTier tier) { return _potions[(int)type * CraftingRules.TierCount + (int)tier]; }
        public int PotionCount(PotionType type) { int n = 0; for (int t = 0; t < CraftingRules.TierCount; t++) n += PotionCount(type, (PotionTier)t); return n; }

        // ---- The healing flask (#277): the heal-potion counts above are its charges; HealingFlask holds the rules. ----

        /// <summary>The owner's flask level (its own save section); a state without an owner has the start flask.</summary>
        public int FlaskLevel { get { return Owner?.FlaskLevel ?? 0; } }
        public int FlaskCapacity { get { return HealingFlask.Capacity(FlaskLevel); } }
        /// <summary>Heal potions of every tier together.</summary>
        public int FlaskCharges { get { return PotionCount(PotionType.Heal); } }
        public bool FlaskFull { get { return FlaskCharges >= FlaskCapacity; } }

        /// <summary>One more potion of the type fits: a heal potion only into an empty flask slot, the others always.</summary>
        public bool HasRoomFor(PotionType type) { return type != PotionType.Heal || !FlaskFull; }

        /// <summary>
        /// The one way a potion enters the pack. A heal potion fills an empty flask slot; with the flask full it is refused
        /// (false) and nothing changes. Ward, Might and Regen stay unlimited.
        /// </summary>
        public bool AddPotion(PotionType type, PotionTier tier)
        {
            if (!HasRoomFor(type)) return false;
            _potions[(int)type * CraftingRules.TierCount + (int)tier]++;
            return true;
        }

        /// <summary>
        /// A rest point: every empty slot fills with a Medium charge for free. Charges already in the flask keep their tier, so
        /// a brewed Large is never downgraded. Returns how many slots were filled.
        /// </summary>
        public int RefillFlaskAtRest()
        {
            int empty = FlaskCapacity - FlaskCharges;
            if (empty <= 0) return 0;
            _potions[(int)PotionType.Heal * CraftingRules.TierCount + (int)HealingFlask.RestTier] += empty;
            return empty;
        }

        /// <summary>Set on loading a save from before #277 that carries more heal potions than the start flask holds.</summary>
        internal bool FlaskExcessPending { get; set; }

        /// <summary>
        /// The legacy migration, run once by the first simulation step after such a load: the best charges up to the capacity
        /// stay, every heal potion above it goes back into exactly the herbs its recipe consumes (one recipe for every tier).
        /// Returns how many potions were given back.
        /// </summary>
        internal int SettleFlaskExcess()
        {
            if (!FlaskExcessPending) return 0;
            FlaskExcessPending = false;
            long excess = (long)FlaskCharges - FlaskCapacity;
            if (excess <= 0) return 0;
            long returned = 0;
            for (int t = 0; t < CraftingRules.TierCount && excess > 0; t++) // lowest tier first: the best charges stay
            {
                int i = (int)PotionType.Heal * CraftingRules.TierCount + t;
                int take = (int)Math.Min(_potions[i], excess);
                _potions[i] -= take; excess -= take; returned += take;
            }
            CraftingRules.PotionRecipe(PotionType.Heal, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
            AddMaterial(a, (int)Math.Min(int.MaxValue, ca * returned));
            AddMaterial(b, (int)Math.Min(int.MaxValue, cb * returned));
            return (int)Math.Min(int.MaxValue, returned);
        }

        /// <summary>Brew one potion of the type; the tier is a level-based random affix, never a chosen item. A heal potion
        /// needs an empty flask slot: a full flask refuses the brew before any material is taken.</summary>
        public bool BrewPotion(PotionType type, ulong seed)
        {
            CraftingRules.PotionRecipe(type, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
            if (!HasRoomFor(type) || !Has(a, ca) || !Has(b, cb)) return false;
            Take(a, ca); Take(b, cb);
            AddPotion(type, CraftingRules.RollTier(Level(CraftSkill.Alchemy), seed));
            RecordExperience(CraftSkill.Alchemy, CraftingRules.ExperienceFromEffectiveAmount(ca + cb));
            return true;
        }

        /// <summary>Drink the highest available tier of a potion type; applies its effect and starts the buff.</summary>
        public bool DrinkPotion(PotionType type)
        {
            for (int t = CraftingRules.TierCount - 1; t >= 0; t--)
            {
                var tier = (PotionTier)t;
                if (PotionCount(type, tier) == 0) continue;
                _potions[(int)type * CraftingRules.TierCount + t]--;
                int ticks = CraftingRules.DurationTicks(tier);
                if (type == PotionType.Heal) LastHealAmount = CraftingRules.HealAmount(tier);
                else if (type == PotionType.Ward) ActiveWardTicks = Math.Max(ActiveWardTicks, ticks);
                else if (type == PotionType.Regen) { ActiveRegenTicks = Math.Max(ActiveRegenTicks, ticks); RegenPerTick = CraftingRules.RegenPerTick(tier); }
                else ActiveMightTicks = Math.Max(ActiveMightTicks, ticks);
                return true;
            }
            return false;
        }

        public int DefenseBonusBp { get { return ActiveWardTicks > 0 ? CraftingRules.BuffBonusBp : 0; } }
        public int AttackBonusBp { get { return ActiveMightTicks > 0 ? CraftingRules.BuffBonusBp : 0; } }

        public int BandageCount(BandageTier tier) { return _bandages[(int)tier]; }

        public bool CraftBandage(BandageTier tier)
        {
            MaterialKind a, b; int ca, cb;
            switch (tier)
            {
                case BandageTier.Medium: a = MaterialKind.Ashenflieder; ca = 2; b = MaterialKind.Grauwurz; cb = 1; break;
                case BandageTier.Mighty: a = MaterialKind.Nachtbluete; ca = 2; b = MaterialKind.Grauwurz; cb = 2; break;
                default: a = MaterialKind.Ashenflieder; ca = 1; b = a; cb = 0; break;
            }
            if (!Has(a, ca) || (cb > 0 && !Has(b, cb))) return false;
            Take(a, ca); if (cb > 0) Take(b, cb);
            _bandages[(int)tier]++;
            RecordExperience(CraftSkill.FirstAid, CraftingRules.ExperienceFromEffectiveAmount(ca + cb));
            return true;
        }

        public bool CraftReviveCloth()
        {
            if (!Has(MaterialKind.Nachtbluete, 1) || !Has(MaterialKind.Glutstein, 1)) return false;
            Take(MaterialKind.Nachtbluete, 1); Take(MaterialKind.Glutstein, 1);
            ReviveClothCount++;
            RecordExperience(CraftSkill.FirstAid, CraftingRules.ExperienceFromEffectiveAmount(20));
            return true;
        }

        /// <summary>First-Aid level required to even attempt the holy revive cloth.</summary>
        public const int HolyReviveClothLevel = 85;
        /// <summary>Attempt cost: extreme, rare resources; consumed whether or not the attempt succeeds.</summary>
        public const int HolyRunenerz = 8;
        public const int HolyGlutstein = 6;
        public const int HolyNachtbluete = 6;
        public const int HolyDornbeere = 4;

        /// <summary>Attempt the holy revive cloth: needs First-Aid 85+, huge rare resources and a level-based roll.
        /// The materials are spent either way; only a successful attempt yields the cloth.</summary>
        public bool CraftHolyReviveCloth(ulong seed)
        {
            if (Level(CraftSkill.FirstAid) < HolyReviveClothLevel) return false;
            if (!Has(MaterialKind.Runenerz, HolyRunenerz) || !Has(MaterialKind.Glutstein, HolyGlutstein) ||
                !Has(MaterialKind.Nachtbluete, HolyNachtbluete) || !Has(MaterialKind.Dornbeere, HolyDornbeere)) return false;
            Take(MaterialKind.Runenerz, HolyRunenerz); Take(MaterialKind.Glutstein, HolyGlutstein);
            Take(MaterialKind.Nachtbluete, HolyNachtbluete); Take(MaterialKind.Dornbeere, HolyDornbeere);
            RecordExperience(CraftSkill.FirstAid, CraftingRules.ExperienceFromEffectiveAmount(30));
            if (!CraftingRules.HolyReviveSucceeds(Level(CraftSkill.FirstAid), seed)) return false;
            ReviveClothCount++;
            return true;
        }

        /// <summary>Use the revive cloth once; afterwards it is gone and cannot revive again.</summary>
        public bool ConsumeReviveCloth()
        {
            if (ReviveClothCount <= 0) return false;
            ReviveClothCount--;
            return true;
        }

        /// <summary>
        /// How many units of a good the pack holds that the village takes; zero for everything the player never
        /// carries. One ash-iron ore counts as one unit of metal.
        /// </summary>
        public int VillageGiftCount(VillageGood good)
        {
            switch (good)
            {
                case VillageGood.Wood: return MaterialCount(MaterialKind.Holz);
                case VillageGood.ThornBerry: return MaterialCount(MaterialKind.Dornbeere);
                case VillageGood.Metal: return MaterialCount(MaterialKind.Ascheisen);
                case VillageGood.Herb: return MaterialCount(MaterialKind.Ashenflieder);
                case VillageGood.WoodFrame: return WoodenFrameCount;
                case VillageGood.Bow: return BowCount;
                default: return 0;
            }
        }

        /// <summary>
        /// Take goods out of the pack for the village commons. Fails without any change when the pack holds too
        /// little or the good is not one the player carries. One ash-iron ore counts as one unit of metal.
        /// </summary>
        internal bool TakeForVillage(VillageGood good, int count)
        {
            if (count <= 0) return false;
            switch (good)
            {
                case VillageGood.Wood: if (!Has(MaterialKind.Holz, count)) return false; Take(MaterialKind.Holz, count); return true;
                case VillageGood.ThornBerry: if (!Has(MaterialKind.Dornbeere, count)) return false; Take(MaterialKind.Dornbeere, count); return true;
                case VillageGood.Metal: if (!Has(MaterialKind.Ascheisen, count)) return false; Take(MaterialKind.Ascheisen, count); return true;
                case VillageGood.Herb: if (!Has(MaterialKind.Ashenflieder, count)) return false; Take(MaterialKind.Ashenflieder, count); return true;
                case VillageGood.WoodFrame: if (WoodenFrameCount < count) return false; WoodenFrameCount -= count; return true;
                case VillageGood.Bow: if (BowCount < count) return false; BowCount -= count; return true;
                default: return false;
            }
        }

        public bool CraftWoodenFrame()
        {
            if (!Has(MaterialKind.Holz, 2)) return false;
            Take(MaterialKind.Holz, 2); WoodenFrameCount++;
            RecordExperience(CraftSkill.Carpentry, CraftingRules.ExperienceFromEffectiveAmount(4));
            return true;
        }

        public bool CraftBow()
        {
            if (WoodenFrameCount < 1 || !Has(MaterialKind.Dornbeere, 1)) return false;
            WoodenFrameCount--; Take(MaterialKind.Dornbeere, 1); BowCount++;
            RecordExperience(CraftSkill.Carpentry, CraftingRules.ExperienceFromEffectiveAmount(10));
            return true;
        }

        public bool ImproveWeapon()
        {
            if (Owner == null || !Has(MaterialKind.Ascheisen, 2)) return false;
            Take(MaterialKind.Ascheisen, 2);
            Owner.AddCraftedWeaponPower(17);
            RecordExperience(CraftSkill.Smithing, CraftingRules.ExperienceFromEffectiveAmount(17));
            return true;
        }

        public bool ReinforceWeapon()
        {
            if (Owner == null || !Has(MaterialKind.Grausilber, 1) || !Has(MaterialKind.Glutstein, 1)) return false;
            Take(MaterialKind.Grausilber, 1); Take(MaterialKind.Glutstein, 1);
            Owner.AddCraftedWeaponPower(34);
            RecordExperience(CraftSkill.Smithing, CraftingRules.ExperienceFromEffectiveAmount(34));
            return true;
        }

        public bool CraftAffixRune(WeaponAffix affix)
        {
            if (AffixRuneCount >= _runes.Length || !Has(MaterialKind.Runenerz, 2) || !Has(MaterialKind.Grausilber, 1)) return false;
            Take(MaterialKind.Runenerz, 2); Take(MaterialKind.Grausilber, 1);
            _runes[AffixRuneCount] = affix;
            AffixRuneCount++;
            RecordExperience(CraftSkill.Smithing, CraftingRules.ExperienceFromEffectiveAmount(15));
            return true;
        }

        // ---- #277 step 2: the flask materials from the owner table (Bernstein from woodcutting, Raustein from mining as a
        // side product, Hartfell from the Hartfell bushes near the slate town). Counts are working values of the issue. ----

        /// <summary>Raustein is a mining side product; grinding it yields its shards for the flask's second upgrade.</summary>
        public bool CrushRaustein()
        {
            if (!Has(MaterialKind.Raustein, 1)) return false;
            Take(MaterialKind.Raustein, 1);
            AddMaterial(MaterialKind.RausteinScherben, CraftingRules.ShardsPerRaustein);
            RecordExperience(CraftSkill.Mining, CraftingRules.ExperienceFromEffectiveAmount(CraftingRules.ShardsPerRaustein));
            return true;
        }

        /// <summary>Hartfell fibres woven into one Hartfellleinen (the owner's Hartfellsträucher).</summary>
        public bool WeaveHartfellLinen()
        {
            if (!Has(MaterialKind.Hartfell, CraftingRules.HartfellPerLinen)) return false;
            Take(MaterialKind.Hartfell, CraftingRules.HartfellPerLinen);
            AddMaterial(MaterialKind.Hartfellleinen, 1);
            RecordExperience(CraftSkill.Herbalism, CraftingRules.ExperienceFromEffectiveAmount(CraftingRules.HartfellPerLinen));
            return true;
        }

        /// <summary>The linen becomes the wrapper of the flask's third upgrade.</summary>
        public bool SewFlaskWrapper()
        {
            if (!Has(MaterialKind.Hartfellleinen, CraftingRules.LinenPerWrapper)) return false;
            Take(MaterialKind.Hartfellleinen, CraftingRules.LinenPerWrapper);
            AddMaterial(MaterialKind.HartfellUmmantelung, 1);
            RecordExperience(CraftSkill.FirstAid, CraftingRules.ExperienceFromEffectiveAmount(4));
            return true;
        }

        /// <summary>The materials of the next flask level are in the pack; false at the last level.</summary>
        public bool CanUpgradeFlask
        {
            get
            {
                int level = FlaskLevel;
                if (level >= HealingFlask.MaxLevel) return false;
                HealingFlask.UpgradeCost(level, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
                return Has(a, ca) && (cb == 0 || Has(b, cb));
            }
        }

        /// <summary>
        /// #277 step 4: the one way to raise the flask. Spends exactly the next level's materials and writes the flask
        /// section through the owner; refused without any change when materials are missing or the flask is at level 3.
        /// </summary>
        public bool TryUpgradeFlask()
        {
            if (Owner == null) return false;
            int level = FlaskLevel;
            if (level >= HealingFlask.MaxLevel) return false;
            HealingFlask.UpgradeCost(level, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
            if (!Has(a, ca) || (cb > 0 && !Has(b, cb))) return false;
            Take(a, ca); if (cb > 0) Take(b, cb);
            Owner.SetFlaskLevel(level + 1);
            return true;
        }

        public WeaponAffix RuneAt(int index) { return index >= 0 && index < AffixRuneCount && index < _runes.Length ? _runes[index] : WeaponAffix.Power; }

        /// <summary>Advance running buffs one 100-ms tick; called exactly once per simulation step.</summary>
        internal void AdvanceTick()
        {
            if (ActiveWardTicks > 0) ActiveWardTicks--;
            if (ActiveMightTicks > 0) ActiveMightTicks--;
            if (ActiveRegenTicks > 0) { ActiveRegenTicks--; if (ActiveRegenTicks == 0) RegenPerTick = 0; }
        }
        public bool HasProgress
        {
            get
            {
                foreach (long xp in _experience) if (xp > 0) return true;
                foreach (int m in _materials) if (m > 0) return true;
                foreach (int p in _potions) if (p > 0) return true;
                foreach (int b in _bandages) if (b > 0) return true;
                return ReviveClothCount > 0 || WoodenFrameCount > 0 || BowCount > 0 || AffixRuneCount > 0 ||
                    ActiveWardTicks > 0 || ActiveMightTicks > 0 || ActiveRegenTicks > 0;
            }
        }

        internal string Token()
        {
            // Keep the version-1 layout until a v2-only value exists, so shipped #75 saves round-trip byte-for-byte;
            // version 3 adds the #277 flask materials at the end of the material run.
            bool v2 = _materials[(int)MaterialKind.Honig] != 0 || ActiveRegenTicks != 0 || RegenPerTick != 0;
            if (!v2)
            {
                for (int t = 0; t < CraftingRules.TierCount; t++)
                    if (_potions[(int)PotionType.Regen * CraftingRules.TierCount + t] != 0) v2 = true;
            }
            bool v3 = false;
            for (int i = CraftingRules.MaterialsBeforeFlask; i < CraftingRules.MaterialCount; i++)
                if (_materials[i] != 0) v3 = true;
            // Version 3 keeps the version-2 layout and appends only the flask materials.
            v2 |= v3;
            var b = new StringBuilder(v3 ? "3" : v2 ? "2" : "1");
            foreach (long xp in _experience) b.Append(',').Append(xp.ToString(CultureInfo.InvariantCulture));
            int materialCount = v3 ? CraftingRules.MaterialCount : v2 ? CraftingRules.MaterialsBeforeFlask : 11;
            for (int i = 0; i < materialCount; i++) b.Append(',').Append(_materials[i].ToString(CultureInfo.InvariantCulture));
            int potionCount = v2 ? CraftingRules.PotionTypeCount : 3;
            for (int i = 0; i < potionCount * CraftingRules.TierCount; i++) b.Append(',').Append(_potions[i].ToString(CultureInfo.InvariantCulture));
            foreach (int x in _bandages) b.Append(',').Append(x.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(ReviveClothCount.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(WoodenFrameCount.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(BowCount.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(AffixRuneCount.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(ActiveWardTicks.ToString(CultureInfo.InvariantCulture));
            b.Append(',').Append(ActiveMightTicks.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < _runes.Length; i++) b.Append(',').Append(((int)_runes[i]).ToString(CultureInfo.InvariantCulture));
            if (v3 || v2) { b.Append(',').Append(ActiveRegenTicks.ToString(CultureInfo.InvariantCulture)); b.Append(',').Append(RegenPerTick.ToString(CultureInfo.InvariantCulture)); }
            return b.ToString();
        }

        private static bool Canonical(string text, long max, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 12 || (text.Length > 1 && text[0] == '0')) return false;
            foreach (char c in text) if (c < '0' || c > '9') return false;
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= max;
        }

        internal static bool TryRead(string token, out CraftingState state)
        {
            state = null;
            if (string.IsNullOrEmpty(token)) return false;
            string[] f = token.Split(',');
            // Version 1 is the shipped #75 form (11 materials, 3 potion types); version 2 adds honey and the regen potion;
            // version 3 (#277) adds Bernstein, Raustein, its shards, Hartfell, Hartfellleinen and the wrapper.
            int materials = f[0] == "1" ? 11 : f[0] == "2" ? CraftingRules.MaterialsBeforeFlask : CraftingRules.MaterialCount;
            int potions = f[0] == "1" ? 3 : CraftingRules.PotionTypeCount;
            if (f[0] != "1" && f[0] != "2" && f[0] != "3") return false;
            int expected = 1 + CraftingRules.SkillCount + materials + potions * CraftingRules.TierCount +
                CraftingRules.TierCount + 6 + 8 + (f[0] != "1" ? 2 : 0);
            if (f.Length != expected) return false;
            var s = new CraftingState();
            int i = 1;
            for (int k = 0; k < CraftingRules.SkillCount; k++, i++) if (!Canonical(f[i], WeaponMasteryRules.MaxExperience, out s._experience[k])) return false;
            for (int k = 0; k < materials; k++, i++) if (!Canonical(f[i], int.MaxValue, out long m)) return false; else s._materials[k] = (int)m;
            for (int k = 0; k < potions * CraftingRules.TierCount; k++, i++) if (!Canonical(f[i], int.MaxValue, out long p)) return false; else s._potions[k] = (int)p;
            for (int k = 0; k < CraftingRules.TierCount; k++, i++) if (!Canonical(f[i], int.MaxValue, out long bn)) return false; else s._bandages[k] = (int)bn;
            if (!Canonical(f[i++], int.MaxValue, out long rv)) return false; s.ReviveClothCount = (int)rv;
            if (!Canonical(f[i++], int.MaxValue, out long wf)) return false; s.WoodenFrameCount = (int)wf;
            if (!Canonical(f[i++], int.MaxValue, out long bw)) return false; s.BowCount = (int)bw;
            if (!Canonical(f[i++], int.MaxValue, out long ar)) return false; s.AffixRuneCount = (int)ar;
            if (!Canonical(f[i++], int.MaxValue, out long wd)) return false; s.ActiveWardTicks = (int)wd;
            if (!Canonical(f[i++], int.MaxValue, out long mt)) return false; s.ActiveMightTicks = (int)mt;
            for (int k = 0; k < 8; k++, i++) if (!Canonical(f[i], 3, out long a)) return false; else s._runes[k] = (WeaponAffix)(int)a;
            if (f[0] != "1")
            {
                if (!Canonical(f[i++], int.MaxValue, out long rg)) return false; s.ActiveRegenTicks = (int)rg;
                if (!Canonical(f[i++], int.MaxValue, out long rp)) return false; s.RegenPerTick = (int)rp;
            }
            state = s;
            return true;
        }
    }

    public sealed partial class CharacterProgression
    {
        private CraftingState _crafting = new CraftingState();
        /// <summary>Gathering/crafting state; the owner is bound lazily so smithing can raise weapon power.</summary>
        public CraftingState Crafting { get { _crafting.Owner = this; return _crafting; } }
        private const string CraftSectionName = "crafting";

        /// <summary>Raise the persisted weapon power from a smithing recipe without minting a loot receipt.</summary>
        internal void AddCraftedWeaponPower(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            WeaponBonus = amount > int.MaxValue - WeaponBonus ? int.MaxValue : WeaponBonus + amount;
        }

        private void SyncCraftSection()
        {
            if (Crafting.HasProgress) SetSection(CraftSectionName, Crafting.Token());
            else _sections.Remove(CraftSectionName);
        }

        private bool RestoreCraftSection()
        {
            string token;
            if (_sections.TryGetValue(CraftSectionName, out token))
            {
                if (!CraftingState.TryRead(token, out var state)) return false;
                state.Owner = this;
                _crafting = state;
            }
            return true;
        }
    }
}
