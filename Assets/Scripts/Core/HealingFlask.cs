using System;
using System.Globalization;

namespace AreArpg.Core
{
    /// <summary>
    /// The soulslike healing flask (#277 step 1, owner decisions 2026-12-08). Every heal potion lives in the flask: the
    /// heal-potion counts of <see cref="CraftingState"/> are its charges, by tier; there is no second store. The flask holds
    /// 1 / 2 / 4 / 6 charges at level 0 to 3, and a new hero sets out with one. At a rest point the empty slots fill for free
    /// with Medium charges (Wolfram: the full flask heals a third of a new hero's health at level 0); on the road a brewed heal
    /// potion or Serach's oil fills an empty slot, never beyond the capacity, and charges already in the flask keep their tier.
    /// Drinking is unchanged: the highest tier first, one charge, used up on the effect tick. Ward, Might and Regen stay
    /// unlimited. The level is saved in its own section, written only from level 1 on (the upgrades with materials follow).
    /// </summary>
    public static class HealingFlask
    {
        public const string Contract = "AshenCrypt.Crafting.HealingFlask.v1";
        /// <summary>"1,L": token version 1 and the level 1..3. Absent at level 0, so every existing save stays byte-identical.</summary>
        public const string Section = "flask";
        public const int MaxLevel = 3;
        /// <summary>The tier a rest point fills an empty slot with: 400 health.</summary>
        public const PotionTier RestTier = PotionTier.Medium;
        private static readonly int[] Capacities = { 1, 2, 4, 6 };

