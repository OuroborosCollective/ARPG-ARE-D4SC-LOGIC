using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private Transform RavenPublished(string name)
            => ((List<Transform>)WorldRuntimeField("_chapterScenery")).SingleOrDefault(t=>t!=null&&t.name==name);

        private void RavenTouch(RavenLead lead)
        {
            long x,z;
            Assert.IsTrue(RavenRefuge.Locate(lead,out x,out z));
            Assert.IsTrue(WalkCourt(x,z,500,1800),"Walk to actual ritual target "+lead);
            TickOnce(); ProjectCameraFrame();
            // Fast-forwarded Core walking does not run camera LateUpdate between steps. Reframe the real camera.
            ((ArenaCameraRig)WorldRuntimeField("_cameraRig")).SnapToTarget();
            TapWorldLabel("RavenLead",(int)lead);TickOnce();
        }

        private void VerifyRefugeProjection()
        {
            Assert.IsTrue(Game.InRavenRefuge);
            Assert.IsFalse(WorldHorizonSite.IsOutdoors(Game));
            var region=(int)typeof(AshenAtmosphere).GetField("_act",Flags).GetValue(BellAtmosphere);
            Assert.AreEqual(AtmosphereSurfaces.RavenRefugeRoom,region,"Refuge must select indoor stone region");
            Assert.AreEqual(GroundSurface.Stone,AtmosphereSurfaces.At(region,Game.PlayerXmm,Game.PlayerZmm));
            var room=RavenPublished("ARE_Raven_Refuge");Assert.IsNotNull(room);
            Assert.AreEqual(RavenRefuge.FloorY/1000f,room.position.y,.001f);
            var art=Resources.Load<GameObject>("ARE/Raben/RavenRefugeRoom");
            if(art!=null)
            {
                var real=room.Find("Art_"+art.name);Assert.IsNotNull(real,"Existing private room actually binds");
                Assert.Greater(real.GetComponentsInChildren<MeshRenderer>().Length,5);
                Assert.IsTrue(real.GetComponentsInChildren<MeshRenderer>().All(r=>r.sharedMaterials.All(m=>m&&m.shader.isSupported)));
                Assert.AreEqual(0,real.GetComponentsInChildren<Collider>().Length);
            }
            var guide=RavenPublished("ARE_Rabentod_Refuge");Assert.IsNotNull(guide);
            var placeholder=Resources.Load<GameObject>("ARE/Raben/Rabentod_Placeholder");
            if(placeholder!=null)
            {
                var proper=guide.Find("Art_"+placeholder.name);Assert.IsNotNull(proper,"Private placeholder model visible in real room");
                Assert.AreEqual(2,proper.GetComponentsInChildren<MeshRenderer>().Length);
                Assert.AreEqual(0,proper.GetComponentsInChildren<Collider>().Length);
            }
            var ash=BellAtmosphere.GetComponentsInChildren<ParticleSystem>(true).Single(p=>p.name=="Falling ash");
            Assert.IsFalse(ash.isPlaying,"No ash rain inside refuge");
        }

        private IEnumerator ExerciseRavenRefuge(SerachLead choice,string answer)
        {
            yield return PrepareActualBellQuest();
            Assert.IsFalse(Game.Progression.RavenProtectionEligible);
            BellLead(SerachLead.Ring,answer);
            Assert.IsTrue(Game.Progression.RavenProtectionEligible);
            RavenTouch(RavenLead.Guide);
            Assert.IsTrue(_runtime.RavenFilmOpen,"Rabentod triggers a mandatory cutscene");
            Assert.IsFalse(Game.Progression.HasRavenLead(RavenLead.Guide),"No receipt until watched");
            if(choice==SerachLead.Silence)
            {
                var interrupted=(RavenFilmView)WorldRuntimeField("_ravenFilm");
                interrupted.SendMessage("OnApplicationPause",true);
                yield return null;
                Assert.IsFalse(_runtime.RavenFilmOpen);Assert.IsFalse(Game.Progression.HasRavenLead(RavenLead.Guide));
                RavenTouch(RavenLead.Guide);Assert.IsTrue(_runtime.RavenFilmOpen,"Interruption allows replay, never skips");
            }
            var film=(RavenFilmView)WorldRuntimeField("_ravenFilm");
            var worldCamera=(Camera)WorldRuntimeField("_camera");Assert.IsFalse(worldCamera.enabled,"Opaque film must not render the hidden world");
            Assert.AreEqual(0,film.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length,"No close or skip control");
            ulong tick=Game.CurrentTick;TickOnce();TickOnce();Assert.AreEqual(tick,Game.CurrentTick,"Film owns simulation input");
            bool video=false,storyboard=false;long lastFrame=-1;int observedFrames=0;double started=Time.realtimeSinceStartupAsDouble;
            while(_runtime.RavenFilmOpen && Time.realtimeSinceStartupAsDouble-started<125)
            {
                Assert.IsFalse(Game.Progression.HasRavenLead(RavenLead.Guide),"No early completion");
                video|=film.UsingVideo;storyboard|=film.ShowingStoryboard;
                var decoder=film.GetComponent<UnityEngine.Video.VideoPlayer>();
                if(decoder!=null&&decoder.frame>lastFrame){lastFrame=decoder.frame;observedFrames++;}
                yield return null;
            }
            Debug.Log($"RABEN_FILM_AUDIT {choice}: video={video} storyboard={storyboard} last={lastFrame} samples={observedFrames} elapsed={Time.realtimeSinceStartupAsDouble-started:F2}");
            Assert.IsFalse(_runtime.RavenFilmOpen,"Complete cinematic returns control");
            Assert.IsTrue(worldCamera.enabled,"The world camera returns after the film");
            Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble-started,59.5,"Full poem presentation cannot be skipped");
