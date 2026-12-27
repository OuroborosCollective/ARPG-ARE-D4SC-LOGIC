using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.UI;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private int _filmPage = -1;
        private AshenFilmView _filmView;
        private CanvasGroup _filmBackground;

        // Only facts established by the current save or location. Do not infer later story from a chapter number.
        private List<(string code, string title)> AvailableFilms()
        {
            var result = new List<(string, string)>();
            if (!_entryProfile || _game == null || _storageFault || _game.GameOver) return result;
            var p = _game.Progression;
            var clues = p.Investigation;
            var dungeon = p.Dungeon;
            result.Add(("F04", "Die erste Nacht"));
            if (p.SerachFirstMeeting && p.SerachRemembers(SerachLore.WarningContext))
                result.Add(("F05", "Vor der Kapelle"));
            if (p.SerachEnding != SerachQuestEnding.None)
                result.Add(("F08", "Drei Erinnerungsorte"));
            if (p.HungerStage >= 3)
                result.Add(("F09", "Die Ration"));
            if (clues.Approach == SealApproach.Investigated && clues.Clues == 7 && clues.TraceFound)
                result.Add(("F10", "Eine Handbreit Staub"));
            if (clues.Approach == SealApproach.Broken && clues.TrapTicks == -1 && clues.TraceFound)
                result.Add(("F11", "Hinter dem Siegel"));
            // A fresh run revives the Rattler. The examined mark and Ilyan's report remain known.
            if (p.Rattler.BrandExamined && p.Rattler.Reported)
                result.Add(("F12", "Das Tier und das Zeichen"));
            if (dungeon.Active && dungeon.UnlockedDepth >= 3)
                result.Add(("F13", "Drei Stockwerke Wasser"));
            if (dungeon.Active && dungeon.BonusFloor && dungeon.UnlockedDepth == 4 &&
                dungeon.Floor(4).PedestalSeen && dungeon.Floor(4).Cleared)
                result.Add(("F14", "Der vierte Absatz"));
            if (_game.InJourneyCave && p.Journey.FloorCount >= 4 && p.Journey.UnlockedDepth >= 4)
                result.Add(("F16", "Die blinde Ader"));
            if (_game.InFjord && _game.FjordPlace == FjordPlace.Hall)
                result.Add(("F33", "Die stille Burg"));
            if (p.SerachEnding == SerachQuestEnding.Good && p.SerachNamesPreserved == 3)
                result.Add(("F36", "Ein Name im Glas"));
            return result;
        }

        private void ExitFilms()
        {
            _filmPage = -1;
            if (_filmView != null) _filmView.Close();
            _filmView = null;
        }

        private bool LeaveFilmLayer()
        {
            if (_filmView != null) { _filmView.Close(); _filmView = null; return true; }
            if (_filmPage < 0) return false;
            _filmPage = -1;
            BuildMenu();
            return true;
        }

        private void BuildFilmPage(RectTransform parent, Vector2 size)
        {
            var films = AvailableFilms();
            int rows = Mathf.Clamp(Mathf.FloorToInt((size.y - 88f) / 46f), 1, 3);
            int perPage = 2 * rows;
            int pages = Mathf.Max(1, (films.Count + perPage - 1) / perPage);
            _filmPage = Mathf.Clamp(_filmPage, 0, pages - 1);
            var heading = AshenUiTheme.Label("FilmTitle", parent, 17, AshenUiTheme.Parchment, TextAnchor.MiddleLeft);
            AshenUiTheme.Place(heading.rectTransform, new Rect(10, 0, size.x - 20, 32));
            heading.text = (UiText.English ? "Memories · German films" : "Erinnerungen · Filme auf Deutsch")
                + "     " + (_filmPage + 1) + " / " + pages;
            float w = (size.x - 28f) / 2f;
            float step = Mathf.Clamp((size.y - 88f) / rows, 46, 74);
            for (int i = 0; i < perPage && _filmPage * perPage + i < films.Count; i++)
            {
                var clip = films[_filmPage * perPage + i];
                var rect = new Rect(8 + (i % 2) * (w + 12), 36 + (i / 2) * step, w, step - 5);
                AshenUiTheme.MenuButton("Film_" + clip.code, parent, rect, UiText.T(clip.title), () => PlayFilm(clip.code), fontSize: 15);
            }
            float button = Mathf.Min(205f, (size.x - 36) / 3);
            float y = size.y - 46;
            AshenUiTheme.MenuButton("FilmBack", parent, new Rect(8, y, button, 42), UiText.T("ZURÜCK"),
                () => LeaveFilmLayer(), fontSize: 14);
            if (_filmPage > 0)
                AshenUiTheme.MenuButton("FilmPrevious", parent, new Rect(size.x - button * 2 - 18, y, button, 42),
                    UiText.English ? "PREVIOUS" : "VORHERIGE", () => { _filmPage--; BuildMenu(); }, fontSize: 14);
            if (_filmPage + 1 < pages)
                AshenUiTheme.MenuButton("FilmMore", parent, new Rect(size.x - button - 8, y, button, 42),
                    UiText.English ? "NEXT" : "WEITER", () => { _filmPage++; BuildMenu(); }, fontSize: 14);
        }

        private void PlayFilm(string code)
        {
            if (_menuTab != MenuQuests || _filmPage < 0 || _filmView != null ||
                !AvailableFilms().Exists(clip => clip.code == code)) return;
            var cover = AshenUiTheme.Image("FilmOverlay", _menuRoot, null, Color.black, false);
            AshenUiTheme.Stretch(cover.rectTransform);
            cover.raycastTarget = true;
            _filmView = cover.gameObject.AddComponent<AshenFilmView>();
            _filmView.Open(code, _atmosphere == null ? 1f : _atmosphere.Muted ? 0f : _atmosphere.EffectsVolume);
            _filmView.CaptureMenuInput(_filmBackground);
        }
    }
}
