using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Combat v2 projection (issue #127): reads what one Core tick decided — landed strikes, a raised or hit guard, a
    /// dodge, a flask that took effect — and shows it. Nothing here changes the Core; it only follows its results.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        // The Core and replay keep catalogue names. Translate only the owned prefix at the HUD boundary.
        public static string PresentedSkillFeedback(SkillResult result, int slot, CharacterProgression progression)
        {
            string message = LocalizedSkillFeedback(result, slot, progression);
            if (UiText.English || string.IsNullOrEmpty(message) || (slot != 0 && slot != 1)) return message;
            string skill = SkillCatalog.Get(slot).DisplayName;
            if (!message.StartsWith(skill + ": ", System.StringComparison.Ordinal)) return message;
            return (slot == 0 ? "Schlag" : "Schwerer Schlag") + message.Substring(skill.Length);
        }

        /// <summary>Render the combat result already decided by the Core. Its message and numeric evidence remain intact.</summary>
        public static string LocalizedSkillFeedback(SkillResult result, int slot, CharacterProgression progression)
        {
            if (result == null || !UiText.English) return result?.Message;
            string message = result.Message ?? "";
            if (slot < 0 || slot >= SkillCatalog.Count) return UiText.Dialogue(message);
            string skill = SkillCatalog.Get(slot).DisplayName;
            if (!message.StartsWith(skill + ": ", System.StringComparison.Ordinal)) return UiText.Dialogue(message);
            string suffix = "";
            if (result.WeaponLevelUps > 0 && result.TrainedFamily.HasValue)
            {
                string mastery = WeaponMasteryRules.SkillName(result.TrainedFamily.Value);
                var level = progression.WeaponMastery.Level(result.TrainedFamily.Value);
                string canonicalSuffix = " · " + mastery + " Stufe " + level;
                if (message.EndsWith(canonicalSuffix, System.StringComparison.Ordinal))
                {
                    message = message.Substring(0, message.Length - canonicalSuffix.Length);
                    suffix = string.Format(UiText.T(" · {0} Stufe {1}"), UiText.T(mastery), level);
                }
            }
            string description = message.Substring(skill.Length);
            // The one named-target form comes from an immutable creature display name, not free-form replacement.
            const string against = ": gegen ";
            if (description.StartsWith(against, System.StringComparison.Ordinal) && description != ": gegen den Aschbeter")
                description = UiText.T(against) + UiText.T(description.Substring(against.Length));
            else description = UiText.T(description);
            return UiText.T(skill) + description + suffix;
        }

        public static string LocalizedHealFeedback(HealResult result)
        {
            if (result == null || !UiText.English) return result?.Message;
            string canonicalTarget = ArenaSimulation.HealTargetName(result.Target, result.TargetIndex);
            string target = result.Target == HealTargetKind.Patient
                ? string.Format(UiText.T("Verletzte im Bett {0}"), result.TargetIndex + 1)
                : UiText.T(canonicalTarget);
            string amount = result.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (result.Message == "Wundschluss: " + canonicalTarget)
                return string.Format(UiText.T("Wundschluss: {0}"), target);
            if (result.Message == "Wundschluss: +" + amount + " für " + canonicalTarget)
                return string.Format(UiText.T("Wundschluss: +{0} für {1}"), amount, target);
            return UiText.Dialogue(result.Message);
        }

        private void PresentCombatTick(int healthBefore, int potionsBefore, int blockedBefore, bool guardBefore)
        {
            foreach (var impact in _game.Impacts)
            {
                _atmosphere.Impact(impact, _game);
                PresentImpact(impact, impact.Slot);
                SetMessage(() => PresentedSkillFeedback(impact, impact.Slot, _game.Progression));
                // The practice rank grows on the impact tick; a rank gained without a kill is saved too.
                bool learned = impact.Slot >= 0 && impact.Slot < _practiceBefore.Length &&
                    _game.Progression.PracticeLevel(impact.Slot) > _practiceBefore[impact.Slot];
                if (learned) AppendMessage(() => UiText.T(" / Durch Uebung gewachsen: Rang ") + _game.Progression.PracticeLevel(impact.Slot));
                if (impact.Kills > 0 || impact.WeaponLevelUps > 0 || learned) SaveCharacter();
            }
            if (_game.Progression.Crafting.PotionCount(PotionType.Heal) < potionsBefore)
            {
                SetMessage(() => UiText.T("Heiltrank getrunken: +") + Mathf.Max(0, _game.PlayerHealth - healthBefore) + UiText.T(" Lebenspunkte."));
                PresentFlask();
                SaveCharacter(); // the flask is gone for good; the save must know
            }
            if (_game.GuardRaised && !guardBefore) PresentGuardRaised();
            if (_game.BlockedAttacks > blockedBefore) PresentBlock();
            foreach (var heal in _game.Heals)
            {
                SetMessage(() => LocalizedHealFeedback(heal));
                if (heal.Amount > 0) PresentHeal(heal);
                // Practice and closed wounds are kept; a landed heal is saved at once like a drunk flask.
                if (heal.Amount > 0) SaveCharacter();
            }
        }

        /// <summary>Wundschluss starts: the hero gathers the spell, a faint light marks whom it is for.</summary>
        private void PresentCastStart(HealResult cast)
        {
            if (!_entryProfile || _hero == null) return;
            EnsureCombatEffects();
            if (_guardShimmer != null)
            {
                _guardShimmer.transform.position = CombatFxPoint(_hero.position + Vector3.up * 1.4f);
                _guardShimmer.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 4 : 12);
                if (cast.Target != HealTargetKind.Self)
                {
                    _guardShimmer.transform.position = CombatFxPoint(new Vector3(cast.TargetXmm / 1000f, .9f, cast.TargetZmm / 1000f));
                    _guardShimmer.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 3 : 8);
                }
            }
        }

        /// <summary>Wundschluss lands: light gathers on the healed body.</summary>
        private void PresentHeal(HealResult heal)
        {
            if (!_entryProfile) return;
            EnsureCombatEffects();
            if (_guardShimmer == null) return;
            Vector3 at = heal.Target == HealTargetKind.Self && _hero != null ? _hero.position : new Vector3(heal.TargetXmm / 1000f, 0f, heal.TargetZmm / 1000f);
            _guardShimmer.transform.position = CombatFxPoint(at + Vector3.up * 1.1f);
            _guardShimmer.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 10 : 30);
        }

        private void PresentGuardRaised()
        {
            if (!_entryProfile || _hero == null) return;
            _heroActions.Enqueue("Guard");
            PumpHeroActions();
        }

        private void PresentBlock()
        {
            if (!_entryProfile || _hero == null) return;
            EnsureCombatEffects();
            if (_guardShimmer != null)
            {
                _guardShimmer.transform.position = CombatFxPoint(_hero.position + Vector3.up * .9f);
                _guardShimmer.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 8 : 24);
            }
            Transform guard = _shieldVisual != null ? _shieldVisual : _weaponHost;
            if (guard != null) ShowContact(guard, null, false, true);
            if (_cameraRig != null) _cameraRig.Shake(.04f, .12f);
        }

        /// <summary>A dodge without a direction is the Core's step back and shows the armor's backstep (#326).</summary>
        private void PresentDodge(bool backstep)
        {
            if (!_entryProfile || _hero == null) return;
            // Latch the accepted world direction before steering can change on a later tick.
            string direction = backstep ? "backstep" :
                HcapHeroProjection.RelativeDodge(_moveWorldX, _moveWorldZ, _game.FacingXbp, _game.FacingZbp);
            var axis = new Vector3(_game.FacingXbp, 0, _game.FacingZbp);
            var facing = axis.sqrMagnitude > 0 ? Quaternion.LookRotation(axis) : _hero.rotation;
            foreach (var rig in _heroMeleeAnimations)
                HcapHeroProjection.Bind(rig)?.AcceptDodge(_game.ActionSequence, direction, _hero, facing);
            EnsureCombatEffects();
            if (_shockwave != null)
            {
                var shape = _shockwave.shape; shape.radius = .6f;
                _shockwave.transform.position = CombatFxPoint(_hero.position + Vector3.up * .1f);
                _shockwave.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 4 : 12);
            }
        }

        private void PresentFlask()
        {
            if (!_entryProfile || _hero == null) return;
            EnsureCombatEffects();
            if (_guardShimmer != null)
            {
                _guardShimmer.transform.position = CombatFxPoint(_hero.position + Vector3.up * 1.1f);
                _guardShimmer.Emit(_atmosphere != null && _atmosphere.ReducedEffects ? 10 : 30);
            }
        }
    }
}
