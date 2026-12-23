using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// #277 step 4: the healing flask is raised at the checkpoint lantern (the game's one rest point). Keyboard: E rests, U
    /// upgrades. Touch and mouse get two buttons over the context area while the hero stands at the lantern, so the upgrade is
    /// reachable without a keyboard (mobile first). The Core decides: missing materials or level 3 change nothing.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private bool _pendingFlaskUpgrade;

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

        private void ProcessFlaskUpgrade()
        {
            _pendingFlaskUpgrade = false;
            if (!_game.NearCheckpointLantern) { SetMessage(() => UiText.T("Dafür musst du an der Glockenlaterne stehen.")); return; }
            var crafting = _game.Progression.Crafting;
            if (crafting.TryUpgradeFlask())
            {
                int level = crafting.FlaskLevel;
                SetMessage(() => string.Format(UiText.T("Flasche verbessert (Stufe {0}): {1}"), level,
                    UiText.T(HealingFlask.ChargesLabel(crafting.FlaskCapacity, crafting.FlaskCapacity))));
                SaveCharacter();
            }
            else if (crafting.FlaskLevel >= HealingFlask.MaxLevel) SetMessage(() => UiText.T(HealingFlask.MaxLevelLabel));
            else SetMessage(() => UiText.T("Es fehlt:") + " " + FlaskUpgradeMissingText(crafting));
        }
    }
}
