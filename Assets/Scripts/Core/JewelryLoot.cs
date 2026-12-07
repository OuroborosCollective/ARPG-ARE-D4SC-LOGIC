using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace AreArpg.Core
{
    public sealed class JewelryItem
    {
        public const int GenerationRevision = 1;
        // Save revision one depends on this exact order. New pools need a new save revision.
        private static readonly string[] Models =
        {
            "FCA_Necklace_Type1_Color1", "FCA_Necklace_Type1_Color2", "FCA_Necklace_Type1_Color3",
            "FCA_Pendant_Type1_Color1", "FCA_Pendant_Type1_Color2", "FCA_Pendant_Type1_Color3",
            "FCA_Ring_Type1_Shape1_Color1", "FCA_Ring_Type1_Shape1_Color2", "FCA_Ring_Type1_Shape1_Color3",
            "FCA_Ring_Type1_Shape2_Color1", "FCA_Ring_Type1_Shape2_Color2", "FCA_Ring_Type1_Shape2_Color3"
        };
        public static IReadOnlyList<string> ModelKeys { get; } = Array.AsReadOnly(Models);
        public BigInteger Ordinal { get; }
        public bool IsRing { get; }
        public string ModelKey { get; }
        public string Name { get; }
        public WeaponAffix Affix { get; }
        public int BonusBp { get; }
        internal ulong Seed { get; }

        private JewelryItem(ulong seed, BigInteger ordinal, DeterministicRng rng)
        {
            Seed = seed; Ordinal = ordinal;
            int model = (int)LootCatalog.Roll(rng, (uint)Models.Length);
            IsRing = model >= 6;
            ModelKey = Models[model];
            Name = (IsRing ? "Ring " : model < 3 ? "Halskette " : "Amulett ") +
                (model < 3 ? model + 1 : IsRing ? model - 5 : model - 2).ToString(CultureInfo.InvariantCulture);
            Affix = (WeaponAffix)LootCatalog.Roll(rng, 4);
            BonusBp = 50 + (int)LootCatalog.Roll(rng, 151);
        }

        internal static JewelryItem Roll(ulong seed, BigInteger ordinal)
        {
            ulong hash = LootCatalog.HashText("jewelry.v1:" + ordinal.ToString(CultureInfo.InvariantCulture));
            var rng = new DeterministicRng(seed ^ hash);
            return LootCatalog.Roll(rng, 10) == 0 ? new JewelryItem(seed, ordinal, rng) : null;
        }
    }

    public sealed partial class CharacterProgression
    {
        private const string JewelrySection = "jewelry.v1";
        private readonly SortedDictionary<BigInteger, JewelryItem> _jewelry = new SortedDictionary<BigInteger, JewelryItem>();
        private bool _jewelryDropsEnabled;
        public IReadOnlyCollection<JewelryItem> Jewelry => _jewelry.Values;
        public JewelryItem EquippedRing { get; private set; }
        public JewelryItem EquippedNecklace { get; private set; }

        public void EnableJewelryDrops() => _jewelryDropsEnabled = true;
        internal bool JewelryDropsEnabled => _jewelryDropsEnabled;
        internal bool AwardJewelry(ulong seed)
        {
            if (!_jewelryDropsEnabled || LootOrdinal <= 0 || _jewelry.ContainsKey(LootOrdinal)) return false;
            var item = JewelryItem.Roll(seed, LootOrdinal);
            if (item == null) return false;
            _jewelry.Add(item.Ordinal, item);
            return true;
        }

        public bool ToggleJewelry(BigInteger ordinal)
        {
            if (!_jewelry.TryGetValue(ordinal, out var item)) return false;
            var previous = item.IsRing ? EquippedRing : EquippedNecklace;
            if (item.IsRing) EquippedRing = EquippedRing == item ? null : item;
            else EquippedNecklace = EquippedNecklace == item ? null : item;
            // Wildwood derives its committed action duration from the equipped gear. A swap must not
            // make the current recovery tick impossible to load; keep the old slot until that action ends.
            if (WildwoodFight != null && WildwoodFight.Action == 1 &&
                WildwoodFight.ActionAge >= ResourceLandExpedition.HeroStrike(this).Total)
            {
                if (item.IsRing) EquippedRing = previous;
                else EquippedNecklace = previous;
                return false;
            }
            return true;
        }

        public int GearBonus(WeaponAffix affix) => Equipment.Bonus(affix) +
            JewelryBonus(EquippedRing, affix) + JewelryBonus(EquippedNecklace, affix);

        private static int JewelryBonus(JewelryItem item, WeaponAffix affix) =>
            item != null && item.Affix == affix ? item.BonusBp : 0;

        // The same pure token binds the inventory, both slots and every generation seed without writing a save.
        internal ulong JewelryStateHash => HashText(JewelryToken());

        private string JewelryToken()
        {
            var culture = CultureInfo.InvariantCulture;
            var b = new System.Text.StringBuilder((EquippedNecklace?.Ordinal ?? BigInteger.Zero).ToString(culture));
            b.Append(',').Append((EquippedRing?.Ordinal ?? BigInteger.Zero).ToString(culture));
            foreach (var row in _jewelry)
                b.Append(';').Append(row.Key.ToString(culture)).Append(',').Append(row.Value.Seed.ToString("X16", culture));
            return b.ToString();
        }

        private void SyncJewelrySection()
        {
            if (_jewelry.Count != 0) SetSection(JewelrySection, JewelryToken());
        }

        private bool RestoreJewelrySection()
        {
            if (!TryGetSection(JewelrySection, out string value)) return true;
            var culture = CultureInfo.InvariantCulture;
            var rows = value.Split(';');
            var slots = rows[0].Split(',');
            if (rows.Length < 2 || slots.Length != 2 ||
                !BigInteger.TryParse(slots[0], NumberStyles.None, culture, out var neck) ||
                !BigInteger.TryParse(slots[1], NumberStyles.None, culture, out var ring)) return false;
            BigInteger previous = 0;
            for (int i = 1; i < rows.Length; i++)
            {
                var parts = rows[i].Split(',');
                if (parts.Length != 2 || !BigInteger.TryParse(parts[0], NumberStyles.None, culture, out var ordinal) ||
                    ordinal <= previous || ordinal > LootOrdinal ||
                    !ulong.TryParse(parts[1], NumberStyles.HexNumber, culture, out var seed)) return false;
                var item = JewelryItem.Roll(seed, ordinal);
                if (item == null) return false;
                _jewelry.Add(ordinal, item);
                previous = ordinal;
            }
            if ((!neck.IsZero && (!_jewelry.TryGetValue(neck, out var necklace) || necklace.IsRing)) ||
                (!ring.IsZero && (!_jewelry.TryGetValue(ring, out var finger) || !finger.IsRing))) return false;
            if (!neck.IsZero) EquippedNecklace = _jewelry[neck];
            if (!ring.IsZero) EquippedRing = _jewelry[ring];
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private void MixJewelry(ref ulong hash)
        {
            // Preserve all historical empty/disabled worlds. The local capability affects future rewards,
            // but its presence is not a claim that private art or a deployment has been verified.
            if (!Progression.JewelryDropsEnabled && Progression.Jewelry.Count == 0) return;
            Mix(ref hash, 0x4A4557454C525931UL); // JEWELRY1
            Mix(ref hash, JewelryItem.GenerationRevision);
            Mix(ref hash, Progression.JewelryDropsEnabled ? 1UL : 0UL);
            Mix(ref hash, Progression.JewelryStateHash);
        }
    }
}
