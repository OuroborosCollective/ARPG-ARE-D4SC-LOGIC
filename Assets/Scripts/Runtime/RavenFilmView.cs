using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace AreArpg.UnityClient
{
    // This ceremony has no dismiss/skip control. Only a decoded ending, or the complete authored
    // five-stanza presentation when private media cannot play, can finish it.
    public sealed class RavenFilmView : MonoBehaviour
    {
        private static readonly string[] German = {
            "Denn wenn die Glocken einst zerbrechen\nund Mächte sich voll Rache rächen,\nwenn das Gefüge, fest und klar,\nins Wanken kommt, das immer war –",
            "dann nahen in der schwersten Not,\nzur Stunde, die so dunkelrot,\nwenn letzter Klang den Tod verheißt,\nder Raben Schar im stillen Geist.",
            "Sie führen jene stumm hinab,\ndie tiefer fielen als ins Grab,\nwo nur das Chaos herrscht im Raum,\nkein Tod, kein Leben, nur ein Traum.",
            "Dort, in der allergrößten Not,\nblickt etwas aus dem Dunkel rot.\nEs zeigt sich dir als Rabentod,\naus schwarzem Quarz, wie Stein im Lot.",
            "Es weist den Weg dir durch die Nacht,\nwo einst die Glocke hat gewacht,\nund deutet schweigend an den Ort,\nan dem ihr Läuten längst verdorrt."
        };
        private static readonly string[] English = {
            "For when the bells at last are broken\nand powers avenge the wrongs unspoken,\nwhen all that stood so firm and clear\nbegins to sway, what once was here –",
            "then in the deepest hour of need,\nin that dark crimson hour indeed,\nwhen final chimes foretell our death,\nthe ravens come without a breath.",
            "They lead the fallen silently below,\ndeeper than any grave can go,\nwhere chaos reigns alone in space,\nno death, no life, a dream's embrace.",
            "There, in the hour of greatest need,\na light of red looks out indeed.\nIt shows itself as Raven Death,\nof blackened quartz, a stone without breath.",
            "It shows the path through darkest night,\nwhere once the bell kept watch aright,\nand silently points out the place\nwhere long its ringing lost all trace."
        };
        private static readonly double[] Ends = { 11.92,24.20,36.80,50.08,60.68 };
        private VideoPlayer _video;
        private RawImage _image;
        private Text _text;
        private CanvasGroup _caption;
        private Action<bool> _done;
        private double _prepareDeadline,_frameDeadline,_lastFrameDeadline,_stanzaStarted,_playStarted=-1;
        private long _lastFrame=-1;
        private bool _storyboard,_resolved;
        private int _stanza=-1;
        private float _volume;
        private bool _english;
        private Texture2D _bell,_abyss;
        public bool UsingVideo => _video!=null && _video.isPlaying && _video.frame>=0;
        public bool ShowingStoryboard => _storyboard;
        internal void Open(float volume, Action<bool> done)
        {
            _done=done;_volume=Mathf.Clamp01(volume);_english=UiText.English;
            var panel=(RectTransform)transform;
            _image=AshenUiTheme.Node("RavenFilmPicture",panel).gameObject.AddComponent<RawImage>();
            _image.raycastTarget=false;AshenUiTheme.Stretch(_image.rectTransform);
            var fit=_image.gameObject.AddComponent<AspectRatioFitter>();fit.aspectRatio=16f/9f;fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            _image.enabled=false;
            var shade=AshenUiTheme.Image("RavenFilmCaption",panel,null,new Color(0,0,0,.72f),false);
            shade.rectTransform.anchorMin=new Vector2(.025f,.03f);shade.rectTransform.anchorMax=new Vector2(.975f,.35f);
            shade.rectTransform.offsetMin=shade.rectTransform.offsetMax=Vector2.zero;
            _caption=shade.gameObject.AddComponent<CanvasGroup>();
            _caption.blocksRaycasts=false;_caption.interactable=false;
            _text=AshenUiTheme.Label("RavenFilmPoem",shade.transform,30,AshenUiTheme.Parchment,TextAnchor.MiddleCenter);
            AshenUiTheme.Stretch(_text.rectTransform,8);
            _text.resizeTextForBestFit=true;_text.resizeTextMinSize=16;_text.resizeTextMaxSize=32;
            _text.horizontalOverflow=HorizontalWrapMode.Wrap;
            _text.text=_english?"The ravens' legend…":"Die Legende der Raben …";
            // Private media is not required for source-only builds: the actual complete text cinematic is
            // the alternative. The fallback begins at stanza one, never on a failed decoder's end.
#if UNITY_EDITOR_LINUX
            var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","FilmEditor","Linux","Raven.webm"));
#else
            var path=Application.streamingAssetsPath.TrimEnd('/')+"/AshenFilms/Raven.mp4";
#endif
            if(_english || (!path.Contains("://") && !System.IO.File.Exists(path))){BeginStoryboard();return;}
            _video=gameObject.AddComponent<VideoPlayer>();_video.playOnAwake=false;_video.isLooping=false;
            _video.renderMode=VideoRenderMode.APIOnly;_video.audioOutputMode=VideoAudioOutputMode.Direct;_video.controlledAudioTrackCount=1;
            // Preserve the full real-time narrative, not every decoded frame on a slow renderer.
            // Dropped display frames must never slow the scene to one frame per player loop.
            _video.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
            _video.timeReference=VideoTimeReference.ExternalTime;
            _video.externalReferenceTime=0;
            _video.skipOnDrop=true;
            _video.source=VideoSource.Url;_video.url=path.Contains("://")?path:new Uri(path).AbsoluteUri;
            _video.prepareCompleted+=Prepared;_video.errorReceived+=Failed;_video.loopPointReached+=Ended;
            _prepareDeadline=Time.realtimeSinceStartupAsDouble+15;_frameDeadline=_prepareDeadline;_video.Prepare();
        }
        private void Prepared(VideoPlayer v)
        {
            if(_resolved||v!=_video)return;
            if(v.audioTrackCount>0){v.SetDirectAudioMute(0,_volume<=0);if(v.canSetDirectAudioVolume)v.SetDirectAudioVolume(0,_volume);}
            v.externalReferenceTime=0;v.Play();_frameDeadline=Time.realtimeSinceStartupAsDouble+15;
        }
        private void Failed(VideoPlayer v,string reason)
        {
            if(v!=_video||_resolved)return;
            Debug.LogWarning("Raven film: decoder unavailable, starting the full poem presentation. "+reason,this);
            BeginStoryboard();
        }
        private void Ended(VideoPlayer v)
        {
            if(v!=_video||_resolved)return;
            // A premature end or missing final frame must not be mistaken for a watched film.
            if(v.frameCount>0&&_lastFrame>=0&&(ulong)_lastFrame+2>=v.frameCount)Finish(true);else BeginStoryboard();
        }
        private void BeginStoryboard()
        {
            ReleaseVideo();_storyboard=true;_stanza=-1;
            _bell=Resources.Load<Texture2D>("ARE/Raben/RavenFilmBell");
            _abyss=Resources.Load<Texture2D>("ARE/Raben/RavenFilmAbyss");
            _image.uvRect=new Rect(0,0,1,1);_caption.alpha=1;ShowStanza(0);
        }
        private void ShowStanza(int i)
        {
            _stanza=i;_stanzaStarted=Time.realtimeSinceStartupAsDouble;_text.text=(_english?English:German)[i];
            _image.texture=i==2||i==3?_abyss:_bell;_image.enabled=_image.texture!=null;
        }
        private void Update()
        {
            if(_resolved)return;
            if(_storyboard)
            {
                // Real elapsed time, not a capped frame delta. A stalled frame may delay a
                // transition, but must never jump past an unread stanza. Each new stanza
                // gets its full dwell time from the actual displayed frame.
                int i=_stanza;
                double length=Ends[i]-(i==0?0:Ends[i-1]);
                double elapsed=Time.realtimeSinceStartupAsDouble-_stanzaStarted;
                if(elapsed>=length)
                {
                    if(i==Ends.Length-1){Finish(true);return;}
                    ShowStanza(i+1);i=_stanza;length=Ends[i]-Ends[i-1];elapsed=0;
                }
                float t=Mathf.Clamp01((float)(elapsed/length));
                float zoom=Mathf.Lerp(1f,1.12f,t);float span=1f/zoom;
                _image.uvRect=new Rect((1-span)*.5f,(1-span)*.5f,span,span);
                return;
            }
            if(_video==null)return;
            double now=Time.realtimeSinceStartupAsDouble;
            // The editor and low-end devices may draw only a few game frames per wall second.
            // Start the monotonic media clock only once the first real image is available.
            if(_playStarted>=0)_video.externalReferenceTime=now-_playStarted;
            if(_video.texture!=null&&_video.frame>=0)
            {
                if(_playStarted<0)_playStarted=now;
                _image.texture=_video.texture;_image.enabled=true;_caption.alpha=0;
                if(_video.frame!=_lastFrame){_lastFrame=_video.frame;_frameDeadline=now+15;}
                if(_video.frameCount>0&&(ulong)_lastFrame+1>=_video.frameCount&&_lastFrameDeadline==0)
                    _lastFrameDeadline=now+Math.Max(.25,1.0/Math.Max(1,_video.frameRate));
            }
            if(_lastFrameDeadline>0&&now>=_lastFrameDeadline){Finish(true);return;}
            if(now>=_frameDeadline)BeginStoryboard();
        }
        private void ReleaseVideo()
        {
            if(_video==null)return;
            var v=_video;_video=null;v.prepareCompleted-=Prepared;v.errorReceived-=Failed;v.loopPointReached-=Ended;
            _image.texture=null;v.Stop();Destroy(v);
        }
        private void Finish(bool completed)
        {
            if(_resolved)return;_resolved=true;ReleaseVideo();
            var done=_done;_done=null;gameObject.SetActive(false);Destroy(gameObject);done?.Invoke(completed);
        }
        private void OnApplicationPause(bool paused){if(paused)Finish(false);}
        private void OnDisable(){if(!_resolved)Finish(false);}
    }
}
