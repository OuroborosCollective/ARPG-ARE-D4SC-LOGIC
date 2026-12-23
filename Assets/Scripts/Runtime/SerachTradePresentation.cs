using System;
using AreArpg.Core;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Serach's trade (#181) as pages of his existing conversation: "Handel" on the greeting opens his chapter 10 opening with
    /// the Wärme left and one answer per ware with its price; a ware page shows his line about it and "Kaufen" or, without
    /// enough Wärme, the template's "Zu teuer." with his reply. The Core decides what is offered; a purchase runs on the next
    /// fixed tick like a quest answer and is saved. Every other page is presentation only and keeps the world paused.
    /// At most five answer rows per page (three wares, "Zurück", "Verlassen"). While the healing flask is full the oil shows
    /// "Flasche voll" instead of its price, and its page offers neither "Kaufen" nor "Zu teuer." (#277).
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private enum SerachTradePage { None, Wares, Oil, Pendant, Core, Decline }

        private static SerachWare TradeWare(SerachTradePage page) =>
            page == SerachTradePage.Oil ? SerachWare.LanternOil : page == SerachTradePage.Pendant ? SerachWare.BrassPendant : SerachWare.LanternCore;

        private static SerachTradePage WarePage(SerachWare ware) =>
            ware == SerachWare.LanternOil ? SerachTradePage.Oil : ware == SerachWare.BrassPendant ? SerachTradePage.Pendant : SerachTradePage.Core;

        /// <summary>At the greeting, once Serach trades with the wanderer.</summary>
        private void AddSerachTradeHub(WorldTarget target)
        {
            if (!_game.CanTradeWithSerach) return;
            _worldAnswers.Add((SerachTrade.TradeLabel, () =>
            {
                if (_game.CanTradeWithSerach) target.TradePage = SerachTradePage.Wares;
                else _worldConversation = null;
            }));
        }

        /// <summary>Name and price, or the neutral hint for a one-time ware already received or, for the oil, a full flask (#277).</summary>
        private string SerachWareLabel(SerachWare ware)
        {
            var offer = _game.SerachWareOffer(ware);
            return UiText.T(SerachTrade.Name(ware)) + " · " + (offer == SerachOffer.AlreadyOwned ? UiText.T(SerachTrade.AlreadyReceived) :
                offer == SerachOffer.FlaskFull ? UiText.T(HealingFlask.FullLabel) : string.Format(UiText.T("{0} Wärme"), SerachTrade.Price(ware)));
        }

        /// <summary>Serach's own words on a trade page; the hero's oil question and the labels are not spoken.</summary>
        private static string SerachTradeSpeech(SerachTradePage page)
        {
            switch (page)
            {
                case SerachTradePage.Wares: return string.Join("\n", SerachTrade.Opening);
                case SerachTradePage.Decline: return string.Join("\n", SerachTrade.DeclineReply);
                case SerachTradePage.Oil: return string.Join("\n", SerachTrade.OilAnswer);
                case SerachTradePage.Pendant: return string.Join("\n", SerachTrade.PendantWords);
                default: return null;
            }
        }

        private string SerachTradeText(WorldTarget target, bool localize = false)
        {
            string warmth = localize ? string.Format(UiText.T("Wärme: {0}"), _game.Progression.SerachWarmthLeft) : SerachTrade.WarmthLabel(_game.Progression.SerachWarmthLeft);
            switch (target.TradePage)
            {
                case SerachTradePage.Wares: return string.Join("\n", localize ? System.Array.ConvertAll(SerachTrade.Opening, UiText.Dialogue) : SerachTrade.Opening) + "\n\n" + warmth;
                case SerachTradePage.Decline: return string.Join("\n", localize ? System.Array.ConvertAll(SerachTrade.DeclineReply, UiText.Dialogue) : SerachTrade.DeclineReply) + "\n\n" + warmth;
                case SerachTradePage.Oil:
                    return "„" + (localize ? UiText.Dialogue(SerachTrade.OilQuestion) : SerachTrade.OilQuestion) + "“\n\n" + string.Join("\n", localize ? System.Array.ConvertAll(SerachTrade.OilAnswer, UiText.Dialogue) : SerachTrade.OilAnswer) + "\n\n" +
                        SerachWareLabel(SerachWare.LanternOil) + "\n" + warmth;
                case SerachTradePage.Pendant:
                    return string.Join("\n", localize ? System.Array.ConvertAll(SerachTrade.PendantWords, UiText.Dialogue) : SerachTrade.PendantWords) + "\n\n" + SerachWareLabel(SerachWare.BrassPendant) + "\n" + warmth;
                default: return SerachWareLabel(SerachWare.LanternCore) + "\n" + warmth;
            }
        }

        private void AddSerachTradeAnswers(WorldTarget target)
        {
            if (target.TradePage == SerachTradePage.Wares)
            {
                foreach (SerachWare ware in Enum.GetValues(typeof(SerachWare)))
                {
                    var page = WarePage(ware);
                    _worldAnswers.Add((SerachWareLabel(ware), () =>
                    {
                        if (_game.CanTradeWithSerach) target.TradePage = page;
                        else _worldConversation = null;
                    }));
                }
                _worldAnswers.Add((SerachTrade.BackLabel, () => target.TradePage = SerachTradePage.None));
                return;
            }
            if (target.TradePage != SerachTradePage.Decline)
            {
                var ware = TradeWare(target.TradePage);
                var offer = _game.SerachWareOffer(ware);
                if (offer == SerachOffer.Buyable)
                {
                    Action buy = () =>
                    {
                        if (_game.TryBuyFromSerach(ware))
                        {
                            SaveCharacter();
                            SetMessage(() => UiText.T(SerachTrade.Name(ware)) + UiText.T(" erhalten."));
                            target.TradePage = SerachTradePage.Wares;
                        }
                        else if (_game.CanTradeWithSerach) target.TradePage = SerachTradePage.Wares;
                        else _worldConversation = null;
                    };
                    // The purchase changes the save: it runs on the next fixed tick, like a quest answer.
                    _serachQuestMutations.Add(buy);
                    _worldAnswers.Add((SerachTrade.BuyLabel, buy));
                }
                else if (offer == SerachOffer.TooExpensive)
                    _worldAnswers.Add((SerachTrade.Decline, () => target.TradePage = SerachTradePage.Decline));
            }
            _worldAnswers.Add((SerachTrade.BackLabel, () => target.TradePage = SerachTradePage.Wares));
        }
    }
}
