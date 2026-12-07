using System;

namespace AreArpg.Core
{
    /// <summary>Stable authoring IDs; the Core owns Serach's quest state and consequences.</summary>
    public static class AuthoredSerachBinding
    {
        public const string Contract = "AshenCrypt.Fadenwerk.Serach.v2";
        public const string QuestId = "ashen.serach";
        public const string DialogueId = "ashen.serach.quest";
        /// <summary>Serach's dialogue states (template chapter 16); post_revelation is reserved for a later part.</summary>
        public const string FirstMeeting = "first_meeting", LanternQuest = "lantern_quest", PostRevelation = "post_revelation";
        public static readonly string[] States = { FirstMeeting, LanternQuest, PostRevelation };
        /// <summary>The quest's objectives in order (ashen.serach.ID); the first four are the places of SerachSite.</summary>
        public static readonly string[] ObjectiveIds = { "north_grave", "bell_guard", "child_chapel", "open_grave", "return" };
        /// <summary>Text keys; "answer." marks the wanderer's lines. The first ten are the offer (chapter 5), the others the
        /// reports about the embers (chapter 6) and the three returns (chapter 7).</summary>
        public static readonly string[] Keys =
        {
            "offer.intro", "offer.request", "offer.explanation", "offer.declined", "offer.accepted",
            "answer.lantern", "answer.missing", "answer.why", "answer.decline", "answer.accept",
            "ember.bell_guard", "ember.bell_guard.reply", "ember.child_chapel", "ember.child_chapel.reply",
            "ember.open_grave", "ember.open_grave.reply",
            "return.good", "return.good.reply", "return.neutral", "return.neutral.reply", "return.dark", "return.dark.reply",
            "answer.ember.bell_guard", "answer.ember.child_chapel", "answer.ember.child_chapel.dead",
            "answer.ember.open_grave", "answer.ember.open_grave.empty",
            "answer.return.good", "answer.return.neutral", "answer.return.dark"
        };
        private const int OfferKeys = 10;
        /// <summary>The dialogue state a text belongs to; null for an unknown key.</summary>
        public static string StateOf(string key)
        {
            int index = Array.IndexOf(Keys, key);
            return index < 0 ? null : index < OfferKeys ? FirstMeeting : LanternQuest;
        }
    }

    /// <summary>Versioned authoring IDs, never a second quest, inventory or save owner.</summary>
    public static class AuthoredHungerBinding
    {
        public const string Contract = "AshenCrypt.Fadenwerk.Hunger.v1";
        public const string QuestId = "ashen.hunger";
        public const string DialogueId = "ashen.hunger.actions";
        public static string ActionId(HungerAction action)
        {
            switch (action)
            {
                case HungerAction.HearIlyan: return "hear_ilyan";
                case HungerAction.InspectTrail: return "inspect_trail";
                case HungerAction.InspectShelter: return "inspect_shelter";
                case HungerAction.Reveal: return "reveal";
                case HungerAction.Protect: return "protect";
                case HungerAction.Replace: return "replace";
                case HungerAction.InspectBeds: return "inspect_beds";
                default: return null;
            }
        }
        public static SocialResult Execute(ArenaSimulation world, string actionId)
        {
            if (world != null && !string.IsNullOrEmpty(actionId))
                for (int i=0;i<7;i++)
                    if (ActionId((HungerAction)i)==actionId) return world.ActOnHunger((HungerAction)i);
            return new SocialResult { Text="Diese Autorenaktion ist nicht an das Spiel gebunden." };
        }
        public static int TextStage(CharacterProgression p)
        {
            if(p==null || p.EntryAct<2 || p.EntryAct>4 || p.HungerStage>=4) return -1;
            return p.HungerStage==3 && p.SupplyChoice!=HungerChoice.Undecided ? 4 : p.HungerStage;
        }
        public static string Status(CharacterProgression p)
        {
            if(p==null || p.EntryAct<2) return "locked";
            return p.HungerStage>=4 ? "completed" : p.HungerStage==0 ? "available" : "active";
        }
    }

    /// <summary>Read-only Fadenwerk text keys for existing canonical Core outcomes.</summary>
    public static class ChronicleFadenwerkBinding
    {
        public const string Contract = "AshenCrypt.Fadenwerk.LivingChronicle.v1";
        public static readonly string[] Keys =
        {
            "chronicle.camp.theft",
            "chronicle.camp.donation",
            "chronicle.camp.decision.stolen",
            "chronicle.camp.decision.replaced",
            "chronicle.story.hearilyan",
            "chronicle.story.inspecttrail",
            "chronicle.story.inspectshelter",
            "chronicle.story.reveal",
            "chronicle.story.protect",
            "chronicle.story.replace",
            "chronicle.story.inspectbeds",
            "chronicle.road.rescue",
            "chronicle.road.death",
            "chronicle.road.refused",
            "chronicle.road.theft"
        };
        public static string DialogueId(string textKey)
        {
            if (textKey == null || System.Array.IndexOf(Keys, textKey) < 0) return null;
            return "ashen." + textKey;
        }
    }
}
