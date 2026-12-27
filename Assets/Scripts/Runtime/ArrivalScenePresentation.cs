using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;
using UnityEngine.UI;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Owner decision 2026-11-15: a fixed, non-skippable arrival scene in the Aschengrenze. The simulation is paused
    /// while it plays; a tap advances a line only after a short minimum reading time. Completion is recorded by the Core.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private const float SceneMinimumLineSeconds = .6f;
        private bool _sceneActive, _arrivalDone, _arrivalAlternateView;
        private int _sceneIndex;
        private float _sceneLineShown;
        private GameObject _sceneRoot;
        private Text _sceneSpeaker, _sceneText, _sceneHint;
        private RawImage _scenePortrait;

        /// <summary>True while the arrival scene owns input and pauses the simulation.</summary>
        public bool SceneOpen { get { return _sceneActive; } }
        private bool SimulationPaused { get { return MenuOpen || _sceneActive || RavenFilmOpen ||
            _worldConversation != null && !((_worldConversation.Kind == WorldTargetKind.Serach || _worldConversation.Lead.HasValue) && _pendingWorldInteraction != null); } }
        /// <summary>Index of the line on screen, for checks; -1 when no scene plays.</summary>
        public int SceneLineIndex { get { return _sceneActive ? _sceneIndex : -1; } }

        /// <summary>Start, advance and finish the scene; returns true while the scene consumes all input.</summary>
        private bool PollArrivalScene()
        {
            if (!_sceneActive)
            {
                if (_arrivalDone || MenuOpen || !_game.ArrivalScenePending) { if (!_game.IsVillage) _arrivalDone = false; return false; }
                BeginArrivalScene();
            }
            // A HUD rebuild (new act, resized screen) destroys child panels; restore the scene panel at once.
            if (_sceneRoot == null) { BuildSceneUi(); ShowSceneTexts(); }
            bool tapped = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
            for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) tapped = true;
            if (tapped) AdvanceArrivalScene();
            _game.SetMoveInput(0, 0);
            ReleasePresentationTouches();
            return true;
        }

        private void BeginArrivalScene()
        {
            _sceneActive = true; _sceneIndex = 0; _hungerJournalOpen = false;
            DiscardQueuedStoryInput();
            _accumulator = 0f; _game.SetMoveInput(0, 0);
            BuildSceneUi();
            _arrivalAlternateView = false;
            RefreshCameraOccluders();
            ShowSceneLine();
        }

        /// <summary>The same step a tap performs: ignored until the current line was readable for a moment. Measured on the
        /// game clock (Time.time), which equals real time in play because the game never changes timeScale, and which a fixed
        /// test frame time drives like a device frame rate.</summary>
        private void AdvanceArrivalScene()
        {
            if (!_sceneActive || Time.time - _sceneLineShown < SceneMinimumLineSeconds) return;
            _sceneIndex++;
            if (_sceneIndex < ArrivalScene.Lines.Length) { ShowSceneLine(); return; }
            _sceneActive = false;
            DiscardQueuedStoryInput();
            if (_sceneRoot != null) _sceneRoot.SetActive(false);
            if (_cameraRig != null) { _cameraRig.ClearCinematic(); _cameraRig.SnapToTarget(); }
            if (_game.CompleteArrivalScene()) SaveCharacter();
            _arrivalDone = true;
            SetCanonicalMessage(ArrivalScene.Paths);
            OpenStoryJournal();
        }

        /// <summary>
        /// Review fix (#47): the scene owns all input. Story, camp and NPC actions queued before or during it are
        /// dropped, so none of them can run the moment the scene ends.
        /// </summary>
        private void DiscardQueuedStoryInput()
        {
            _pendingHungerAction = -1; _pendingCampDonation = false; _pendingTakeRation = false; _takeRationArmedUntil = -1f;
            _pendingNpcActions.Clear();
        }

        /// <summary>The IMGUI layer (journal, choices, subtitles) draws only outside menus, defeat and the arrival scene.</summary>
        private bool ImguiLayerVisible { get { return _game != null && !_storageFault && !MenuOpen && !_game.GameOver && !_sceneActive && !RavenFilmOpen; } }

        private void ShowSceneTexts()
        {
            var line = ArrivalScene.Lines[_sceneIndex];
            if (_sceneSpeaker != null) _sceneSpeaker.text = line.SpeakerId == 0 ? "Ilyan" : line.SpeakerId == 1 ? "Mara" : "Dorn";
            if (_sceneText != null) _sceneText.text = UiText.Dialogue(line.Text);
            if (_scenePortrait != null)
            {
                var layout = CurrentHudLayout();
                float w = Mathf.Min(900f, layout.Width - 80f), x = (layout.Width - w) * .5f;
                var art = line.SpeakerId == 0 ? "Elder" : line.SpeakerId == 1 ? "Adventuress" : "Dorn";
                _scenePortrait.texture = w >= 600f ? Resources.Load<Texture2D>("ARE/Waybook/" + art) : null;
                _scenePortrait.enabled = _scenePortrait.texture != null;
                AshenUiTheme.Place(_scenePortrait.rectTransform, new Rect(x, layout.Height - 136f, 96f, 120f));
                if (_scenePortrait.enabled) { x += 110f; w -= 110f; }
                AshenUiTheme.Place(_sceneSpeaker.rectTransform, new Rect(x, layout.Height - 138f, w, 26f));
                AshenUiTheme.Place(_sceneText.rectTransform, new Rect(x, layout.Height - 110f, w, 74f));
            }
            if (_sceneHint != null) _sceneHint.text = Application.isMobilePlatform ? UiText.T("Tippen zum Weiter") : UiText.T("Klick / Leertaste zum Weiter");
        }

        private void ShowSceneLine()
        {
            var line = ArrivalScene.Lines[_sceneIndex];
            _sceneLineShown = Time.time;
            if (_sceneRoot == null) BuildSceneUi();
            ShowSceneTexts();
            if (_npcVisuals.TryGetValue(line.SpeakerId, out var speaker) && speaker != null && _hero != null && _cameraRig != null)
            {
                Vector3 toHero = _hero.position - speaker.position; toHero.y = 0f;
                if (toHero.sqrMagnitude < .01f) toHero = Vector3.back;
                toHero.Normalize();
                speaker.rotation = Quaternion.LookRotation(toHero);
                var face = new Vector3(speaker.position.x, GroundHeight(speaker.position.x, speaker.position.z) + 1.55f, speaker.position.z);
                Vector3 side = Vector3.Cross(Vector3.up, toHero) * .9f;
                var preferred = face + toHero * 3.1f + side + Vector3.up * .45f;
                Vector3 eye = ArrivalEye(face, preferred, toHero);
                bool alternate = eye != preferred;
                // A glide into or out of a side angle can pass straight through the
                // obstruction we just avoided. Cut between these dialogue shots only.
                if (alternate || _arrivalAlternateView) _cameraRig.ClearCinematic();
                _cameraRig.SetCinematic(face, eye);
                _arrivalAlternateView = alternate;
            }
        }

        // Story framing bypasses the chase rig's obstruction solver. Use its full
        // scenery bounds with a face-width margin, looking from the speaker's side.
        private bool ClearArrivalView(Vector3 face, Vector3 eye)
        {
            Vector3 offset = eye - face;
            var ray = new Ray(face, offset.normalized);
            float distance = offset.magnitude;
            foreach (var original in _lensOccluderBoxes)
            {
                if (original.Contains(face)) continue; // Enclosing shells, as in the chase rig.
                Bounds box = original;
                box.Expand(.32f);
                if (box.Contains(eye) || (box.IntersectRay(ray, out float hit) && hit < distance)) return false;
            }
            return true;
        }

        private Vector3 ArrivalEye(Vector3 face, Vector3 preferred, Vector3 toHero)
        {
            if (ClearArrivalView(face, preferred)) return preferred;
            // Keep the speaker facing the hero. All alternatives stay in the front arc.
            foreach (float distance in new[] { 2.7f, 1.8f })
                foreach (float yaw in new[] { -45f, 45f, -55f, 55f, 0f })
                {
                    Vector3 direction = Quaternion.AngleAxis(yaw, Vector3.up) * toHero;
                    Vector3 eye = face + direction * distance + Vector3.up * .45f;
                    if (ClearArrivalView(face, eye)) return eye;
                }
            return preferred;
        }

        /// <summary>Letterbox bars and a subtitle panel on the HUD canvas; the gameplay HUD is hidden meanwhile.</summary>
        private void BuildSceneUi()
        {
            if (_hudRoot == null) return;
            if (_sceneRoot != null) Destroy(_sceneRoot);
            var l = CurrentHudLayout();
            _sceneRoot = AshenUiTheme.Node("ArrivalScene", _hudRoot).gameObject;
            AshenUiTheme.Stretch((RectTransform)_sceneRoot.transform);
            var top = AshenUiTheme.Image("LetterboxTop", _sceneRoot.transform, null, Color.black, false);
            AshenUiTheme.Place(top.rectTransform, new Rect(-200f, -200f, l.Width + 400f, 262f));
            var bottom = AshenUiTheme.Image("LetterboxBottom", _sceneRoot.transform, null, Color.black, false);
            AshenUiTheme.Place(bottom.rectTransform, new Rect(-200f, l.Height - 150f, l.Width + 400f, 350f));
            float w = Mathf.Min(900f, l.Width - 80f), x = (l.Width - w) * .5f;
            _scenePortrait = AshenUiTheme.Node("SpeakerPortrait", _sceneRoot.transform).gameObject.AddComponent<RawImage>();
            _scenePortrait.raycastTarget = false;
            _sceneSpeaker = AshenUiTheme.Label("Speaker", _sceneRoot.transform, 20, AshenUiTheme.Bronze, TextAnchor.UpperLeft, FontStyle.Bold);
            _sceneText = AshenUiTheme.Label("Line", _sceneRoot.transform, 17, AshenUiTheme.Parchment, TextAnchor.UpperLeft);
            _sceneText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _sceneHint = AshenUiTheme.Label("Hint", _sceneRoot.transform, 12, AshenUiTheme.Muted, TextAnchor.LowerRight);
            AshenUiTheme.Place(_sceneHint.rectTransform, new Rect(x, l.Height - 34f, w, 20f));
        }
    }
}
