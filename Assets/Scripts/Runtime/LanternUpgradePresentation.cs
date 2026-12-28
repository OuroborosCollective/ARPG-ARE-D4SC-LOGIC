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
            !_storageFault && !_hungerJournalOpen && _resourceLand == null;

        private static Rect LanternRestRect(ArenaHudLayout layout)
        {
            var action = layout.ContextActionRect;
            return new Rect(action.x, action.y - 44f, action.width, 42f);
        }

        private static Rect LanternUpgradeRect(ArenaHudLayout layout)
        {
            // The cost and missing-material lines can wrap to three lines.
            // Keep the 76-unit box between the recipe row and the rest button.
            var action = layout.ContextActionRect;
            const float width = 432f;
            float left = Mathf.Clamp(action.center.x - width * .5f,
                layout.QuestTrackerRect.xMax + 6f, layout.MinimapRect.xMin - 8f - width);
            return new Rect(left, action.y - 122f, width, 76f);
        }

        /// <summary>Up to three recipe buttons share one row above the upgrade button.</summary>
        private static Rect LanternRecipeRect(ArenaHudLayout layout, int slot, int count)
        {
            var action = layout.ContextActionRect;
            float width = (action.width - 8f * (count - 1)) / count;
            return new Rect(action.x + slot * (width + 8f), action.y - 166f, width, 42f);
        }

        /// <summary>Review #863: the lantern buttons and the gather button are drawn outside the static HUD, so a finger
        /// that slides over them must not orbit the camera.</summary>
        private bool BlocksActionHudCameraGesture(ArenaHudLayout layout, Vector2 point)
        {
            if (_courtTrackerExtension.Contains(point)) return true;
            if (ResourceLandShowsGatherHud && layout.ContextActionRect.Contains(point)) return true;
            if (!CanShowLanternAtHand) return false;
            var crafting = _game.Progression.Crafting;
            int count = 0;
            for (int r = 0; r < 3; r++) if (FlaskRecipeOffered(crafting, r)) count++;
            for (int slot = 0; slot < count; slot++) if (LanternRecipeRect(layout, slot, count).Contains(point)) return true;
            return LanternRestRect(layout).Contains(point) || LanternUpgradeRect(layout).Contains(point);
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
                    // One press crushes one Raustein, whatever the stock; the label states the press, not the stock.
                    return string.Format(UiText.T("Raustein zerschlagen\n1 → {0} Scherben"), CraftingRules.ShardsPerRaustein);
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
                // Review #863: translate the template, then fill in the numbers; "Flasche 1/2" is never a table key.
                SetMessage(() => string.Format(UiText.T("Flasche verbessert (Stufe {0}): {1}"), level,
                    string.Format(UiText.T("Flasche {0}/{1}"), crafting.FlaskCharges, crafting.FlaskCapacity)));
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
