using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace AreArpg.UnityClient
{
    // One decoder for the lifetime of the visible overlay. No gameplay reference or save callback.
    public sealed class AshenFilmView : MonoBehaviour
    {
        private VideoPlayer _player;
        private RawImage _picture;
        private Text _status;
        private float _volume;
        private double _deadline;
        private double _lastFrameDeadline;
        private bool _closing;
        private Button _closeButton;
        private CanvasGroup _backgroundMenu;
        private EventSystem _events;
        private GameObject _previousSelection;

        internal void CaptureMenuInput(CanvasGroup backgroundMenu)
        {
            _events = EventSystem.current;
            if (_events != null) _previousSelection = _events.currentSelectedGameObject;
            _backgroundMenu = backgroundMenu;
            _backgroundMenu.interactable = false;
            _backgroundMenu.blocksRaycasts = false;
            if (_events != null) _events.SetSelectedGameObject(_closeButton.gameObject);
        }

        internal void Open(string code, float volume)
        {
            _volume = Mathf.Clamp01(volume);
            var panel = (RectTransform)transform;
            _picture = new GameObject("FilmPicture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _picture.transform.SetParent(panel, false);
            _picture.raycastTarget = false;
            _picture.enabled = false;
            var fit = _picture.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            _status = AshenUiTheme.Label("FilmStatus", panel, 17, AshenUiTheme.Parchment, TextAnchor.MiddleCenter);
            AshenUiTheme.Stretch(_status.rectTransform);
            _status.text = UiText.English ? "Loading film…" : "Film wird geladen …";
            _closeButton = AshenUiTheme.MenuButton("FilmClose", panel, new Rect(0, 0, 144, 44),
                UiText.English ? "CLOSE" : "SCHLIESSEN", Close, fontSize: 14);
            _closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = (RectTransform)_closeButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-14, -12);
            _player = gameObject.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.isLooping = false;
            _player.renderMode = VideoRenderMode.APIOnly;
            _player.audioOutputMode = VideoAudioOutputMode.Direct;
            _player.controlledAudioTrackCount = 1;
            _player.source = VideoSource.Url;
#if UNITY_EDITOR_LINUX
            // The Linux Editor decodes VP8 / Vorbis. Keep those copies out of Android and Windows players.
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "FilmEditor", "Linux", code + ".webm"));
#else
            var path = Application.streamingAssetsPath.TrimEnd('/') + "/AshenFilms/" + code + ".mp4";
#endif
            _player.url = path.Contains("://") ? path : new Uri(path).AbsoluteUri;
            _player.prepareCompleted += Ready;
            _player.errorReceived += Fail;
            _player.loopPointReached += Complete;
            _deadline = Time.realtimeSinceStartupAsDouble + 15;
            _player.Prepare();
        }

        private void Ready(VideoPlayer source)
        {
            if (_closing || source != _player) return;
            if (source.audioTrackCount == 0) { Fail(source, "Missing audio"); return; }
            source.SetDirectAudioMute(0, _volume <= 0);
            if (source.canSetDirectAudioVolume) source.SetDirectAudioVolume(0, _volume);
            source.Play();
        }

        private void Update()
        {
            if (_player == null || _closing) return;
            if (_player.texture != null && _player.frame >= 0)
            {
                _picture.texture = _player.texture;
                _picture.enabled = true;
                _status.enabled = false;
                _deadline = 0;
                // Some Linux WebM decodes hold the final texture without loopPointReached.
                // Arm only on a decoded last frame. An earlier stall must never count as completion.
                if (_lastFrameDeadline == 0 && _player.frameCount > 0 &&
                    (ulong)_player.frame + 1 >= _player.frameCount && _player.frameRate > 0)
                    _lastFrameDeadline = Time.realtimeSinceStartupAsDouble + Math.Max(0.25, 1.0 / _player.frameRate);
            }
            else if (_deadline > 0 && Time.realtimeSinceStartupAsDouble >= _deadline) Fail(_player, "Timeout");
            if (_lastFrameDeadline > 0 && Time.realtimeSinceStartupAsDouble >= _lastFrameDeadline) Close();
        }

        private void Fail(VideoPlayer source, string reason)
        {
            if (source != _player || _closing) return;
            Debug.LogWarning("Ashen film unavailable. " + reason, this);
            Release();
            _picture.enabled = false;
            _status.enabled = true;
            _status.text = UiText.English ? "Film unavailable. Close to return." : "Film nicht verfügbar. Schließen führt zurück.";
        }

        private void Complete(VideoPlayer source) { if (source == _player) Close(); }
        private void OnApplicationPause(bool paused) { if (paused) Close(); }
        private void OnDisable()
        {
            Release();
            if (_backgroundMenu == null) return;
            _backgroundMenu.interactable = true;
            _backgroundMenu.blocksRaycasts = true;
            if (_events != null)
            {
                var selected = _events.currentSelectedGameObject;
                if (selected == null || selected == _closeButton.gameObject)
                    _events.SetSelectedGameObject(_previousSelection != null && _previousSelection.activeInHierarchy
                        ? _previousSelection : null);
            }
            _backgroundMenu = null;
        }

        internal void Close()
        {
            if (_closing) return;
            _closing = true;
            Release();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Release()
        {
            if (_player == null) return;
            var player = _player;
            _player = null;
            player.prepareCompleted -= Ready;
            player.errorReceived -= Fail;
            player.loopPointReached -= Complete;
            if (_picture != null) _picture.texture = null;
            player.Stop();
        }
    }
}
