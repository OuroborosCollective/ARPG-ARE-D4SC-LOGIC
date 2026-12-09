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
        /// Test hook until the upgrades exist (#277, later steps): sets the level, and level 0 removes the section. It does not
        /// check the charges, so a test can also rebuild a pack as it was written before the flask.
        /// </summary>
        internal void SetFlaskLevel(int level)
        {
            if (level < 0 || level > HealingFlask.MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            if (level == 0) _sections.Remove(HealingFlask.Section);
            else SetSection(HealingFlask.Section, HealingFlask.Token(level));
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
            return Progression.Crafting.RefillFlaskAtRest();
        }
    }
}
