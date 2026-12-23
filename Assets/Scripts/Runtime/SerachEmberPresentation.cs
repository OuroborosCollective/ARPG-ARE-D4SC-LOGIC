using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Projection of Serach's lantern quest after the acceptance: the current place is marked by a small glow without a
    /// collider, its interaction is offered within reach, and Serach's chapter 6 and 7 pages come from the published
    /// Fadenwerk texts. The Core decides every step.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        // Lines without a template counterpart: short and neutral, no new lore (listed in the change report).
        private const string SerachNorthGraveVerb = "Namen lesen", SerachEmberVerb = "Funke", SerachEmberTitle = "Erinnerungsfunke";
        private const string SerachNorthGraveRead = "Du liest den Namen am zerbrochenen Nordgrab.";
        private const string SerachEmberPrompt = "Hier glimmt ein Erinnerungsfunke.";
        private static readonly string[] SerachEmberChoiceLabels =
            { "Namen aussprechen und Funken nehmen", "Funken ohne Aussprechen nehmen", "Namen auslöschen" };
        private static readonly string[] SerachEmberResults =
        {
            "Du sprichst den Namen laut aus und nimmst den Erinnerungsfunken.",
            "Du nimmst den Erinnerungsfunken, ohne den Namen auszusprechen.",
            "Der Name ist ausgelöscht. Der Erinnerungsfunke ist verloren."
        };
        // Glow height above the ground of each place: over the broken stone, the Glockenwacht, the apse and the chest tomb.
        private static readonly float[] SerachMarkerHeights = { 4.3f, 2.8f, 1.4f, 1.2f };
        private static readonly Color SerachNameMarker = new Color(.78f, .72f, .58f);
        private readonly Transform[] _serachMarkers = new Transform[4];

        /// <summary>The current Serach objective in the court, from the published Fadenwerk text; null otherwise.</summary>
        private string PresentedSerachObjective() =>
            _game.InCourt ? AuthoredHunger?.SerachObjectiveFor(_game.Progression.SerachQuestObjective) : null;

        private void BuildSerachEmbers(Transform scenery)
        {
            var root = new GameObject("Serach_Funkenorte").transform;
            root.SetParent(scenery, false);
            for (int i = 0; i < _serachMarkers.Length; i++)
            {
                var site = (SerachSite)i;
                float x = SerachQuestSites.Xmm(site) * .001f, z = SerachQuestSites.Zmm(site) * .001f;
                var color = site == SerachSite.NorthGrave ? SerachNameMarker : SerachFlame;
                var marker = Shape(PrimitiveType.Sphere, "Serach_Funkenort_" + SerachQuestSites.Id(site),
                    new Vector3(x, GroundHeight(x, z) + SerachMarkerHeights[i], z), Vector3.one * (site == SerachSite.NorthGrave ? .16f : .22f), color);
                marker.SetParent(root, true);
                var renderer = marker.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var material = renderer.sharedMaterial;
                    if (material != null && material.HasProperty("_EmissionColor"))
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor("_EmissionColor", color * (site == SerachSite.NorthGrave ? .8f : 1.6f));
                    }
                }
                if (site != SerachSite.NorthGrave)
                {
                    MemoryFlame.Attach(marker, this);
                    if (renderer != null) renderer.enabled = false;
                }
                marker.gameObject.SetActive(false);
                _serachMarkers[i] = marker;
            }
            UpdateSerachEmbers();
        }

        /// <summary>Only the place of the current objective glows; taken embers and the return show nothing.</summary>
        private void UpdateSerachEmbers()
        {
            int objective = _game.InCourt ? _game.Progression.SerachQuestObjective : -1;
            for (int i = 0; i < _serachMarkers.Length; i++)
                if (_serachMarkers[i] != null && _serachMarkers[i].gameObject.activeSelf != (i == objective))
                    _serachMarkers[i].gameObject.SetActive(i == objective);
        }

        private void AddSerachSiteTargets()
        {
            if (_game.CanReadSerachNorthGrave)
                AddWorldTarget(WorldTargetKind.SerachSite, (int)SerachSite.NorthGrave, SerachQuestSites.NorthGraveXmm,
                    SerachQuestSites.NorthGraveZmm, UiText.T(SerachNorthGraveVerb), 1.2f);
            for (var site = SerachSite.BellGuard; site <= SerachSite.OpenGrave; site++)
                if (_game.CanTakeSerachEmber(site))
                    AddWorldTarget(WorldTargetKind.SerachSite, (int)site, SerachQuestSites.Xmm(site), SerachQuestSites.Zmm(site),
                        UiText.T(SerachEmberVerb), SerachMarkerHeights[(int)site] - .3f);
        }

        private static bool IsSerachEmberChoice(WorldTarget target) =>
            target.Kind == WorldTargetKind.SerachSite && target.Id != (int)SerachSite.NorthGrave;

        private void ExecuteSerachNorthGrave()
        {
            if (_game.TryReadSerachNorthGrave()) { SaveCharacter(); SetMessage(() => UiText.T(SerachNorthGraveRead)); UpdateSerachEmbers(); }
            else SetMessage(() => UiText.T("Dieses Ziel ist nicht mehr verfügbar."));
        }

        private void AddSerachEmberChoices(WorldTarget target)
        {
            var site = (SerachSite)target.Id;
            for (int i = 0; i < SerachEmberChoiceLabels.Length; i++)
            {
                var choice = (SerachEmberChoice)i;
                _worldAnswers.Add((SerachEmberChoiceLabels[i], () =>
                {
                    if (_game.TryTakeSerachEmber(site, choice))
                    {
                        SaveCharacter();
                        SetMessage(() => UiText.T(SerachEmberResults[(int)choice]));
                        var marker = _serachMarkers[(int)site];
                        if (marker != null) marker.GetComponentInChildren<MemoryFlame>()?.Taken();
                        UpdateSerachEmbers();
                    }
                    else SetMessage(() => UiText.T("Dieses Ziel ist nicht mehr verfügbar."));
                }));
            }
        }

        /// <summary>Serach's chapter 6 and 7 pages, from the published Fadenwerk text; null for other pages.</summary>
        private string SerachEmberPage(SerachQuestLine line)
        {
            switch (line)
            {
                case SerachQuestLine.EmberBell: return SerachQuestText("ember.bell_guard");
                case SerachQuestLine.EmberBellReply: return SerachQuestText("ember.bell_guard.reply");
                case SerachQuestLine.EmberChapel: return SerachQuestText("ember.child_chapel");
                case SerachQuestLine.EmberChapelReply: return SerachQuestText("ember.child_chapel.reply");
                case SerachQuestLine.EmberGrave: return SerachQuestText("ember.open_grave");
                case SerachQuestLine.EmberGraveReply: return SerachQuestText("ember.open_grave.reply");
                case SerachQuestLine.ReturnGood: return SerachQuestText("return.good");
                case SerachQuestLine.ReturnGoodReply: return SerachQuestText("return.good.reply");
                case SerachQuestLine.ReturnNeutral: return SerachQuestText("return.neutral");
                case SerachQuestLine.ReturnNeutralReply: return SerachQuestText("return.neutral.reply");
                case SerachQuestLine.ReturnDark: return SerachQuestText("return.dark");
                case SerachQuestLine.ReturnDarkReply: return SerachQuestText("return.dark.reply");
                default: return null;
            }
        }

        /// <summary>The wanderer's lines Serach would accept on this page now (chapters 6 and 7).</summary>
        private void AddSerachEmberAnswers(WorldTarget target)
        {
            var line = target.SerachQuestLine;
            switch (line)
            {
                case SerachQuestLine.EmberBell: AddSerachEmberAnswer(target, "answer.ember.bell_guard", SerachQuestAnswer.NameBarelyLegible); break;
                case SerachQuestLine.EmberChapel: AddSerachEmberAnswer(target, "answer.ember.child_chapel.dead", SerachQuestAnswer.DeadStillThere); break;
                case SerachQuestLine.EmberGrave: AddSerachEmberAnswer(target, "answer.ember.open_grave.empty", SerachQuestAnswer.GraveWasEmpty); break;
                case SerachQuestLine.ReturnGood: AddSerachEmberAnswer(target, "answer.return.good", SerachQuestAnswer.Complete); break;
                case SerachQuestLine.ReturnNeutral: AddSerachEmberAnswer(target, "answer.return.neutral", SerachQuestAnswer.Complete); break;
                case SerachQuestLine.ReturnDark: AddSerachEmberAnswer(target, "answer.return.dark", SerachQuestAnswer.Complete); break;
                case SerachQuestLine.EmberBellReply: case SerachQuestLine.EmberChapelReply: case SerachQuestLine.EmberGraveReply:
                    AddSerachReportStarts(target);
                    if (_game.CanAnswerSerachEmbers(line, SerachQuestAnswer.Continue))
                        AddSerachQuestAnswer(target, null, SerachQuestAnswer.Continue, "Weiter");
                    break;
            }
        }

        /// <summary>The next report the wanderer begins himself (template 6.2 and 6.3), in the order of the embers.</summary>
        private void AddSerachReportStarts(WorldTarget target)
        {
            if (!AddSerachEmberAnswer(target, "answer.ember.child_chapel", SerachQuestAnswer.ChildVoices))
                AddSerachEmberAnswer(target, "answer.ember.open_grave", SerachQuestAnswer.OpenGraveNoBody);
        }

        private bool AddSerachEmberAnswer(WorldTarget target, string key, SerachQuestAnswer answer)
        {
            if (!_game.CanAnswerSerachEmbers(target.SerachQuestLine, answer)) return false;
            AddSerachQuestAnswer(target, key, answer);
            return true;
        }
    }
}
