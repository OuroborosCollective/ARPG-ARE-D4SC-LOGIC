using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// #277 step 4: the healing flask is raised at the checkpoint lantern (the game's one rest point). Keyboard: E rests, U
    /// upgrades. Touch and mouse get buttons over the context area while the hero stands at the lantern, so the upgrade is
    /// reachable without a keyboard (mobile first). The Core decides: missing materials or level 3 change nothing.
    /// #277 step 2: the same buttons run the three material recipes (crush, weave, sew), shown only while the pack holds
    /// their input, so no material ever waits for a screen that does not exist.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private bool _pendingFlaskUpgrade;
        private int _pendingFlaskRecipe = -1;

        private bool CanShowLanternAtHand => _game != null && !_game.GameOver && _game.NearCheckpointLantern &&
            !_storageFault && _resourceLand == null;

        private static Rect LanternRestRect(ArenaHudLayout layout)
        {
            var action = layout.ContextActionRect;
            return new Rect(action.x, action.y - 70f, action.width, 42f);
        }

        private static Rect LanternUpgradeRect(ArenaHudLayout layout)
        {
            var action = layout.ContextActionRect;
            return new Rect(action.x, action.y - 118f, action.width, 42f);
        }

        /// <summary>Up to three recipe buttons share one row above the upgrade button.</summary>
        private static Rect LanternRecipeRect(ArenaHudLayout layout, int slot, int count)
        {
            var action = layout.ContextActionRect;
            float width = (action.width - 8f * (count - 1)) / count;
            return new Rect(action.x + slot * (width + 8f), action.y - 166f, width, 42f);
        }

        private static string MaterialCountText(MaterialKind kind, int count) =>
            UiText.T(HealingFlask.MaterialName(kind)) + " " + count;

        /// <summary>The next level's full cost, neutral names translated at draw time.</summary>
        internal static string FlaskUpgradeCostText(int level)
        {
            if (level >= HealingFlask.MaxLevel) return UiText.T(HealingFlask.MaxLevelLabel);
            HealingFlask.UpgradeCost(level, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
            return cb > 0 ? MaterialCountText(a, ca) + ", " + MaterialCountText(b, cb) : MaterialCountText(a, ca);
        }

        /// <summary>What the pack still lacks for the next level; empty when the upgrade is ready.</summary>
        internal static string FlaskUpgradeMissingText(CraftingState crafting)
        {
            int level = crafting.FlaskLevel;
            if (level >= HealingFlask.MaxLevel) return UiText.T(HealingFlask.MaxLevelLabel);
            HealingFlask.UpgradeCost(level, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
            string missing = "";
            int lackA = ca - crafting.MaterialCount(a);
            if (lackA > 0) missing = MaterialCountText(a, lackA);
            int lackB = cb - crafting.MaterialCount(b);
            if (cb > 0 && lackB > 0) missing += (missing.Length > 0 ? ", " : "") + MaterialCountText(b, lackB);
            return missing;
        }

        private void DrawLanternUpgradeHud(ArenaHudLayout layout)
        {
            if (!CanShowLanternAtHand) return;
            bool touch = Application.isMobilePlatform;
            if (GUI.Button(LanternRestRect(layout), UiText.T(touch ? "An der Glockenlaterne rasten" : "An der Glockenlaterne rasten (E)")))
                _pendingLantern = true;
            var crafting = _game.Progression.Crafting;
            DrawFlaskRecipes(layout, crafting);
            if (crafting.FlaskLevel >= HealingFlask.MaxLevel)
            {
                GUI.Box(LanternUpgradeRect(layout), UiText.T(HealingFlask.MaxLevelLabel));
                return;
            }
            string missing = FlaskUpgradeMissingText(crafting);
            string label = UiText.T(HealingFlask.UpgradeLabel) + (touch ? "" : " (U)") + ": " + FlaskUpgradeCostText(crafting.FlaskLevel);
            if (missing.Length == 0 && GUI.Button(LanternUpgradeRect(layout), label)) _pendingFlaskUpgrade = true;
            else if (missing.Length > 0) GUI.Box(LanternUpgradeRect(layout), label + "\n" + UiText.T("Es fehlt:") + " " + missing);
        }

        /// <summary>Recipe labels of the three lantern recipes; a recipe without its input is not offered.</summary>
        private static bool FlaskRecipeOffered(CraftingState crafting, int recipe)
        {
            switch (recipe)
            {
                case 0: return crafting.MaterialCount(MaterialKind.Raustein) > 0;
                case 1: return crafting.MaterialCount(MaterialKind.Hartfell) > 0;
                case 2: return crafting.MaterialCount(MaterialKind.Hartfellleinen) > 0;
                default: return false;
            }
        }

        private static string FlaskRecipeLabel(CraftingState crafting, int recipe)
        {
            switch (recipe)
            {
                case 0:
                {
                    int count = crafting.MaterialCount(MaterialKind.Raustein);
                    return string.Format(UiText.T("Raustein zerschlagen\n{0} → {1} Scherben"), count, count * CraftingRules.ShardsPerRaustein);
                }
                case 1:
                    return string.Format(UiText.T("Hartfellleinen weben\n{0}/{1} Fasern"),
                        crafting.MaterialCount(MaterialKind.Hartfell), CraftingRules.HartfellPerLinen);
                default:
                    return UiText.T("Ummantelung nähen\n1 Leinen → 1 Ummantelung");
            }
        }

        private void DrawFlaskRecipes(ArenaHudLayout layout, CraftingState crafting)
        {
            int count = 0;
            for (int r = 0; r < 3; r++) if (FlaskRecipeOffered(crafting, r)) count++;
            if (count == 0) return;
            int slot = 0;
            for (int r = 0; r < 3; r++)
            {
                if (!FlaskRecipeOffered(crafting, r)) continue;
                int recipe = r;
                if (GUI.Button(LanternRecipeRect(layout, slot++, count), FlaskRecipeLabel(crafting, recipe))) _pendingFlaskRecipe = recipe;
            }
        }

        private void ProcessFlaskUpgrade()
        {
            _pendingFlaskUpgrade = false;
            if (!_game.NearCheckpointLantern) { SetMessage(() => UiText.T("Dafür musst du an der Glockenlaterne stehen.")); return; }
            var crafting = _game.Progression.Crafting;
            if (crafting.TryUpgradeFlask())
            {
                int level = crafting.FlaskLevel;
                SetMessage(() => string.Format(UiText.T("Flasche verbessert (Stufe {0}): {1}"), level,
                    UiText.T(HealingFlask.ChargesLabel(crafting.FlaskCharges, crafting.FlaskCapacity))));
                SaveCharacter();
            }
            else if (crafting.FlaskLevel >= HealingFlask.MaxLevel) SetMessage(() => UiText.T(HealingFlask.MaxLevelLabel));
            else SetMessage(() => UiText.T("Es fehlt:") + " " + FlaskUpgradeMissingText(crafting));
        }

        /// <summary>#277 step 2: the Core recipes, reachable from the lantern buttons.</summary>
        private void ProcessFlaskRecipe()
        {
            int recipe = _pendingFlaskRecipe;
            _pendingFlaskRecipe = -1;
            if (!_game.NearCheckpointLantern) { SetMessage(() => UiText.T("Dafür musst du an der Glockenlaterne stehen.")); return; }
            var crafting = _game.Progression.Crafting;
            bool done;
            System.Func<string> message;
            switch (recipe)
            {
                case 0:
                    done = crafting.CrushRaustein();
                    message = () => string.Format(UiText.T("Raustein zerschlagen: {0} Scherben"),
                        crafting.MaterialCount(MaterialKind.RausteinScherben));
                    break;
                case 1:
                    done = crafting.WeaveHartfellLinen();
                    message = () => string.Format(UiText.T("Hartfellleinen gewebt: {0}"), crafting.MaterialCount(MaterialKind.Hartfellleinen));
                    break;
                default:
                    done = crafting.SewFlaskWrapper();
                    message = () => string.Format(UiText.T("Ummantelung genäht: {0}"), crafting.MaterialCount(MaterialKind.HartfellUmmantelung));
                    break;
            }
            if (!done) message = () => UiText.T("Dafür fehlt es noch.");
            SetMessage(message);
            if (done) SaveCharacter();
        }
    }
}
