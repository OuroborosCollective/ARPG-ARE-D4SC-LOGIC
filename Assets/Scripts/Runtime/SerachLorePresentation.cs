using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Serach's lore (owner template ASCHENWACHT chapters 8 and 9) at his existing conversation ring and his ambient lines
    /// (chapter 11) as a short overlay. The Core decides which page, answer and bark exists; this only shows the published
    /// Fadenwerk text. A bark never opens, pauses or interrupts anything.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private string _serachBark;
        private float _serachBarkSeconds;
        private ArenaSimulation _serachBarkWorld;

        private System.Collections.Generic.Dictionary<string, string> _serachLoreTexts;

        /// <summary>The published line, checked once per loaded publication; paragraphs of one speech share one page.</summary>
        private string SerachLoreText(string key)
        {
            if (_serachLoreTexts == null)
            {
                _serachLoreTexts = new System.Collections.Generic.Dictionary<string, string>();
                var published = AuthoredHunger;
                if (published != null && published.SerachLoreValid)
                    for (int i = 0; i < published.serachLoreKeys.Length; i++)
                        _serachLoreTexts[published.serachLoreKeys[i]] = published.serachLoreTexts[i].Replace("\n\n", " ");
            }
            return key != null && _serachLoreTexts.TryGetValue(key, out string text) ? text : null;
        }

        private string SerachLoreLineText(SerachLoreLine line) =>
            SerachLoreText(AuthoredSerachLoreBinding.LineKey(line)) ?? CourtLore.SerachGreeting;

        /// <summary>The dialogue currently on screen, for the shared priority rule.</summary>
        private DialogueKind ActiveDialogueKind()
        {
            var conversation = _worldConversation;
            if (conversation == null) return DialogueKind.None;
            if (conversation.Lead is SerachLead lead)
            {
                if (lead == SerachLead.Confess || lead == SerachLead.Forgive) return DialogueKind.Confrontation;
                if (lead == SerachLead.Ring || lead == SerachLead.ReleaseGuard ||
                    lead >= SerachLead.Preserve && lead <= SerachLead.Office) return DialogueKind.FinalDecision;
                return DialogueKind.Quest;
            }
            if (conversation.Kind == WorldTargetKind.Serach && conversation.TradePage != SerachTradePage.None) return DialogueKind.Trade;
            return conversation.Kind == WorldTargetKind.Serach && conversation.SerachQuestLine != SerachQuestLine.None ?
                DialogueKind.Quest : DialogueKind.Conversation;
        }

        /// <summary>The greeting page offers the topics once Serach knows the wanderer and the texts are published.</summary>
        private void AddSerachLoreHub(WorldTarget target) => AddSerachLoreAnswer(target, SerachLoreAnswer.OpenTopics, _game.SerachLoreContext);

        private void AddSerachLoreAnswers(WorldTarget target)
        {
            var context = _game.SerachLoreContext;
            foreach (SerachLoreAnswer answer in System.Enum.GetValues(typeof(SerachLoreAnswer)))
                if (answer != SerachLoreAnswer.OpenTopics) AddSerachLoreAnswer(target, answer, context);
        }

        private void AddSerachLoreAnswer(WorldTarget target, SerachLoreAnswer answer, SerachLoreContext context)
        {
            if (!SerachLore.Offers(context, target.SerachLoreLine, answer)) return;
            string label = SerachLoreText(AuthoredSerachLoreBinding.AnswerKey(answer));
            if (string.IsNullOrEmpty(label) || string.IsNullOrEmpty(SerachLoreText(AuthoredSerachLoreBinding.LineKey(SerachLore.Reply(answer))))) return;
            System.Action execute = () =>
            {
                int remembered = _game.Progression.Social.Forge?.Archive.Events.Count ?? 0;
                if (_game.TryAnswerSerachLore(target.SerachLoreLine, answer, out var reply))
                {
                    target.SerachLoreLine = reply;
                    if ((_game.Progression.Social.Forge?.Archive.Events.Count ?? 0) != remembered) SaveCharacter();
                }
                else _worldConversation = null;
            };
            // A first topic leaves a memory with Serach and is answered on the next fixed tick like the quest choices;
            // every other page is presentation only and keeps the world paused.
            string memory = SerachLore.MemoryContext(answer);
            if (memory != null && !_game.Progression.SerachRemembers(memory)) _serachQuestMutations.Add(execute);
            _worldAnswers.Add((label, execute));
        }

        /// <summary>After each tick: the Core decides whether Serach speaks an ambient line now.</summary>
        private void PollSerachBark()
        {
            if (!_game.InCourt) return;
            int bark = _game.SerachBark(ActiveDialogueKind());
            if (bark < 0) return;
            string text = SerachLoreText(AuthoredSerachLoreBinding.BarkKey(bark));
            if (string.IsNullOrEmpty(text)) return;
            _serachBark = text;
            _serachBarkWorld = _game;
            // The bark stays until its recording, if any, has been spoken (review of PR #293).
            _serachBarkSeconds = SerachVoice.BarkSeconds(text, SerachVoice.Clips(text));
        }

        /// <summary>A bark ends with its time, a conversation, another world or death.</summary>
        private void UpdateSerachBark()
        {
            if (_serachBark == null) return;
            _serachBarkSeconds -= Time.unscaledDeltaTime;
            if (_serachBarkSeconds <= 0f || _worldConversation != null || _serachBarkWorld != _game || _game.GameOver || !_game.InCourt)
            {
                _serachBark = null;
                _serachBarkWorld = null;
            }
        }

        private void DrawSerachBark(ArenaHudLayout layout)
        {
            if (_serachBark == null || _worldConversation != null || _atmosphere != null && _atmosphere.Subtitle.Length > 0) return;
            var rect = SpeechSubtitleRect(layout, _hungerJournalOpen, _game.Progression.UnspentMasteryPoints > 0);
            var style = new GUIStyle(GUI.skin.box) { fontSize = 16, wordWrap = true, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            GUI.Box(rect, CourtLore.SerachName + ": „" + UiText.Dialogue(_serachBark) + "“", style);
        }

        /// <summary>The Core's person state is the only owner of Serach's presence; a dead figure keeps the archive only.</summary>
        private void UpdateSerachPresence()
        {
            bool visible = _game.Progression.SerachPerson.CanSpeak;
            if (_serachFigure != null && _serachFigure.gameObject.activeSelf != visible) _serachFigure.gameObject.SetActive(visible);
            if (!visible && _serachBark != null)
            {
                _serachBark = null;
                _serachBarkWorld = null;
            }
        }
    }
}