#if UNITY_EDITOR_LINUX
            string privateFilm=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","FilmEditor","Linux","Raven.webm"));
            if(System.IO.File.Exists(privateFilm)&&!UiText.English){Assert.IsTrue(video,"Actual private WebM decodes");Assert.IsFalse(storyboard,"No fallback during native film");}
            else Assert.IsTrue(storyboard,"Source-only build presents the whole poem, not a missing clip");
#endif
            TickOnce(); Assert.IsTrue(Game.Progression.HasRavenLead(RavenLead.Guide));
            Assert.IsNotNull(RavenPublished("ARE_Rabentod_Guide"));
            Assert.IsFalse(Game.TryFollowRavenLead(RavenLead.Dream));
            RavenTouch(RavenLead.Life);Assert.IsTrue(Game.Progression.HasRavenLead(RavenLead.Life));
            RavenTouch(RavenLead.Death);Assert.IsTrue(Game.Progression.HasRavenLead(RavenLead.Death));
            RavenTouch(RavenLead.Dream);Assert.IsTrue(Game.Progression.HasRavenLead(RavenLead.Dream));
            Assert.IsFalse(Game.Progression.RavenRefugeOpen);
            RavenTouch(RavenLead.Open);
            Assert.IsTrue(Game.Progression.RavenRefugeOpen);
            if(!Game.InRavenRefuge)CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.Progression.RavenRefugeVisited);
            Assert.AreEqual(choice==SerachLead.Shatter?BellState.Broken:BellState.Silent,Game.Progression.Bell);
            VerifyRefugeProjection();
            // The real player's saved checkpoint is loaded into a new scene, not a reconstructed flag fixture.
            Assert.IsTrue(SceneManager.SetActiveScene(_previous));
            yield return SceneManager.UnloadSceneAsync(_scene);
            yield return SceneManager.LoadSceneAsync("AshenEntry",LoadSceneMode.Additive);
            _scene=SceneManager.GetSceneByPath("Assets/Scenes/AshenEntry.unity");
            Assert.IsTrue(SceneManager.SetActiveScene(_scene));
            _runtime=new GameObject("Rabentod_Refuge_Reload").AddComponent<ArenaRuntime>();_runtime.enabled=false;
            VerifyRefugeProjection();
            WalkPlayerTo(RavenRefuge.ExitX,RavenRefuge.ExitZ);
            if(Game.InRavenRefuge)CallWorldInteraction("AdvanceCrypt");
            Assert.IsTrue(Game.InCourt);Assert.IsFalse(Game.InRavenRefuge);
            Assert.IsTrue(Game.Progression.RavenRefugeOpen&&Game.Progression.RavenRefugeVisited);
            Assert.IsFalse(Game.BellSheltersHero,"Refuge never restores the outside bell magic");
            Assert.IsFalse(Game.AtRavenRefugeDoor,"Returning doesn't trigger a second traversal");
            Assert.IsTrue(WalkCourt(CourtLayout.ExitXmm,CourtLayout.ExitZmm,1500,1800),"The ordinary village passage remains open");
        }

        [UnityTest,Timeout(120000)]
        public IEnumerator RavenFilmStoryboardKeepsRealtimeUnderSlowFrames()
        {
            _runtime.enabled=false;
            var canvas=(Canvas)WorldRuntimeField("_hudCanvas");
            var cover=AshenUiTheme.Image("RavenStoryboardSlowFrames",canvas.transform,null,Color.black,false);
            AshenUiTheme.Stretch(cover.rectTransform);
            var view=cover.gameObject.AddComponent<RavenFilmView>();bool done=false;
            UiText.RenderInLanguage(true,()=>
            {
                typeof(RavenFilmView).GetMethod("Open",Flags).Invoke(view,new object[]{0f,(System.Action<bool>)(completed=>done=completed)});
                return true;
            });
            Assert.IsTrue(view.ShowingStoryboard);
            var poem=view.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t=>t.name=="RavenFilmPoem");
            var stanzas=new System.Collections.Generic.List<string>();
            double started=Time.realtimeSinceStartupAsDouble;
            while(!done&&Time.realtimeSinceStartupAsDouble-started<78)
            {
                if(stanzas.Count==0||stanzas[stanzas.Count-1]!=poem.text)stanzas.Add(poem.text);
                if(Time.realtimeSinceStartupAsDouble-started>=14)Assert.GreaterOrEqual(stanzas.Count,2,"First stanza must finish on wall time even below four fps");
                System.Threading.Thread.Sleep(400);yield return null;
            }
            Assert.IsTrue(done,"Slow frames cannot trap the player in the mandatory storyboard");
            Assert.AreEqual(5,stanzas.Count,"All five actual stanzas must be seen, in order");
            Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble-started,59.5);
            Debug.Log($"RABEN_STORYBOARD_AUDIT stanzas={stanzas.Count} elapsed={Time.realtimeSinceStartupAsDouble-started:F2}");
        }

        [UnityTest,Timeout(900000)]
        public IEnumerator RavenRefugeQuietBellRitualAndColdReload()
        {
            Time.timeScale=5f;
            try{yield return ExerciseRavenRefuge(SerachLead.Silence,"Stille bewahren");}
            finally{Time.timeScale=1f;}
        }

        [UnityTest,Timeout(900000)]
        public IEnumerator RavenRefugeBrokenBellRitualAndColdReload()
        {
            Time.timeScale=5f;
            try{yield return ExerciseRavenRefuge(SerachLead.Shatter,"Glocke endgültig zerstören");}
            finally{Time.timeScale=1f;}
        }

        [UnityTest,Timeout(600000)]
        public IEnumerator RavenRefugeRestoredBellDoesNotForceFaction()
        {
            Time.timeScale=5f;
            try {
                yield return PrepareActualBellQuest();
                Assert.IsFalse(Game.Progression.RavenProtectionEligible);
                BellLead(SerachLead.Ring,"Glocke wiederherstellen");
                Assert.IsFalse(Game.Progression.RavenProtectionEligible);
                Assert.IsNull(RavenPublished("ARE_Rabentod_Guide"));
                Assert.IsTrue(WalkCourt(RavenRefuge.GuideX,RavenRefuge.GuideZ,500,1800));
                Assert.IsFalse(Game.TryLocateRavenLead(RavenLead.Guide,out _,out _));
                Assert.IsFalse(Game.TryFollowRavenLead(RavenLead.Guide));
            }finally{Time.timeScale=1f;}
        }
    }
}