        /// <summary>How many heal charges, of all tiers together, the flask of a level holds.</summary>
        public static int Capacity(int level)
        {
            if (level < 0 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return Capacities[level];
        }

        internal static string Token(int level) => "1," + level.ToString(CultureInfo.InvariantCulture);

        /// <summary>Only the canonical tokens of levels 1..3; level 0 is never written.</summary>
        internal static bool TryReadLevel(string token, out int level)
        {
            for (level = 1; level <= MaxLevel; level++) if (token == Token(level)) return true;
            level = 0;
            return false;
        }

        // Neutral UI words (no lore).
        public const string FullLabel = "Flasche voll";
        public const string EmptyLabel = "Die Flasche ist leer.";
        public static string ChargesLabel(int charges, int capacity) =>
            "Flasche " + charges.ToString(CultureInfo.InvariantCulture) + "/" + capacity.ToString(CultureInfo.InvariantCulture);
        public static string RefilledLabel(int charges, int capacity) => ChargesLabel(charges, capacity) + " – aufgefüllt.";

        // ---- #277 step 4: the upgrade at the checkpoint (owner material path 2026-12-08; working counts of the issue) ----
        public const int FirstBernstein = 3, SecondBernstein = 4, SecondShards = 6, WrapperCount = 1;
        /// <summary>Neutral label of the upgrade interaction; the runtime translates it.</summary>
        public const string UpgradeLabel = "Flasche verbessern";
        public const string MaxLevelLabel = "Die Flasche ist ausgebaut.";

        /// <summary>
        /// What raising the flask from <paramref name="fromLevel"/> to the next level consumes (second entry count 0 = none):
        /// 1 Bernstein; 4 Bernstein and 6 Raustein shards; 1 Hartfellleinen wrapper. Wolfram 2026-12-23: the level thresholds
        /// of the side finds (Woodcutting 10, Mining 20, Herbalism 30) set the time (0.96 / 3.73 / 11.14 h), the materials add
        /// only about eight minutes in total, so the upgrade asks the hero to practise the trades, not to grind drops.
        /// </summary>
        public static void UpgradeCost(int fromLevel, out MaterialKind first, out int firstCount, out MaterialKind second, out int secondCount)
        {
            switch (fromLevel)
            {
                case 0: first = MaterialKind.Bernstein; firstCount = FirstBernstein; second = MaterialKind.Bernstein; secondCount = 0; break;
                case 1: first = MaterialKind.Bernstein; firstCount = SecondBernstein; second = MaterialKind.RausteinScherben; secondCount = SecondShards; break;
                case 2: first = MaterialKind.HartfellUmmantelung; firstCount = WrapperCount; second = MaterialKind.Bernstein; secondCount = 0; break;
                default: throw new ArgumentOutOfRangeException(nameof(fromLevel));
            }
        }

        /// <summary>Neutral name of a material for the "missing" list; the runtime may translate it.</summary>
        public static string MaterialName(MaterialKind kind)
        {
            switch (kind)
            {
                // Review 2026-12-24 (#277): the Wildwood Herbalism spots yield this herb; its enum spelling has no English
                // table line, the neutral name "Aschenflieder" does ("Ash lilac").
                case MaterialKind.Ashenflieder: return "Aschenflieder";
                case MaterialKind.Bernstein: return "Bernstein";
                case MaterialKind.Raustein: return "Raustein";
                case MaterialKind.RausteinScherben: return "Raustein-Scherben";
                case MaterialKind.Hartfell: return "Hartfell";
                case MaterialKind.Hartfellleinen: return "Hartfellleinen";
                case MaterialKind.HartfellUmmantelung: return "Hartfellleinen-Ummantelung";
                default: return kind.ToString();
            }
        }
        public static string ExcessReturnedLabel(int potions)
        {
            CraftingRules.PotionRecipe(PotionType.Heal, out _, out int first, out _, out int second);
            return "Flasche voll: " + potions.ToString(CultureInfo.InvariantCulture) + " überzählige Heiltränke wieder zu Zutaten (je " +
                first.ToString(CultureInfo.InvariantCulture) + " Aschenflieder, " + second.ToString(CultureInfo.InvariantCulture) + " Glutklee).";
        }
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>The flask's level 0..3, read from its section; without the section it is the start flask.</summary>
        public int FlaskLevel => TryGetSection(HealingFlask.Section, out string token) && HealingFlask.TryReadLevel(token, out int level) ? level : 0;

        /// <summary>
        /// Sets the level, and level 0 removes the section. The game's only caller is <see cref="CraftingState.TryUpgradeFlask"/>
        /// (#277 step 4); tests also rebuild packs with it. It does not check the charges, so a test can also rebuild a pack as
        /// it was written before the flask.
        /// </summary>
        internal void SetFlaskLevel(int level)
        {
            if (level < 0 || level > HealingFlask.MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            if (level == 0) _sections.Remove(HealingFlask.Section);
            else
            {
                // The crafting section first, as a load writes it: the round trip of a save compares byte for byte.
                SyncCraftSection();
                SetSection(HealingFlask.Section, HealingFlask.Token(level));
            }
        }

        /// <summary>Enters the world hash only while the section exists.</summary>
        internal ulong? FlaskHash => TryGetSection(HealingFlask.Section, out string value) ? HashText(value) : (ulong?)null;

        /// <summary>
        /// Runs on every load of a section container, after the crafting section. A present section holds a canonical level
        /// and no more heal potions than that flask. Without it the flask is the start flask; a save from before #277 may carry
        /// more: it stays exactly as written (the chain ends in a byte round trip) and the first simulation step converts the
        /// excess.
        /// </summary>
        private bool RestoreFlaskSection()
        {
            var crafting = Crafting;
            if (!TryGetSection(HealingFlask.Section, out string token))
            {
                crafting.FlaskExcessPending = crafting.FlaskCharges > HealingFlask.Capacity(0);
                return true;
            }
            return HealingFlask.TryReadLevel(token, out int level) && crafting.FlaskCharges <= HealingFlask.Capacity(level);
        }

        /// <summary>A new game of the entry profile: the hero sets out rested, with one heal charge in his flask.</summary>
        public static CharacterProgression NewEntryGame()
        {
            var progress = CreateEntryProfile();
            progress.Crafting.RefillFlaskAtRest();
            return progress;
        }
    }

    public sealed partial class ArenaSimulation
    {
        /// <summary>
        /// Heal potions above the flask's capacity that the last <see cref="Step"/> gave back as their recipe's herbs (a save
        /// from before #277, once, on the first step after loading); presentation only.
        /// </summary>
        public int FlaskExcessConverted { get; private set; }

        /// <summary>
        /// The rest point (#277): the restart at the region's checkpoint after a defeat (or the explicit restart). The hero
        /// stands up there with full health, as before, and the flask's empty slots fill with Medium charges for free. Returns
        /// how many charges were filled.
        /// </summary>
        public int RestAtCheckpoint()
        {
            // Rest can also revive an ordinary enemy in the same live simulation and object instance.
            // Explicit input belongs to the pre-rest encounter; historical free actions retain their behavior.
            unchecked { _combatInputRestEpoch++; }
            if (CommittedTargetId.HasValue) EndAction();
            if (InJourney) RestartJourneyPlayer();
            else
            {
                RestartBorderlandPlayer();
                Progression.Road.RestartPlayer();
                Progression.Investigation.RestartPlayer();
                Progression.Woodland.RestartPlayer();
                PrepareVillagePlayerRestart();
                // The non-journey restart paths only clear their saved poses; the current simulation must stand up at the
                // same authored checkpoint as the next one. The journey path already places a safe arrival offset.
                if (TryGetCheckpointLanternAnchor(out long x, out long z))
                {
                    PlayerXmm = PrevPlayerXmm = x;
                    PlayerZmm = PrevPlayerZmm = z;
                }
            }
            PlayerHealth = MaxPlayerHealth;
            Resource = 100;
            Array.Clear(Cooldowns, 0, Cooldowns.Length);
            _directionXbp = _directionZbp = 0;
            // #277 step 3: the Wildwood's gathering spots come back at the same rest.
            return RefillFlaskAndGatherSpots();
        }
    }
}
