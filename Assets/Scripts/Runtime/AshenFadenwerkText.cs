using System;
using System.Security.Cryptography;
using System.Text;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Build-included, explicitly published presentation. Contains no quest progress or rewards.</summary>
    public sealed class AshenFadenwerkText : ScriptableObject
    {
        public const string ResourceName="AshenFadenwerkText";
        public string contract=AuthoredHungerBinding.Contract;
        public string title;
        public string[] objectives;
        public string[] labels;
        public string[] responses;
        public string sourceHash;
        // Additional read-only journal authoring; original Hunger.v1 hash is unchanged.
        public string[] chronicleKeys;
        public string[] chronicleTexts;
        public string chronicleSourceHash;

        public const string NordwechselQuestId = "ashen.nordwechsel";
        public string[] nordwechselObjectives;
        public string nordwechselSourceHash;

        public string[] serachKeys;
        public string[] serachTexts;
        /// <summary>The quest's objective texts in the order of AuthoredSerachBinding.ObjectiveIds.</summary>
        public string[] serachObjectives;
        public string serachSourceHash;

        public string SerachContentHash()
        {
            if (serachKeys == null || serachTexts == null || serachObjectives == null || serachKeys.Length != serachTexts.Length) return "";
            var b = new StringBuilder();
            Action<string> add = s => { s = s ?? ""; b.Append(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(s); };
            add(AuthoredSerachBinding.Contract);
            for (int i = 0; i < serachKeys.Length; i++) { add(serachKeys[i]); add(serachTexts[i]); }
            foreach (string objective in serachObjectives) add(objective);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-", "").ToLowerInvariant();
        }
        public bool SerachValid
        {
            get
            {
                var required = AuthoredSerachBinding.Keys;
                if (serachKeys == null || serachTexts == null || serachKeys.Length != required.Length || !ValidTexts(serachTexts, required.Length) ||
                    !ValidTexts(serachObjectives, AuthoredSerachBinding.ObjectiveIds.Length)) return false;
                for (int i = 0; i < required.Length; i++) if (serachKeys[i] != required[i]) return false;
                return !string.IsNullOrEmpty(serachSourceHash) && serachSourceHash == SerachContentHash();
            }
        }
        public string SerachTextFor(string key)
        {
            if (!SerachValid) return null;
            int index = Array.IndexOf(serachKeys, key);
            return index < 0 ? null : serachTexts[index];
        }
        /// <summary>The text of a Core objective index (0 north grave … 4 return); null when unpublished or out of range.</summary>
        public string SerachObjectiveFor(int objective) =>
            SerachValid && objective >= 0 && objective < serachObjectives.Length ? serachObjectives[objective] : null;

        // Serach's lore and barks (#180): an own key list and hash, independent of the lantern quest's texts.
        public string[] serachLoreKeys;
        public string[] serachLoreTexts;
        public string serachLoreSourceHash;

        public string SerachLoreContentHash()
        {
            if (serachLoreKeys == null || serachLoreTexts == null || serachLoreKeys.Length != serachLoreTexts.Length) return "";
            var b = new StringBuilder();
            Action<string> add = s => { s = s ?? ""; b.Append(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(s); };
            add(AuthoredSerachLoreBinding.Contract);
            for (int i = 0; i < serachLoreKeys.Length; i++) { add(serachLoreKeys[i]); add(serachLoreTexts[i]); }
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-", "").ToLowerInvariant();
        }
        public bool SerachLoreValid
        {
            get
            {
                var required = AuthoredSerachLoreBinding.PublishedKeys();
                if (serachLoreKeys == null || serachLoreTexts == null || serachLoreKeys.Length != required.Length || !ValidTexts(serachLoreTexts, required.Length)) return false;
                for (int i = 0; i < required.Length; i++) if (serachLoreKeys[i] != required[i]) return false;
                return !string.IsNullOrEmpty(serachLoreSourceHash) && serachLoreSourceHash == SerachLoreContentHash();
            }
        }
        /// <summary>Publications without Serach's lore stay valid; a present one must be complete and hash-bound.</summary>
        private bool SerachLorePublicationValid =>
            (serachLoreKeys == null || serachLoreKeys.Length == 0) && (serachLoreTexts == null || serachLoreTexts.Length == 0) &&
            string.IsNullOrEmpty(serachLoreSourceHash) || SerachLoreValid;
        public string SerachLoreTextFor(string key)
        {
            if (key == null || !SerachLoreValid) return null;
            int index = Array.IndexOf(serachLoreKeys, key);
            return index < 0 ? null : serachLoreTexts[index];
        }

        public string NordwechselContentHash()
        {
            if (!ValidTexts(nordwechselObjectives, 3)) return "";
            var b = new StringBuilder();
            foreach (string value in new[] { NordwechselQuestId, nordwechselObjectives[0], nordwechselObjectives[1], nordwechselObjectives[2] })
                b.Append(value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(value);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-", "").ToLowerInvariant();
        }
        public bool NordwechselValid => !string.IsNullOrEmpty(nordwechselSourceHash) && nordwechselSourceHash == NordwechselContentHash();

        public string ChronicleContentHash()
        {
            if (chronicleKeys == null || chronicleTexts == null) return "";
            var b = new StringBuilder();
            Action<string> add = s =>
            {
                s = s ?? "";
                b.Append(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(s);
            };
            add(ChronicleFadenwerkBinding.Contract);
            for (int i = 0; i < chronicleKeys.Length && i < chronicleTexts.Length; i++)
            {
                add(chronicleKeys[i]);
                add(chronicleTexts[i]);
            }
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(b.ToString())))
                    .Replace("-", "").ToLowerInvariant();
        }

        public bool ChronicleValid
        {
            get
            {
                var required = ChronicleFadenwerkBinding.Keys;
                if (chronicleKeys == null || chronicleTexts == null ||
                    chronicleKeys.Length != required.Length || chronicleTexts.Length != required.Length)
                    return false;
                for (int i = 0; i < required.Length; i++)
                    if (chronicleKeys[i] != required[i] ||
                        string.IsNullOrWhiteSpace(chronicleTexts[i]) || chronicleTexts[i].Length > 2000)
                        return false;
                return chronicleSourceHash == ChronicleContentHash();
            }
        }

        public string ChronicleTextFor(string textKey)
        {
            if (!ChronicleValid || ChronicleFadenwerkBinding.DialogueId(textKey) == null) return null;
            int i = Array.IndexOf(chronicleKeys, textKey);
            return i < 0 ? null : chronicleTexts[i];
        }

        public string ContentHash()
        {
            var b=new StringBuilder();
            Action<string> add=s=>{s=s??"";b.Append(s.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(':').Append(s);};
            add(contract);add(title);
            foreach(var list in new[]{objectives,labels,responses}) { b.Append((list==null?-1:list.Length).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(';'); if(list!=null)foreach(var s in list)add(s); }
            using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-","").ToLowerInvariant();
        }
        public bool Valid { get { return SerachLorePublicationValid && contract==AuthoredHungerBinding.Contract && !string.IsNullOrWhiteSpace(title) &&
            ValidTexts(objectives,5) && ValidTexts(labels,7) && ValidTexts(responses,7) &&
            sourceHash==ContentHash() &&
            ((chronicleKeys==null && chronicleTexts==null && string.IsNullOrEmpty(chronicleSourceHash))
              || ChronicleValid) &&
            (((nordwechselObjectives == null || nordwechselObjectives.Length == 0) && string.IsNullOrEmpty(nordwechselSourceHash)) || NordwechselValid) &&
            (((serachKeys == null || serachKeys.Length == 0) && (serachTexts == null || serachTexts.Length == 0) &&
              (serachObjectives == null || serachObjectives.Length == 0) && string.IsNullOrEmpty(serachSourceHash)) || SerachValid); } }
        static bool ValidTexts(string[] a,int count) { if(a==null||a.Length!=count)return false;foreach(var s in a)if(string.IsNullOrWhiteSpace(s)||s.Length>2000)return false;return true; }
    }
    public sealed partial class ArenaRuntime
    {
        private AshenFadenwerkText _authoredHunger;
        private bool _authoredHungerLoaded;
        private AshenFadenwerkText AuthoredHunger
        {
            get
            {
                if(!_authoredHungerLoaded){_authoredHungerLoaded=true;var p=Resources.Load<AshenFadenwerkText>(AshenFadenwerkText.ResourceName);if(p!=null&&p.Valid)_authoredHunger=p;}
                return _authoredHunger;
            }
        }
        public string AuthoredHungerHash { get { var p=AuthoredHunger; return p!=null?p.sourceHash:""; } }
        private string PresentedTrackerObjective()
        {
            if (_game.InNordwechselRift) return PresentedHungerObjective();
            if (_game.InCourt && !_game.GameOver &&
                _game.Progression.SerachQuestObjective != 2)
            {
                string published = PresentedSerachObjective();
                if (!string.IsNullOrEmpty(published)) return UiText.T(published);
            }
            return ObjectiveText(_game);
        }

        private string PresentedRiftObjective(ArenaSimulation game)
        {
            if (game.RiftGoal == RiftTask.Warden && !UiText.English &&
                AuthoredHunger?.nordwechselObjectives?.Length == 3)
                return AuthoredHunger.nordwechselObjectives[game.NordwechselObjectiveStage];
            if (!UiText.English) return game.HungerObjective;
            switch (game.RiftGoal)
            {
                case RiftTask.Warden: return "Defeat the Ember Warden and his guards.";
                case RiftTask.Demon: return "Defeat the demon at the entrance.";
                case RiftTask.Pair: return "Flank the knight. Strike the mage to break his cast.";
                case RiftTask.Knight: return "Flank the knight or counter after his rush.";
                case RiftTask.Mage: return "Strike the archmage to interrupt his cast.";
                case RiftTask.Destroyer: return "Defeat the Destroyer. The eastern spur is optional.";
                case RiftTask.Spur: return "North leads out. Optional duel to the east.";
                case RiftTask.Duel: return "Defeat the Warlord or leave through the north gate.";
                case RiftTask.Loot: return "Gather your loot before leaving.";
                default: return "Take the northern exit.";
            }
        }

        private string PresentedHungerObjective()
        {
            var p = AuthoredHunger;
            if (_game.RiftFloor > 0) return PresentedRiftObjective(_game);
            int rift = _game.NordwechselObjectiveStage;
            if (rift >= 0 && p?.nordwechselObjectives?.Length == 3) return UiText.T(p.nordwechselObjectives[rift]);
            int stage = AuthoredHungerBinding.TextStage(_game.Progression);
            return UiText.T(p != null && stage >= 0 ? p.objectives[stage] : _game.HungerObjective);
        }
        private static string PresentedSocialText(SocialResult result)
        {
            if (result == null) return "";
            if (!UiText.English) return result.Text;
            if (result.AttackDamage.HasValue)
                return string.Format(UiText.T("Uebergriff: {0} Schaden. Diese Tat bleibt in Erinnerung."), result.AttackDamage.Value);
            if (result.HelpedRole != null)
                return string.Format(UiText.T("Du teilst Proviant und versorgst {0}."), UiText.T(result.HelpedRole));
            if (result.MissingCampRations.HasValue)
            {
                int count = result.MissingCampRations.Value;
                return string.Format(UiText.T(count == 1 ? "Mara nimmt eine echte Ration an. Noch {0} Ration fehlt." :
                    "Mara nimmt eine echte Ration an. Noch {0} Rationen fehlen."), count);
            }
            if (result.GreetingParts != null)
            {
                var parts = new System.Collections.Generic.List<string>();
                foreach (string part in result.GreetingParts)
                {
                    if (string.IsNullOrEmpty(part)) continue;
                    string localized = UiText.Dialogue(part);
                    foreach (string prefix in new[] { "Mir wurde erzählt: ", "Ich war dabei. " })
                        if (part.StartsWith(prefix, StringComparison.Ordinal))
                        { localized = UiText.T(prefix) + UiText.Dialogue(part.Substring(prefix.Length)); break; }
                    parts.Add(localized);
                }
                return string.Join(" ", parts);
            }
            return UiText.Dialogue(result.Text);
        }

        private string PresentedNpcResult(SocialResult result)
        {
            if (result == null) return "";
            string text = PresentedSocialText(result);
            if (string.IsNullOrEmpty(result.ChronicleTextKey)) return text;
            // The dialogue may only be selected after the Core has supplied
            // an accepted source event, NPC identity and exact KnowledgeOrigin.
            string statement = AuthoredHunger?.ChronicleTextFor(result.ChronicleTextKey);
            if (string.IsNullOrEmpty(statement)) return text + UiText.T(" Chroniktext nicht freigegeben.");
            string provenance = result.ChronicleKnowledgeOrigin == AshenCrypt.MemoryForge.KnowledgeOrigin.Reported
                ? UiText.T("Mir wurde erzaehlt: ") : UiText.T("Ich war dabei. ");
            return text + " " + provenance + UiText.T(statement);
        }

        private string PresentedStoryResult(HungerAction action, SocialResult result)
        {
            var p=AuthoredHunger;
            if (action == HungerAction.BuyImmergruenLicence && !result.Accepted &&
                result.Text == ArenaSimulation.ResidenceLicenceCostMessage)
                return string.Format(UiText.T("Das Bleiberecht von Immergrün kostet {0} Gold."), ResidenceLicenceDisplayGold());
            // Cost-bearing and consequential choice feedback stays canonical and includes actual transaction details.
            return UiText.T(p!=null && result.Accepted && action<=HungerAction.InspectShelter && action>=HungerAction.HearIlyan ? p.responses[(int)action] : result.Text);
        }
    }
}
