using System.Collections;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>
    /// Serach's trade (#181) through the real interaction path: earn two Wärme on foot (two names spoken), open "Handel" at
    /// his greeting, find the oil refused while the start charge fills the healing flask (#277), drink it, buy the oil on the
    /// next fixed tick and meet the template's decline once the Wärme is spent. Prices, save format and refusals are proven in
    /// SerachTradeTests and HealingFlaskTests; this checks the projection and the stored checkpoint.
    /// </summary>
    public sealed partial class EntryJourneyRuntimeTests
    {
        private int SerachAnswerCount()
        {
            CallWorldInteraction("RefreshWorldAnswers");
            return ((IList)WorldRuntimeField("_worldAnswers")).Count;
        }

        private bool SerachAnswerOffered(string text)
        {
            CallWorldInteraction("RefreshWorldAnswers");
            var answers = (IList)WorldRuntimeField("_worldAnswers");
            for (int i = 0; i < answers.Count; i++)
                if ((string)answers[i].GetType().GetField("Item1").GetValue(answers[i]) == text) return true;
            return false;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator SerachTradeSellsTheOilForWarmthEarnedOnFoot()
        {
            Time.timeScale = 5f;
            try
            {
                yield return SceneManager.LoadSceneAsync("AshenEntry", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
                Assert.IsTrue(scene.IsValid() && scene.isLoaded);
                Assert.IsTrue(SceneManager.SetActiveScene(scene));
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = scene;
                _runtime = new GameObject("Serach_Trade_Runtime").AddComponent<ArenaRuntime>();
                _runtime.enabled = false;
                Assert.AreEqual(3, ArrangeCryptKill().Kills);
                CollectCryptLoot();
                MoveStory(0, 24000);
                CallWorldInteraction("AdvanceCrypt");
                Assert.IsTrue(Game.InCourt);

                // A stranger is not traded with; the quest is accepted through the existing conversation.
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapSerachPlace("Serach", 0);
                Assert.IsFalse(SerachAnswerOffered(SerachTrade.TradeLabel), "No trade before the first word");
                SelectSerachAnswer("Schweigen"); TickOnce();
                SelectSerachAnswer("Verlassen");
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("Deine Laterne?"); TickOnce();
                SelectSerachAnswer("Was fehlt ihr?"); TickOnce();
                SelectSerachAnswer("Ich hole dir die Funken."); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual("active", Game.Progression.SerachQuestStatus);
                Assert.AreEqual(0, Game.Progression.SerachWarmthEarned);

                // Two names spoken aloud: the Glockenwacht and the child chapel, each report told.
                Assert.IsTrue(WalkCourt(NorthGraveSpot[0], NorthGraveSpot[1], 400, 2600));
                TapSerachPlace("SerachSite", (int)SerachSite.NorthGrave); TickOnce();
                Assert.IsTrue(WalkCourt(BellGuardSpot[0], BellGuardSpot[1], 400, 2600));
                TapSerachPlace("SerachSite", (int)SerachSite.BellGuard);
                SelectSerachAnswer("Namen aussprechen und Funken nehmen"); TickOnce();
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 720));
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer("Der Name auf dem Grab war kaum noch zu lesen."); TickOnce();
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(WalkCourt(0, 62800, 500, 1000));
                TapSerachPlace("ChildChapel", 0); TickOnce();
                Assert.IsTrue(WalkCourt(ChapelInsideSpot[0], ChapelInsideSpot[1], 400, 1000));
                TapSerachPlace("SerachSite", (int)SerachSite.ChildChapel);
                SelectSerachAnswer("Namen aussprechen und Funken nehmen"); TickOnce();
                Assert.AreEqual(2, Game.Progression.SerachWarmthEarned, "Two names spoken, two Wärme");
                Assert.IsTrue(WalkCourt(CourtLore.SerachSpeakXmm, CourtLore.SerachSpeakZmm, 500, 1000));
                TapSerachPlace("Serach", 0);
                Assert.IsFalse(SerachAnswerOffered(SerachTrade.TradeLabel), "The open report comes before trade");
                SelectSerachAnswer("In der Kapelle waren Kinderstimmen."); TickOnce();
                SelectSerachAnswer("Du redest, als wären die Toten noch dort."); TickOnce();
                SelectSerachAnswer("Verlassen");

                // The trade page: the opening, the Wärme left, three wares, "Zurück" and "Verlassen".
                TapSerachPlace("Serach", 0);
                Assert.IsTrue(SerachAnswerOffered(SerachTrade.TradeLabel));
                SelectSerachAnswer(SerachTrade.TradeLabel);
                Assert.IsNull(WorldRuntimeField("_pendingWorldInteraction"), "Opening the trade is a page, not an event");
                Assert.AreEqual(string.Join("\n", SerachTrade.Opening) + "\n\nWärme: 2", SerachDialogueLine());
                Assert.AreEqual(DialogueKind.Trade, CallWorldInteraction("ActiveDialogueKind"));
                Assert.AreEqual(5, SerachAnswerCount(), "Three wares, Zurück and Verlassen fit the panel");
                Assert.IsTrue(SerachAnswerOffered("Serachs Messinganhänger · 4 Wärme"));
                Assert.IsTrue(SerachAnswerOffered("Laternenkern · 5 Wärme"));

                // #277: the hero set out with one heal charge; while the flask is full the oil shows "Flasche voll", offers
                // neither "Kaufen" nor "Zu teuer." and costs nothing. Drunk through the flask control, the slot is free again.
                Assert.AreEqual(1, Game.Progression.Crafting.FlaskCharges, "The start charge is still in the flask");
                string oilFull = SerachTrade.Name(SerachWare.LanternOil) + " · " + HealingFlask.FullLabel;
                SelectSerachAnswer(oilFull);
                StringAssert.Contains(oilFull, SerachDialogueLine());
                Assert.IsFalse(SerachAnswerOffered(SerachTrade.BuyLabel), "A full flask takes no oil");
                Assert.IsFalse(SerachAnswerOffered(SerachTrade.Decline), "and it is no question of price");
                SelectSerachAnswer(SerachTrade.BackLabel);
                SelectSerachAnswer("Verlassen");
                Assert.AreEqual(2, Game.Progression.SerachWarmthLeft, "Nothing was paid");
                Assert.IsFalse(Game.Progression.TryGetSection(SerachTrade.Section, out _), "Nothing was bought");
                typeof(ArenaRuntime).GetMethod("RouteHudControl", Flags).Invoke(_runtime, new object[] { ArenaHudControl.Flask });
                for (int tick = 0; tick <= CombatV2Rules.Drink.Total && Game.Progression.Crafting.FlaskCharges > 0; tick++) TickOnce();
                Assert.AreEqual(0, Game.Progression.Crafting.FlaskCharges, "The charge is drunk");
                for (int tick = 0; tick < 10 && Game.ActionKind != CombatActionKind.None; tick++) TickOnce();
                TapSerachPlace("Serach", 0);
                SelectSerachAnswer(SerachTrade.TradeLabel);

                // The oil: his chapter 10 line, then "Kaufen" runs on the next fixed tick and is stored.
                SelectSerachAnswer("Laternenöl · 2 Wärme");
                StringAssert.StartsWith("„Was ist das für ein Öl?“\n\nAus den Tränen einer Stadt", SerachDialogueLine());
                int potions = Game.Progression.Crafting.PotionCount(PotionType.Heal, PotionTier.Small);
                string before = Game.Progression.SaveString();
                SelectSerachAnswer(SerachTrade.BuyLabel);
                Assert.IsNotNull(WorldRuntimeField("_pendingWorldInteraction"), "The purchase waits for the fixed tick");
                Assert.AreEqual(before, Game.Progression.SaveString(), "Nothing is bought before the tick");
                TickOnce();
                Assert.AreEqual(1, Game.Progression.SerachWareCount(SerachWare.LanternOil));
                Assert.AreEqual(potions + 1, Game.Progression.Crafting.PotionCount(PotionType.Heal, PotionTier.Small));
                Assert.AreEqual(0, Game.Progression.SerachWarmthLeft);
                Assert.AreEqual(string.Join("\n", SerachTrade.Opening) + "\n\nWärme: 0", SerachDialogueLine());
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(_keys[0]), out var stored));
                Assert.IsTrue(stored.TryGetSection(SerachTrade.Section, out string token) && token == "1,2,1,0,0", "The purchase is saved");

                // Without Wärme: the template's decline exchange, then back to the wares and to the greeting.
                SelectSerachAnswer("Laternenöl · 2 Wärme");
                Assert.IsFalse(SerachAnswerOffered(SerachTrade.BuyLabel));
                SelectSerachAnswer(SerachTrade.Decline);
                Assert.AreEqual(string.Join("\n", SerachTrade.DeclineReply) + "\n\nWärme: 0", SerachDialogueLine());
                Assert.IsNull(WorldRuntimeField("_pendingWorldInteraction"), "Declining is a page, not an event");
                SelectSerachAnswer(SerachTrade.BackLabel);
                SelectSerachAnswer(SerachTrade.BackLabel);
                Assert.AreEqual(CourtLore.SerachGreeting, SerachDialogueLine());
                Assert.AreEqual(DialogueKind.Conversation, CallWorldInteraction("ActiveDialogueKind"));
                SelectSerachAnswer("Verlassen");
                Assert.IsTrue(Game.Progression.TryGetSection(SerachTrade.Section, out string after) && after == "1,2,1,0,0",
                    "Reading the pages changed nothing");
                Assert.AreEqual(potions + 1, Game.Progression.Crafting.PotionCount(PotionType.Heal, PotionTier.Small));
            }
            finally { Time.timeScale = 1f; }
        }
    }
}
